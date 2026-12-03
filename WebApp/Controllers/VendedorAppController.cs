using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers
{
    [Authorize]
    public class VendedorAppController : Controller
    {
        private readonly Data.AppContext _db;
        private readonly UserManager<Users> _userManager;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<VendedorAppController> _logger;
        private readonly IPainelVendedoresService _painelVendedoresService;

        public VendedorAppController(
            Data.AppContext db,
            UserManager<Users> userManager,
            IJwtTokenService jwtTokenService,
            IHttpClientFactory httpClientFactory,
            ILogger<VendedorAppController> logger,
            IPainelVendedoresService painelVendedoresService)
        {
            _db = db;
            _userManager = userManager;
            _jwtTokenService = jwtTokenService;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _painelVendedoresService = painelVendedoresService;
        }

        public async Task<IActionResult> Index(bool incluirInativos = false, int? ano = null)
        {
            var painel = await _painelVendedoresService.ObterAsync(
                incluirInativos, ano, HttpContext.RequestAborted);
            ViewData["totalvenda"] = string.Format(new CultureInfo("pt-BR", false), "{0:c0}", painel.TotalVendasAtivas);
            ViewData["totalvendaNumerico"] = painel.TotalVendasAtivas;
            ViewData["projecao"] = painel.Projecao;
            ViewData["qtdvendedores"] = painel.QuantidadeVendedoresAtivos;
            ViewData["qtdvendedoresPlanejada"] = painel.QuantidadeVendedoresPlanejada;
            ViewData["projecaoIndividualOriginal"] = painel.ProjecaoIndividualOriginal;
            ViewData["vendasInativosAno"] = painel.VendasInativosAno;
            ViewData["anoSelecionado"] = painel.AnoSelecionado;
            ViewData["anosComVendas"] = painel.AnosComVendas;
            ViewData["IncluirInativos"] = incluirInativos;

            return View(painel.Vendedores);
        }

        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
                return NotFound();

            Vendedor? vendedor = await _db.Vendedores.FindAsync(id);
            if (vendedor == null)
                return NotFound();

            if (vendedor.DtInclusao.Kind != DateTimeKind.Unspecified)
                vendedor.DtInclusao = HoraBrasil.Converter(vendedor.DtInclusao);
            if (vendedor.DtExclusao.HasValue)
            {
                var exclusao = vendedor.DtExclusao.Value;
                vendedor.DtExclusao = HoraBrasil.Converter(exclusao);
            }

            if (!vendedor.Situacao.Equals("Ativo", StringComparison.OrdinalIgnoreCase)
                && !vendedor.Situacao.Equals("Inativo", StringComparison.OrdinalIgnoreCase))
            {
                vendedor.Situacao = vendedor.DtExclusao.HasValue
                    ? "Inativo"
                    : "Ativo";
            }

            var totalVendas = await _db.Vendas
                .Where(v => v.VendedorId == vendedor.Id && v.DtExclusao == null)
                .SumAsync(v => (decimal?)v.Valor) ?? 0m;
            vendedor.ValorTotal = totalVendas.ToString("C0", CultureInfo.GetCultureInfo("pt-BR"));

            Foto? foto = await _db.Fotos
                .FirstOrDefaultAsync(f => f.VendedorId == id, CancellationToken.None);

            if (foto != null)
            {
                var contentType = foto.TipoArquivo switch
                {
                    "image/png" => "image/png",
                    "image/jpeg" => "image/jpeg",
                    _ => null
                };

                if (contentType != null)
                {
                    ViewBag.Base64String = $"data:{contentType};base64," +
                        Convert.ToBase64String(foto.ConteudoArquivo);
                }
            }
            return PartialView(@"~/Views/VendedorApp/Details.cshtml", vendedor);
        }

        [HttpPost]
        [Authorize(Roles = PerfisAcesso.Administrador)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(long id, bool incluirInativos = false, int? ano = null)
        {
            return await AtualizarStatusAsync(id, ativo: false, incluirInativos: incluirInativos, ano: ano);
        }

        [HttpPost]
        [Authorize(Roles = PerfisAcesso.Administrador)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivate(long id, bool incluirInativos = false, int? ano = null)
        {
            return await AtualizarStatusAsync(id, ativo: true, incluirInativos: incluirInativos, ano: ano);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateYear(
            int ano,
            bool incluirInativos = false)
        {
            var painel = await _painelVendedoresService.ObterAsync(
                incluirInativos, ano, HttpContext.RequestAborted);
            var cultura = CultureInfo.GetCultureInfo("pt-BR");

            return Json(new
            {
                totalVendasAtivas = painel.TotalVendasAtivas,
                totalVendasAtivasCurrency = painel.TotalVendasAtivas.ToString("C0", cultura),
                projecao = painel.Projecao,
                quantidadeVendedoresAtivos = painel.QuantidadeVendedoresAtivos,
                projecaoIndividual = painel.ProjecaoIndividual,
                projecaoIndividualCurrency = painel.ProjecaoIndividual.ToString("C", cultura),
                projecaoIndividualOriginal = painel.ProjecaoIndividualOriginal,
                quantidadeVendedoresPlanejada = painel.QuantidadeVendedoresPlanejada,
                vendasInativosAno = painel.VendasInativosAno,
                anoSelecionado = painel.AnoSelecionado,
                anosComVendas = painel.AnosComVendas,
                vendedores = painel.Vendedores.Select(v => new
                {
                    id = v.Id,
                    nomeCompleto = v.NomeCompleto,
                    email = v.Email,
                    relacionamento = v.Relacionamento,
                    valorTotal = v.ValorTotal,
                    valorTotalCurrency = v.ValorTotalCurrency,
                    perc = v.Perc,
                    situacao = v.Situacao,
                    metaIndividual = v.MetaIndividual,
                    metaIndividualCurrency = v.MetaIndividualCurrency,
                    inativo = v.Situacao.Equals("Inativo", StringComparison.OrdinalIgnoreCase)
                })
            });
        }

        private async Task<IActionResult> AtualizarStatusAsync(
            long id,
            bool ativo,
            bool incluirInativos,
            int? ano)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = userId == null ? null : await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            var token = await _jwtTokenService.CreateTokenAsync(user);
            using var client = _httpClientFactory.CreateClient(WebApiClientSettings.ClientName);
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token.AccessToken);

            HttpResponseMessage response;
            try
            {
                response = await client.PatchAsJsonAsync(
                    $"api/v1/vendedor/{id}/status",
                    new { ativo });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Não foi possível acessar a API para atualizar o vendedor {VendedorId}.", id);
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { message = "A API está indisponível. Tente novamente." });
            }
            catch (TaskCanceledException ex) when (!HttpContext.RequestAborted.IsCancellationRequested)
            {
                _logger.LogError(ex, "A API excedeu o tempo limite ao atualizar o vendedor {VendedorId}.", id);
                return StatusCode(
                    StatusCodes.Status504GatewayTimeout,
                    new { message = "A API demorou para responder. Tente novamente." });
            }

            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return NotFound();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "A API retornou {StatusCode} ao atualizar o vendedor {VendedorId}.",
                        (int)response.StatusCode,
                        id);
                    return StatusCode(
                        StatusCodes.Status502BadGateway,
                        new { message = "A API não conseguiu atualizar o vendedor." });
                }
            }

            var painel = await _painelVendedoresService.ObterAsync(
                incluirInativos, ano, HttpContext.RequestAborted);
            var cultura = CultureInfo.GetCultureInfo("pt-BR");
            return Json(new
            {
                totalVendasAtivas = painel.TotalVendasAtivas,
                totalVendasAtivasCurrency = painel.TotalVendasAtivas.ToString("C0", cultura),
                projecao = painel.Projecao,
                quantidadeVendedoresAtivos = painel.QuantidadeVendedoresAtivos,
                projecaoIndividual = painel.ProjecaoIndividual,
                projecaoIndividualCurrency = painel.ProjecaoIndividual.ToString("C", cultura),
                projecaoIndividualOriginal = painel.ProjecaoIndividualOriginal,
                quantidadeVendedoresPlanejada = painel.QuantidadeVendedoresPlanejada,
                vendasInativosAno = painel.VendasInativosAno,
                anoSelecionado = painel.AnoSelecionado,
                vendedores = painel.Vendedores.Select(v => new
                {
                    id = v.Id,
                    nomeCompleto = v.NomeCompleto,
                    email = v.Email,
                    relacionamento = v.Relacionamento,
                    valorTotal = v.ValorTotal,
                    valorTotalCurrency = v.ValorTotalCurrency,
                    perc = v.Perc,
                    situacao = v.Situacao,
                    metaIndividual = v.MetaIndividual,
                    metaIndividualCurrency = v.MetaIndividualCurrency,
                    inativo = v.Situacao.Equals("Inativo", StringComparison.OrdinalIgnoreCase)
                })
            });
        }

    }
}