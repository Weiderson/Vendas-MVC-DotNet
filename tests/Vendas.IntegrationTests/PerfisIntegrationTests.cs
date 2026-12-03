using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vendas.IntegrationTests;

public sealed class PerfisIntegrationTests(ProjetosFixture projetos) : IClassFixture<ProjetosFixture>
{
    private const string Aviso = "Nenhum administrador configurado";
    private const string Perfil = "Perfil de consulta";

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

        using var metrics = await cliente.GetAsync(ambiente.WebApiUrl + "/metrics");
        Assert.Equal(HttpStatusCode.OK, metrics.StatusCode);
        var metricsBody = await metrics.Content.ReadAsStringAsync();
        Assert.Contains("http_server", metricsBody);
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
