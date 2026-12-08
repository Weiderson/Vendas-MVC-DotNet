using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers
{
    [Authorize]
    public class VendedorAppController : Controller
    {
        private readonly Data.AppContext _db;
        private readonly WebApiClientFactory _clientFactory;
        private readonly ILogger<VendedorAppController> _logger;
        private readonly IPainelVendedoresService _painelVendedoresService;

        public VendedorAppController(
            Data.AppContext db,
            WebApiClientFactory clientFactory,
            ILogger<VendedorAppController> logger,
            IPainelVendedoresService painelVendedoresService)
        {
            _db = db;
            _clientFactory = clientFactory;
            _logger = logger;
            _painelVendedoresService = painelVendedoresService;
        }

        public async Task<IActionResult> Index(bool incluirInativos = false, int? ano = null)
        {
            if (ano is < 1000 or > 9998)
                return BadRequest("Informe um ano entre 1000 e 9998.");
            var painel = await _painelVendedoresService.ObterAsync(
                incluirInativos, ano, HttpContext.RequestAborted);
            ViewData["totalvenda"] = string.Format(new CultureInfo("pt-BR", false), "{0:c0}", painel.TotalVendasAtivas);
            ViewData["totalvendaNumerico"] = painel.TotalVendasAtivas;
            ViewData["projecao"] = painel.Projecao;
            ViewData["projecaoIndividual"] = painel.ProjecaoIndividual;
            ViewData["qtdvendedores"] = painel.QuantidadeVendedoresAtivos;
            ViewData["qtdvendedoresPlanejada"] = painel.QuantidadeVendedoresPlanejada;
            ViewData["projecaoIndividualOriginal"] = painel.ProjecaoIndividualOriginal;
            ViewData["vendasInativosAno"] = painel.VendasInativosAno;
            ViewData["anoSelecionado"] = painel.AnoSelecionado;
            ViewData["anosComVendas"] = painel.AnosComVendas;
            ViewData["IncluirInativos"] = incluirInativos;

            return View(painel.Vendedores);
        }

        public async Task<IActionResult> Details(long? id, int? ano)
        {
            if (id is null or <= 0)
                return NotFound();
            if (ano is < 1000 or > 9998)
                return BadRequest("Informe um ano entre 1000 e 9998.");

            var cancellationToken = HttpContext.RequestAborted;
            var painel = await _painelVendedoresService.ObterAsync(true, ano, cancellationToken);
            var vendedor = painel.Vendedores.FirstOrDefault(v => v.Id == id);
            if (vendedor == null)
                return NotFound();

            var inicioAno = new DateTime(painel.AnoSelecionado, 1, 1);
            var fimAno = inicioAno.AddYears(1);
            var vendas = await _db.Vendas.AsNoTracking()
                .Where(v => v.VendedorId == id && v.DtExclusao == null &&
                    v.DtInclusao >= inicioAno && v.DtInclusao < fimAno)
                .OrderByDescending(v => v.DtInclusao)
                .ThenByDescending(v => v.Id)
                .ToListAsync(cancellationToken);

            Foto? foto = await _db.Fotos
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.VendedorId == id, cancellationToken);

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
            return PartialView(@"~/Views/VendedorApp/Details.cshtml", new DetalhesVendasVendedorViewModel
            {
                Vendedor = vendedor,
                Ano = painel.AnoSelecionado,
                ProjecaoAnual = painel.Projecao,
                Vendas = vendas
            });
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
            if (ano is < 1000 or > 9998)
                return BadRequest("Informe um ano entre 1000 e 9998.");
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
            if (ano is < 1000 or > 9998)
                return BadRequest("Informe um ano entre 1000 e 9998.");
            HttpClient client;
            try
            {
                client = await _clientFactory.CreateAsync();
            }
            catch (UnauthorizedAccessException)
            {
                return Unauthorized();
            }

            using var clientScope = client;
            client.Timeout = TimeSpan.FromSeconds(15);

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