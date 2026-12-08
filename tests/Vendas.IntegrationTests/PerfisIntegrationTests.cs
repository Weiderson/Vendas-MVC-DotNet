using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vendas.IntegrationTests;

public sealed class PerfisIntegrationTests(ProjetosFixture projetos) : IClassFixture<ProjetosFixture>
{
    private const string Aviso = "Nenhum administrador configurado";
    private const string Perfil = "Perfil de consulta";

    [NavegadorFact]
    public async Task NavegadorPreservaCentavosEPriorizaColunasNoCelular()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using (var db = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
        {
            AmbienteIntegracao.Executar(db, """
                UPDATE Vendas SET Valor = 137.42, Descricao = 'Venda sintética exportada'
                WHERE Id = (SELECT MIN(Id) FROM Vendas)
                """);
        }
        var script = Path.Combine(projetos.Raiz, "tests", "Vendas.IntegrationTests", "Navegador", "mvc.mjs");
        var processo = Processo.Criar(ambiente.Diretorio, new()
        {
            ["VENDAS_TESTE_SENHA"] = AmbienteIntegracao.Senha
        }, script, ambiente.WebAppUrl);
        processo.FileName = "node";
        var resultado = await Processo.ExecutarAsync(processo, null, TimeSpan.FromMinutes(2));
        Assert.True(resultado.Codigo == 0, resultado.Saida);

        var arquivo = Assert.Single(Directory.GetFiles(ambiente.Diretorio, "*.xlsx"));
        using var planilha = ZipFile.OpenRead(arquivo);
        using var folha = planilha.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = XDocument.Load(folha);
        var ns = xml.Root!.Name.Namespace;
        Assert.Contains(xml.Descendants(ns + "c"), celula =>
            ((string?)celula.Attribute("t") is null or "n") && celula.Element(ns + "v")?.Value == "137.42");
    }

    [Fact]
    public async Task DemonstracaoPublicaUsaSomenteDadosFicticios()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var visitante = AmbienteIntegracao.CriarCliente();

        var inicio = await ObterAsync(visitante, ambiente.WebAppUrl + "/");
        Assert.Contains("href=\"/Demonstracao\"", inicio.Corpo);

        var painel = await ObterAsync(visitante, ambiente.WebAppUrl + "/Demonstracao");
        Assert.Equal(HttpStatusCode.OK, painel.Status);
        Assert.Contains("Camila", painel.Corpo);
        Assert.Contains("Resultado de 2026", painel.Corpo);
        Assert.DoesNotContain("Ana Costa", painel.Corpo);

        painel = await ObterAsync(visitante, ambiente.WebAppUrl + "/Demonstracao?ano=2025");
        Assert.Contains("Resultado de 2025", painel.Corpo);
        var detalhes = await ObterAsync(visitante, ambiente.WebAppUrl + "/Demonstracao/Detalhes?id=1&ano=2025");
        Assert.Equal(HttpStatusCode.OK, detalhes.Status);
        Assert.Contains("Camila", detalhes.Corpo);
        Assert.Contains("12/03/2025", detalhes.Corpo);
        Assert.Equal(HttpStatusCode.NotFound,
            (await ObterAsync(visitante, ambiente.WebAppUrl + "/Demonstracao/Detalhes?id=999&ano=2025")).Status);
        Assert.Equal(HttpStatusCode.NotFound,
            (await ObterAsync(visitante, ambiente.WebAppUrl + "/Demonstracao?ano=2024")).Status);
        Assert.Contains("/Account/Login", (await ObterAsync(visitante, ambiente.WebAppUrl + "/VendedorApp")).Url);
    }

    [Fact]
    public async Task LoginVoltaAProjecaoEAceitaSomenteDestinoLocal()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        const string projecao = "/VendedorApp?ano=2025";

        using var visitante = AmbienteIntegracao.CriarCliente();
        using var detalhes = new HttpRequestMessage(HttpMethod.Get, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=2025");
        detalhes.Headers.Add("X-Requested-With", "XMLHttpRequest");
        using var sessaoEncerrada = await visitante.SendAsync(detalhes);
        Assert.Equal(HttpStatusCode.Unauthorized, sessaoEncerrada.StatusCode);

        foreach (var (destino, esperado) in new[] { (projecao, projecao), ("//example.invalid", "/") })
        {
            using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
            var login = ambiente.WebAppUrl + "/Account/Login";
            var pagina = await ObterAsync(cliente, login + "?ReturnUrl=" + Uri.EscapeDataString(destino));
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = "consulta@example.invalid",
                ["Password"] = AmbienteIntegracao.Senha,
                ["ReturnUrl"] = destino,
                ["__RequestVerificationToken"] = Antiforgery(pagina.Corpo)
            });
            using var resposta = await cliente.PostAsync(login, formulario);
            Assert.Equal(HttpStatusCode.Found, resposta.StatusCode);
            Assert.Equal(esperado, resposta.Headers.Location?.OriginalString);
        }
    }

    [Fact]
    public async Task AvisosAcompanhamAdministradorEPerfil()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync(configurarAdministrador: false);
        using var visitante = AmbienteIntegracao.CriarCliente();
        using var consulta = AmbienteIntegracao.CriarCliente();
        using var administrador = AmbienteIntegracao.CriarCliente();

        var login = await ObterAsync(visitante, ambiente.WebAppUrl + "/Account/Login");
        Assert.DoesNotContain(Aviso, login.Corpo);
        var home = await ObterAsync(visitante, ambiente.WebAppUrl + "/");
        Assert.Contains(Aviso, home.Corpo);

        home = await LoginAsync(consulta, ambiente.WebAppUrl, "consulta@example.invalid");
        Assert.Equal(HttpStatusCode.OK, home.Status);
        Assert.Equal(ambiente.WebAppUrl + "/", home.Url);
        Assert.Contains(Aviso, home.Corpo);
        Assert.Contains(Perfil, home.Corpo);
        Assert.DoesNotContain("consulta os dados diretamente no banco", home.Corpo);
        Assert.DoesNotContain("consulta os dados pela API", home.Corpo);
        var verificacao = await ObterAsync(consulta, ambiente.WebAppUrl + "/Account/VerifyEmail");
        Assert.Equal(HttpStatusCode.OK, verificacao.Status);
        Assert.DoesNotContain(Aviso, verificacao.Corpo);
        Assert.DoesNotContain(Perfil, verificacao.Corpo);
        foreach (var caminho in new[] { "/VendedorApp", "/VendaApi", "/VendedorApi", "/ProjecaoApi?ano=3000" })
        {
            var pagina = await ObterAsync(consulta, ambiente.WebAppUrl + caminho);
            Assert.True(pagina.Status == HttpStatusCode.OK, caminho);
            Assert.DoesNotContain(Aviso, pagina.Corpo);
            Assert.Single(Regex.Matches(pagina.Corpo, Perfil).Cast<Match>());
        }

        var configuracao = await ambiente.ConfigurarAdministradorAsync("admin@example.invalid");
        Assert.True(configuracao.Codigo == 0, configuracao.Saida);
        Assert.DoesNotContain(Aviso, (await ObterAsync(visitante, ambiente.WebAppUrl + "/Account/Login")).Corpo);
        home = await ObterAsync(consulta, ambiente.WebAppUrl + "/");
        Assert.DoesNotContain(Aviso, home.Corpo);
        Assert.Contains(Perfil, home.Corpo);
        home = await LoginAsync(administrador, ambiente.WebAppUrl, "admin@example.invalid");
        Assert.Equal(ambiente.WebAppUrl + "/", home.Url);
        Assert.DoesNotContain(Aviso, home.Corpo);
        Assert.DoesNotContain(Perfil, home.Corpo);
        foreach (var caminho in new[] { "/VendedorApp", "/VendaApi", "/VendedorApi", "/ProjecaoApi" })
        {
            var pagina = await ObterAsync(administrador, ambiente.WebAppUrl + caminho);
            Assert.True(pagina.Status == HttpStatusCode.OK, caminho);
            Assert.DoesNotContain(Perfil, pagina.Corpo);
        }
    }

    [Fact]
    public async Task CadastroIniciaComPerfilConsulta()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var pagina = await ObterAsync(cliente, ambiente.WebAppUrl + "/Account/Register");
        var resultado = await EnviarFormularioAsync(cliente, ambiente.WebAppUrl + "/Account/Register", new()
        {
            ["Name"] = "Conta sintética",
            ["Email"] = "nova@example.invalid",
            ["Password"] = AmbienteIntegracao.Senha,
            ["ConfirmPassword"] = AmbienteIntegracao.Senha,
            ["__RequestVerificationToken"] = Antiforgery(pagina.Corpo)
        });
        Assert.Contains("/Account/RegisterConfirmation", resultado.Url);
        using var db = AmbienteIntegracao.Abrir(ambiente.UsuariosDb);
        using var comando = db.CreateCommand();
        comando.CommandText = "SELECT r.Name FROM AspNetUsers u JOIN AspNetUserRoles ur ON u.Id=ur.UserId " +
            "JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE u.NormalizedEmail=$email";
        comando.Parameters.AddWithValue("$email", "NOVA@EXAMPLE.INVALID");
        using var leitor = comando.ExecuteReader();
        Assert.True(leitor.Read());
        Assert.Equal("Consulta", leitor.GetString(0));
        Assert.False(leitor.Read());
    }

    [Fact]
    public async Task PerfisERevogacaoImediata()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var api = AmbienteIntegracao.CriarCliente();
        var adminToken = await TokenAsync(api, ambiente.WebApiUrl, "admin@example.invalid");
        var consultaToken = await TokenAsync(api, ambiente.WebApiUrl, "consulta@example.invalid");
        foreach (var token in new[] { adminToken, consultaToken })
            Assert.Equal(HttpStatusCode.OK, await ApiAsync(api, HttpMethod.Get, ambiente.WebApiUrl + "/api/v1/venda", token));

        var alteracoes = new (HttpMethod Metodo, string Caminho)[]
        {
            (HttpMethod.Post, "/api/v1/venda"), (HttpMethod.Put, "/api/v1/venda"), (HttpMethod.Delete, "/api/v1/venda/1"),
            (HttpMethod.Post, "/api/v1/vendedor"), (HttpMethod.Put, "/api/v1/vendedor"),
            (HttpMethod.Delete, "/api/v1/vendedor/1"), (HttpMethod.Patch, "/api/v1/vendedor/1/status"),
            (HttpMethod.Delete, "/api/v2/vendedor/1"),
            (HttpMethod.Post, "/api/v1/projecao"), (HttpMethod.Put, "/api/v1/projecao"),
            (HttpMethod.Put, "/api/v1/projecao/ano/3000"), (HttpMethod.Delete, "/api/v1/projecao/1"),
            (HttpMethod.Post, "/api/v3/foto/Upload"), (HttpMethod.Put, "/api/v3/foto/1"), (HttpMethod.Delete, "/api/v3/foto/1")
        };
        foreach (var (metodo, caminho) in alteracoes)
        {
            var status = await ApiAsync(api, metodo, ambiente.WebApiUrl + caminho, consultaToken, new { });
            Assert.True(status == HttpStatusCode.Forbidden, $"{metodo} {caminho}: {status}");
        }
        var projecao = ambiente.WebApiUrl + "/api/v1/projecao";
        Assert.Equal(HttpStatusCode.Forbidden, await ApiAsync(api, HttpMethod.Post, projecao, consultaToken, new { ano = "3000", valor = 10 }));
        Assert.Equal(HttpStatusCode.OK, await ApiAsync(api, HttpMethod.Post, projecao, adminToken, new { ano = "3000", valor = 10 }));
        Assert.Equal(1, (await ambiente.ConfigurarAdministradorAsync("consulta@example.invalid")).Codigo);

        using var admin = AmbienteIntegracao.CriarCliente();
        using var consulta = AmbienteIntegracao.CriarCliente();
        Assert.Equal(ambiente.WebAppUrl + "/", (await LoginAsync(admin, ambiente.WebAppUrl, "admin@example.invalid")).Url);
        Assert.Equal(ambiente.WebAppUrl + "/", (await LoginAsync(consulta, ambiente.WebAppUrl, "consulta@example.invalid")).Url);
        Assert.Equal(HttpStatusCode.Forbidden, (await ObterAsync(consulta, ambiente.WebAppUrl + "/Usuarios")).Status);
        using (var requisicao = new HttpRequestMessage(HttpMethod.Post, ambiente.WebAppUrl + "/VendaApi/CreateSale"))
        {
            requisicao.Headers.Add("X-Requested-With", "XMLHttpRequest");
            requisicao.Content = new ByteArrayContent([]);
            using var resposta = await consulta.SendAsync(requisicao);
            Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        }

        string adminId;
        string consultaId;
        using (var db = AmbienteIntegracao.Abrir(ambiente.UsuariosDb))
        {
            adminId = (string)AmbienteIntegracao.Escalar(db, "SELECT Id FROM AspNetUsers WHERE NormalizedEmail=$email",
                ("$email", "ADMIN@EXAMPLE.INVALID"))!;
            consultaId = (string)AmbienteIntegracao.Escalar(db, "SELECT Id FROM AspNetUsers WHERE NormalizedEmail=$email",
                ("$email", "CONSULTA@EXAMPLE.INVALID"))!;
        }
        Assert.Contains("já possui esse perfil", WebUtility.HtmlDecode((await AlterarPerfilAsync(admin, ambiente.WebAppUrl, adminId, "Administrador")).Corpo));
        Assert.Contains("último administrador", WebUtility.HtmlDecode((await AlterarPerfilAsync(admin, ambiente.WebAppUrl, adminId, "Consulta")).Corpo));
        await AlterarPerfilAsync(admin, ambiente.WebAppUrl, consultaId, "Administrador");
        Assert.Contains("/Account/Login", (await ObterAsync(consulta, ambiente.WebAppUrl + "/VendaApi")).Url);
        var atualizar = projecao + "/ano/3000";
        Assert.Equal(HttpStatusCode.NoContent, await ApiAsync(api, HttpMethod.Put, atualizar, consultaToken, new { valor = 20 }));
        await AlterarPerfilAsync(admin, ambiente.WebAppUrl, consultaId, "Consulta");
        Assert.Equal(HttpStatusCode.Forbidden, await ApiAsync(api, HttpMethod.Put, atualizar, consultaToken, new { valor = 20 }));
        await ambiente.PararWebAppAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await ApiAsync(api, HttpMethod.Put, atualizar, adminToken, new { valor = 20 }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigracaoPreservaDuplicatas(bool comHistorico)
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        var legado = Path.Combine(ambiente.Diretorio, $"legado-{comHistorico}.db");
        using (var origem = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
        using (var destino = AmbienteIntegracao.Abrir(legado))
        {
            foreach (var nome in new[] { "Fotos", "Projecoes", "Vendas", "Vendedores" })
            {
                var ddl = (string)AmbienteIntegracao.Escalar(origem,
                    "SELECT sql FROM sqlite_master WHERE type='table' AND name=$nome", ("$nome", nome))!;
                AmbienteIntegracao.Executar(destino, ddl);
            }
            AmbienteIntegracao.Executar(destino, "INSERT INTO Projecoes (Ano, Valor) VALUES ('2026',10), ('2026',20)");
            if (comHistorico)
            {
                AmbienteIntegracao.Executar(destino, "CREATE TABLE \"__EFMigrationsHistory\" (\"MigrationId\" TEXT PRIMARY KEY, \"ProductVersion\" TEXT NOT NULL)");
                AmbienteIntegracao.Executar(destino, "INSERT INTO \"__EFMigrationsHistory\" VALUES ('20261127233930_InitialSqlite', '9.0.0')");
            }
        }
        var resultado = await ambiente.IniciarApiLegadaAsync(legado);
        Assert.NotEqual(0, resultado.Codigo);
        Assert.Contains("duplicadas", resultado.Saida);
        using var db = AmbienteIntegracao.Abrir(legado);
        Assert.Equal(2L, AmbienteIntegracao.Escalar(db, "SELECT COUNT(*) FROM Projecoes"));
        var historico = AmbienteIntegracao.Escalar(db, "SELECT 1 FROM sqlite_master WHERE name='__EFMigrationsHistory'");
        Assert.Equal(comHistorico, historico != null);
        if (comHistorico)
            Assert.Equal(1L, AmbienteIntegracao.Escalar(db, "SELECT COUNT(*) FROM \"__EFMigrationsHistory\""));
    }

    [Fact]
    public async Task LoginDeveAplicarLimiteERetornar429()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();

        HttpStatusCode ultimoStatus = HttpStatusCode.OK;
        for (var tentativa = 1; tentativa <= 6; tentativa++)
        {
            using var resposta = await cliente.PostAsJsonAsync(
                ambiente.WebApiUrl + "/api/v1/auth/login",
                new { email = "inexistente@example.invalid", password = "senha-invalida" });
            ultimoStatus = resposta.StatusCode;
            if (tentativa == 6)
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, ultimoStatus);
                var corpo = await resposta.Content.ReadAsStringAsync();
                Assert.Contains("Muitas tentativas", corpo);
                Assert.Contains("Aguarde", corpo);
            }
        }
    }

    [Fact]
    public async Task RotasInternasExigemChaveEBloqueioRevogaOperacoesAdministrativas()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "admin@example.invalid");
        var login = new { email = "admin@example.invalid", password = AmbienteIntegracao.Senha };

        using var semChave = await cliente.PostAsJsonAsync(ambiente.WebAppUrl + "/api/auth/token", login);
        Assert.Equal(HttpStatusCode.Forbidden, semChave.StatusCode);
        using var chaveInvalida = new HttpRequestMessage(HttpMethod.Post, ambiente.WebAppUrl + "/api/auth/token")
        {
            Content = JsonContent.Create(login)
        };
        chaveInvalida.Headers.Add("X-Internal-Api-Key", Convert.ToBase64String(new byte[32]));
        using var respostaInvalida = await cliente.SendAsync(chaveInvalida);
        Assert.Equal(HttpStatusCode.Forbidden, respostaInvalida.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await ApiAsync(cliente, HttpMethod.Post,
            ambiente.WebAppUrl + "/api/auth/autorizar-administrador", token));

        var projecao = ambiente.WebApiUrl + "/api/v1/projecao";
        Assert.Equal(HttpStatusCode.OK, await ApiAsync(cliente, HttpMethod.Post, projecao, token,
            new { ano = "3000", valor = 10 }));
        using (var db = AmbienteIntegracao.Abrir(ambiente.UsuariosDb))
            AmbienteIntegracao.Executar(db, "UPDATE AspNetUsers SET LockoutEnd=$fim WHERE NormalizedEmail=$email",
                ("$fim", DateTimeOffset.UtcNow.AddMinutes(15).ToString("O")),
                ("$email", "ADMIN@EXAMPLE.INVALID"));

        Assert.Equal(HttpStatusCode.Unauthorized, await ApiAsync(cliente, HttpMethod.Put,
            projecao + "/ano/3000", token, new { valor = 20 }));
        Assert.Equal(HttpStatusCode.OK, await ApiAsync(cliente, HttpMethod.Get, projecao, token));
    }

    [Fact]
    public async Task LogoutExigePostETokenAntifalsificacao()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var home = await LoginAsync(cliente, ambiente.WebAppUrl, "consulta@example.invalid");

        using var get = await cliente.GetAsync(ambiente.WebAppUrl + "/Account/Logout");
        Assert.True(get.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.OK, (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendaApi")).Status);
        using var semToken = await cliente.PostAsync(ambiente.WebAppUrl + "/Account/Logout",
            new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);

        var resultado = await EnviarFormularioAsync(cliente, ambiente.WebAppUrl + "/Account/Logout", new()
        {
            ["__RequestVerificationToken"] = Antiforgery(home.Corpo)
        });
        Assert.Equal(HttpStatusCode.OK, resultado.Status);
        Assert.Contains("/Account/Login", (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendaApi")).Url);
    }

    [Fact]
    public async Task ChavesInternasDiferentesSinalizamServicoIndisponivel()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync(apiComChaveDiferente: true);
        using var cliente = AmbienteIntegracao.CriarCliente();
        using var resposta = await cliente.PostAsJsonAsync(ambiente.WebApiUrl + "/api/v1/auth/login",
            new { email = "admin@example.invalid", password = AmbienteIntegracao.Senha });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);

        using var requisicao = new HttpRequestMessage(HttpMethod.Post, ambiente.WebAppUrl + "/api/auth/token")
        {
            Content = JsonContent.Create(new { email = "admin@example.invalid", password = AmbienteIntegracao.Senha })
        };
        requisicao.Headers.Add("X-Internal-Api-Key",
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("synthetic-internal-key-32-bytes!")));
        using var tokenResposta = await cliente.SendAsync(requisicao);
        Assert.Equal(HttpStatusCode.OK, tokenResposta.StatusCode);
        using var json = JsonDocument.Parse(await tokenResposta.Content.ReadAsStringAsync());
        var token = json.RootElement.GetProperty("access_token").GetString()!;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await ApiAsync(cliente, HttpMethod.Post,
            ambiente.WebApiUrl + "/api/v1/projecao", token, new { ano = "3000", valor = 10 }));
    }

    [Fact]
    public async Task ServicosNaoIniciamComChaveInternaInvalida()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        var webApp = await ambiente.ConfigurarAdministradorAsync("", "chave-invalida");
        Assert.NotEqual(0, webApp.Codigo);
        Assert.Contains("InternalApi:Key", webApp.Saida);
        var webApi = await ambiente.IniciarApiLegadaAsync(ambiente.NegocioDb, "chave-invalida");
        Assert.NotEqual(0, webApi.Codigo);
        Assert.Contains("InternalApi:Key", webApi.Saida);
    }

    [Theory]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("127.0.0.2", HttpStatusCode.TemporaryRedirect)]
    public async Task WebAppAceitaProtocoloEncaminhadoApenasDeProxyConfiavel(string proxy, HttpStatusCode esperado)
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarWebAppComProxyAsync(proxy);
        using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, ambiente.WebAppUrl + "/Account/Login");
        requisicao.Headers.Add("X-Forwarded-Proto", "https");
        using var resposta = await cliente.SendAsync(requisicao);
        Assert.Equal(esperado, resposta.StatusCode);
    }

    [Fact]
    public async Task CorsDeveAceitarSomenteAOrigemConfigurada()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();

        using var permitida = new HttpRequestMessage(HttpMethod.Options, ambiente.WebApiUrl + "/api/v1/venda");
        permitida.Headers.TryAddWithoutValidation("Origin", "http://localhost:5085");
        permitida.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "GET");
        using var respostaPermitida = await cliente.SendAsync(permitida);
        Assert.Equal(HttpStatusCode.NoContent, respostaPermitida.StatusCode);
        Assert.Contains("http://localhost:5085",
            respostaPermitida.Headers.TryGetValues("Access-Control-Allow-Origin", out var origens)
                ? origens
                : []);

        using var naoPermitida = new HttpRequestMessage(HttpMethod.Options, ambiente.WebApiUrl + "/api/v1/venda");
        naoPermitida.Headers.TryAddWithoutValidation("Origin", "https://origem-invalida.example");
        naoPermitida.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "GET");
        using var respostaNaoPermitida = await cliente.SendAsync(naoPermitida);
        Assert.False(respostaNaoPermitida.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task RespostasDevemInformarCorrelationIdEPaginacao()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "admin@example.invalid");

        using var vendaRequisicao = new HttpRequestMessage(
            HttpMethod.Get,
            ambiente.WebApiUrl + "/api/v1/venda?pagina=1&tamanhoPagina=1");
        vendaRequisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        vendaRequisicao.Headers.TryAddWithoutValidation("X-Correlation-ID", "teste-correlation-123");
        using var vendaResposta = await cliente.SendAsync(vendaRequisicao);
        Assert.Equal(HttpStatusCode.OK, vendaResposta.StatusCode);
        Assert.True(vendaResposta.Headers.TryGetValues("X-Correlation-ID", out var correlationIds));
        Assert.Contains("teste-correlation-123", correlationIds);
        var vendas = JsonDocument.Parse(await vendaResposta.Content.ReadAsStringAsync());
        Assert.True(vendas.RootElement.GetArrayLength() <= 1);
    }

    [Theory]
    [InlineData("venda")]
    [InlineData("vendedor")]
    [InlineData("projecao")]
    [InlineData("foto")]
    public async Task PaginacaoOrdenaPorIdERejeitaDeslocamentoExcessivo(string recurso)
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "admin@example.invalid");
        var versao = recurso == "foto" ? "v3" : "v1";
        var caminho = ambiente.WebApiUrl + $"/api/{versao}/{recurso}";
        var ids = new List<long>();
        for (var pagina = 1; pagina <= 2; pagina++)
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Get,
                caminho + $"?pagina={pagina}&tamanhoPagina=1");
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resposta = await cliente.SendAsync(requisicao);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            ids.Add(json.RootElement.EnumerateArray().Single().GetProperty("id").GetInt64());
        }
        Assert.True(ids[0] < ids[1]);
        Assert.Equal(HttpStatusCode.BadRequest, await ApiAsync(cliente, HttpMethod.Get,
            caminho + "?pagina=2147483647&tamanhoPagina=200", token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InstalacaoRecusaBancoRelativoOuAusente(bool relativo)
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        var caminho = relativo ? "banco-relativo.db" : Path.Combine(ambiente.Diretorio, "banco-ausente.db");
        var resultados = await Task.WhenAll(
            ambiente.TentarIniciarComBancoInvalidoAsync("WebApp", caminho),
            ambiente.TentarIniciarComBancoInvalidoAsync("WebApi", caminho));

        foreach (var resultado in resultados)
        {
            Assert.NotEqual(0, resultado.Codigo);
            Assert.Contains("caminho absoluto de um arquivo SQLite existente", resultado.Saida);
        }
        Assert.False(File.Exists(ambiente.UsuariosDb));
        Assert.False(File.Exists(ambiente.NegocioDb));
        if (!relativo)
            Assert.False(File.Exists(caminho));
    }

    [Fact]
    public async Task VendasClassicasMantemCentavosEAtualizamOsDoisAnosNoMesmoBanco()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        using (AmbienteIntegracao.Abrir(ambiente.NegocioDb)) { }
        await ambiente.IniciarAsync(exigirBancoExistente: true);
        using var administrador = AmbienteIntegracao.CriarCliente();
        var url = ambiente.WebAppUrl;
        await LoginAsync(administrador, url, "admin@example.invalid");
        var tela = await ObterAsync(administrador, url + "/VendaApi");
        Assert.Equal(HttpStatusCode.OK, tela.Status);
        Assert.Contains("__Invariant: 'Valor'", tela.Corpo);
        var token = Antiforgery(tela.Corpo);

        async Task<decimal> TotalAsync(int ano)
        {
            var resposta = await EnviarFormularioAsync(administrador, url + "/VendedorApp/UpdateYear", new()
            {
                ["ano"] = ano.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["__RequestVerificationToken"] = token
            });
            Assert.Equal(HttpStatusCode.OK, resposta.Status);
            using var painel = JsonDocument.Parse(resposta.Corpo);
            return painel.RootElement.GetProperty("totalVendasAtivas").GetDecimal();
        }

        async Task<JsonDocument> SalvarAsync(HttpMethod metodo, string caminho, Dictionary<string, string> campos)
        {
            campos["__Invariant"] = "Valor";
            campos["__RequestVerificationToken"] = token;
            using var formulario = new FormUrlEncodedContent(campos);
            using var requisicao = new HttpRequestMessage(metodo, url + caminho) { Content = formulario };
            using var resposta = await administrador.SendAsync(requisicao);
            var corpo = await resposta.Content.ReadAsStringAsync();
            Assert.True(resposta.IsSuccessStatusCode, corpo);
            return JsonDocument.Parse(corpo);
        }

        var anoAtual = WebApi.Infrastructure.HoraBrasil.Hoje.Year;
        var anoAnterior = anoAtual - 1;
        var totalAnterior = await TotalAsync(anoAnterior);
        var totalAtual = await TotalAsync(anoAtual);
        const string descricao = "Venda clássica de teste com centavos";

        using var criacao = await SalvarAsync(HttpMethod.Post, "/VendaApi/CreateSale", new()
        {
            ["VendedorId"] = "1", ["Descricao"] = descricao, ["Valor"] = "137.42",
            ["DtInclusao"] = $"{anoAnterior}-12-31T12:00:00"
        });
        var criada = criacao.RootElement.EnumerateArray().Single(venda => venda.GetProperty("descricao").GetString() == descricao);
        var id = criada.GetProperty("id").GetInt64();
        Assert.Equal(137.42m, criada.GetProperty("valor").GetDecimal());
        Assert.EndsWith("137,42", criada.GetProperty("valorCurrency").GetString());
        var tabela = await ObterAsync(administrador, url + "/VendaApi");
        Assert.Equal(HttpStatusCode.OK, tabela.Status);
        Assert.Contains("137,42", tabela.Corpo);
        Assert.Equal($"31/12/{anoAnterior}", criada.GetProperty("dtInclusaoStr").GetString());
        Assert.Equal(totalAnterior + 137.42m, await TotalAsync(anoAnterior));
        Assert.Equal(totalAtual, await TotalAsync(anoAtual));

        using var edicao = await SalvarAsync(HttpMethod.Put, "/VendaApi/UpdateSale", new()
        {
            ["Id"] = id.ToString(System.Globalization.CultureInfo.InvariantCulture), ["VendedorId"] = "1",
            ["Descricao"] = descricao, ["Valor"] = "201.77", ["DtInclusao"] = $"{anoAtual}-01-01T12:00:00"
        });
        var editada = edicao.RootElement.EnumerateArray().Single(venda => venda.GetProperty("id").GetInt64() == id);
        Assert.Equal(201.77m, editada.GetProperty("valor").GetDecimal());
        Assert.EndsWith("201,77", editada.GetProperty("valorCurrency").GetString());
        Assert.Equal($"01/01/{anoAtual}", editada.GetProperty("dtInclusaoStr").GetString());
        Assert.Equal(totalAnterior, await TotalAsync(anoAnterior));
        Assert.Equal(totalAtual + 201.77m, await TotalAsync(anoAtual));
    }

    [Fact]
    public async Task PainelRenderizaMetaRedistribuidaERejeitaAnoInvalido()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        await LoginAsync(cliente, ambiente.WebAppUrl, "admin@example.invalid");
        using (var db = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
        {
            AmbienteIntegracao.Executar(db, "UPDATE Vendedores SET Situacao='Inativo' WHERE Id=(SELECT MIN(Id) FROM Vendedores)");
            AmbienteIntegracao.Executar(db, "UPDATE Projecoes SET Valor=3000000000 WHERE Ano='2026'");
        }
        var painel = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp?ano=2026");
        Assert.Equal(HttpStatusCode.OK, painel.Status);
        Assert.Contains("3.000.000.000", painel.Corpo);

        var lista = await ObterAsync(cliente, ambiente.WebAppUrl + "/ProjecaoApi");
        Assert.Equal(HttpStatusCode.OK, lista.Status);
        Assert.Contains("3.000.000.000", lista.Corpo);
        var metas = await ObterAsync(cliente, ambiente.WebAppUrl + "/ProjecaoApi/Listar");
        Assert.Equal(HttpStatusCode.OK, metas.Status);
        using var metasJson = JsonDocument.Parse(metas.Corpo);
        Assert.Contains(metasJson.RootElement.EnumerateArray(), item =>
            item.GetProperty("ano").GetInt32() == 2026 && item.GetProperty("valor").GetInt64() == 3_000_000_000);
        Assert.Contains(metasJson.RootElement.EnumerateArray(), item => item.GetProperty("ano").GetInt32() == 2025);

        var pagina = await ObterAsync(cliente, ambiente.WebAppUrl + "/Account/Login");
        var atualizacao = await EnviarFormularioAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/UpdateYear", new()
        {
            ["ano"] = "2026", ["__RequestVerificationToken"] = Antiforgery(pagina.Corpo)
        });
        using var json = JsonDocument.Parse(atualizacao.Corpo);
        var metaIndividual = json.RootElement.GetProperty("projecaoIndividualCurrency").GetString();
        Assert.Contains(WebUtility.HtmlEncode(metaIndividual!), painel.Corpo);
        Assert.Equal(HttpStatusCode.BadRequest, (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp?ano=9999")).Status);
    }

    [Fact]
    public async Task AtualizaMetasPorGrupoAoTrocarAnoEInativarVendedor()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var url = ambiente.WebAppUrl;
        await LoginAsync(cliente, url, "admin@example.invalid");
        var tela = await ObterAsync(cliente, url + "/VendedorApp?ano=2026");
        var token = Antiforgery(tela.Corpo);
        Assert.Contains("data-grupo=\"Externos\"", tela.Corpo);

        async Task<JsonDocument> AtualizarAsync(string acao, string ano, string? id = null)
        {
            var campos = new Dictionary<string, string> { ["ano"] = ano, ["__RequestVerificationToken"] = token };
            if (id != null)
                campos["id"] = id;
            var resposta = await EnviarFormularioAsync(cliente, url + "/VendedorApp/" + acao, campos);
            Assert.Equal(HttpStatusCode.OK, resposta.Status);
            return JsonDocument.Parse(resposta.Corpo);
        }

        static decimal MetaExterna(JsonDocument painel) => painel.RootElement.GetProperty("metasPorGrupo")
            .EnumerateArray().Single(grupo => grupo.GetProperty("grupo").GetString() == "Externos")
            .GetProperty("meta").GetDecimal();

        using var anoAtual = await AtualizarAsync("UpdateYear", "2026");
        using var anoAnterior = await AtualizarAsync("UpdateYear", "2025");
        Assert.True(MetaExterna(anoAtual) > 0);
        Assert.True(MetaExterna(anoAnterior) > 0);
        Assert.NotEqual(MetaExterna(anoAtual), MetaExterna(anoAnterior));
        var externoId = anoAtual.RootElement.GetProperty("vendedores").EnumerateArray()
            .Single(vendedor => vendedor.GetProperty("relacionamento").GetString() == "Externo")
            .GetProperty("id").GetRawText();
        using var aposInativar = await AtualizarAsync("Delete", "2026", externoId);
        Assert.Equal(0m, MetaExterna(aposInativar));
    }

    [Fact]
    public async Task DetalhesSeparamCadastroEVendasDoAnoSelecionado()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        await LoginAsync(cliente, ambiente.WebAppUrl, "consulta@example.invalid");
        using (var db = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
        {
            AmbienteIntegracao.Executar(db, "UPDATE Vendas SET DtExclusao='2025-12-31' WHERE Id=" +
                "(SELECT Id FROM Vendas WHERE VendedorId=1 AND substr(DtInclusao,1,4)='2025' ORDER BY DtInclusao LIMIT 1)");
        }

        var detalhe2025 = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=2025");
        var texto2025 = WebUtility.HtmlDecode(detalhe2025.Corpo);
        Assert.Equal(HttpStatusCode.OK, detalhe2025.Status);
        Assert.Contains("574.000", texto2025);
        Assert.Contains("666.666", texto2025);
        Assert.Contains("92.666", texto2025);
        Assert.Contains("<dd>4</dd>", texto2025);
        Assert.DoesNotContain("Venda de demonstração 2026", texto2025);
        Assert.DoesNotContain("Número do documento", texto2025);

        var detalhe2026 = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=2026");
        var texto2026 = WebUtility.HtmlDecode(detalhe2026.Corpo);
        Assert.Equal(HttpStatusCode.OK, detalhe2026.Status);
        Assert.Contains("740.000", texto2026);
        Assert.Contains("23.334", texto2026);
        Assert.Contains("<dd>5</dd>", texto2026);
        Assert.DoesNotContain("Venda de demonstração 2025", texto2026);

        var semMeta = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=2024");
        Assert.Contains("Meta não definida", WebUtility.HtmlDecode(semMeta.Corpo));
        Assert.Contains("Nenhuma venda registrada", WebUtility.HtmlDecode(semMeta.Corpo));
        Assert.Equal(HttpStatusCode.BadRequest, (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=9999")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=999999&ano=2025")).Status);

        using (var db = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
        {
            AmbienteIntegracao.Executar(db, "UPDATE Vendedores SET Situacao='Inativo', DtExclusao='2026-10-10 12:00:00' WHERE Id=6");
        }
        var detalheRedistribuido = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=1&ano=2025");
        Assert.Contains("675.000", WebUtility.HtmlDecode(detalheRedistribuido.Corpo));
        var detalheInativo = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApp/Details?id=6&ano=2025");
        Assert.Contains("666.666", WebUtility.HtmlDecode(detalheInativo.Corpo));

        var cadastro = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApi/Details?id=1");
        var textoCadastro = WebUtility.HtmlDecode(cadastro.Corpo);
        Assert.Equal(HttpStatusCode.OK, cadastro.Status);
        Assert.Contains("Ana Costa", textoCadastro);
        Assert.Contains("11266798528", textoCadastro);
        Assert.Contains("Data de inclusão", textoCadastro);
        Assert.DoesNotContain("Data de inclusão</dt><dd>-", textoCadastro);
        Assert.DoesNotContain("Total vendido", textoCadastro);
        Assert.Equal(HttpStatusCode.NotFound, (await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApi/Details?id=999999")).Status);
        var cadastroInativo = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApi/Details?id=6");
        Assert.Contains("10/10/2026", WebUtility.HtmlDecode(cadastroInativo.Corpo));
        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "consulta@example.invalid");
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, ambiente.WebApiUrl + "/api/v1/vendedor/6");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await cliente.SendAsync(requisicao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var vendedorJson = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal("2026-10-10", vendedorJson.RootElement.GetProperty("dtExclusao").GetString());
        Assert.Equal("Mariana Souza", vendedorJson.RootElement.GetProperty("nomeCompleto").GetString());

        var paginaApi = await ObterAsync(cliente, ambiente.WebAppUrl + "/VendedorApi");
        Assert.Matches("data-vendor-action=\"details\" data-id=\"1\"[^>]*>Ana Costa</button>", paginaApi.Corpo);
        Assert.Matches("data-vendor-action=\"details\" data-id=\"1\"[^>]*title=\"Detalhes\"", paginaApi.Corpo);
    }

    [Fact]
    public async Task ListaDeFotosDeveNaoExporConteudoBinario()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();
        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "admin@example.invalid");

        using var requisicao = new HttpRequestMessage(
            HttpMethod.Get,
            ambiente.WebApiUrl + "/api/v3/foto?pagina=1&tamanhoPagina=1");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var resposta = await cliente.SendAsync(requisicao);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("ConteudoArquivo", corpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("conteudoArquivo", corpo);
    }

    [Fact]
    public async Task SwaggerDeveEstarDisponivelNoAmbienteDeDevelopment()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();

        using var resposta = await cliente.GetAsync(ambiente.WebApiUrl + "/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task HealthEMetricsDevemSerExpostos()
    {
        await using var ambiente = new AmbienteIntegracao(projetos);
        await ambiente.IniciarAsync();
        using var cliente = AmbienteIntegracao.CriarCliente();

        using var health = await cliente.GetAsync(ambiente.WebApiUrl + "/health/live");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var healthBody = await health.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"ok\"", healthBody);

        var token = await TokenAsync(cliente, ambiente.WebApiUrl, "admin@example.invalid");
        using (var db = AmbienteIntegracao.Abrir(ambiente.NegocioDb))
            AmbienteIntegracao.Executar(db, """DROP TABLE "Projecoes";""");
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, ambiente.WebApiUrl + "/api/v1/projecao");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        requisicao.Headers.Add("X-Correlation-ID", "erro-sintetico");
        using var erro = await cliente.SendAsync(requisicao);
        Assert.Equal(HttpStatusCode.InternalServerError, erro.StatusCode);
        Assert.Equal("erro-sintetico", Assert.Single(erro.Headers.GetValues("X-Correlation-ID")));

        using var metrics = await cliente.GetAsync(ambiente.WebApiUrl + "/metrics");
        Assert.Equal(HttpStatusCode.OK, metrics.StatusCode);
        var metricsBody = await metrics.Content.ReadAsStringAsync();
        Assert.Contains("http_server", metricsBody);
        Assert.Matches(@"webapi_erros_total\{[^\n]*http_response_status_code=""500""[^\n]*\}\s+1", metricsBody);
    }

    private static async Task<string> TokenAsync(HttpClient cliente, string url, string email)
    {
        using var resposta = await cliente.PostAsJsonAsync(url + "/api/v1/auth/login", new { email, password = AmbienteIntegracao.Senha });
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, corpo);
        using var json = JsonDocument.Parse(corpo);
        return json.RootElement.GetProperty("access_token").GetString()!;
    }

    private static async Task<HttpStatusCode> ApiAsync(HttpClient cliente, HttpMethod metodo, string url, string token, object? dados = null)
    {
        using var requisicao = new HttpRequestMessage(metodo, url);
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (dados != null)
            requisicao.Content = JsonContent.Create(dados);
        using var resposta = await cliente.SendAsync(requisicao);
        return resposta.StatusCode;
    }

    private static async Task<Resposta> LoginAsync(HttpClient cliente, string url, string email)
    {
        var pagina = await ObterAsync(cliente, url + "/Account/Login");
        return await EnviarFormularioAsync(cliente, url + "/Account/Login", new()
        {
            ["Email"] = email,
            ["Password"] = AmbienteIntegracao.Senha,
            ["__RequestVerificationToken"] = Antiforgery(pagina.Corpo)
        });
    }

    private static async Task<Resposta> AlterarPerfilAsync(HttpClient cliente, string url, string id, string perfil)
    {
        var pagina = await ObterAsync(cliente, url + "/Usuarios");
        return await EnviarFormularioAsync(cliente, url + "/Usuarios/AlterarPerfil", new()
        {
            ["id"] = id, ["perfil"] = perfil, ["__RequestVerificationToken"] = Antiforgery(pagina.Corpo)
        });
    }

    private static string Antiforgery(string html)
    {
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        Assert.True(token.Success, "Token antifalsificação não encontrado.");
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private static async Task<Resposta> ObterAsync(HttpClient cliente, string url)
    {
        using var resposta = await cliente.GetAsync(url);
        return new(resposta.StatusCode, await resposta.Content.ReadAsStringAsync(), resposta.RequestMessage!.RequestUri!.ToString());
    }

    private static async Task<Resposta> EnviarFormularioAsync(HttpClient cliente, string url, Dictionary<string, string> campos)
    {
        using var conteudo = new FormUrlEncodedContent(campos);
        using var resposta = await cliente.PostAsync(url, conteudo);
        return new(resposta.StatusCode, await resposta.Content.ReadAsStringAsync(), resposta.RequestMessage!.RequestUri!.ToString());
    }

    private record Resposta(HttpStatusCode Status, string Corpo, string Url);
}
