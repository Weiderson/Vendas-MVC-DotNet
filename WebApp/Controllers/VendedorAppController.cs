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
using Controller = Microsoft.AspNetCore.Mvc.Controller;
using HttpPostAttribute = Microsoft.AspNetCore.Mvc.HttpPostAttribute;

namespace WebApp.Controllers
{
    [Authorize]
    public class VendedorAppController : Controller
    {
        #region SESSÃO DESTINADA A VARIÁVEIS

        private readonly Data.AppContext _db;
        private readonly UserManager<Users> _userManager;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<VendedorAppController> _logger;
        private readonly Uri _apiBaseAddress;

        public VendedorAppController(
            Data.AppContext db,
            UserManager<Users> userManager,
            IJwtTokenService jwtTokenService,
            IHttpClientFactory httpClientFactory,
            IWebHostEnvironment environment,
            ILogger<VendedorAppController> logger)
        {
            _db = db;
            _userManager = userManager;
            _jwtTokenService = jwtTokenService;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _apiBaseAddress = environment.IsDevelopment()
                ? new Uri("http://localhost:5152/")
                : new Uri("https://localhost:8081/");
        }

        #endregion SESSÃO DESTINADA A VARIÁVEIS

        #region SESSÃO DESTINADA AOS MÉTODOS DOS CONTROLADORES
        public async Task<IActionResult> Index(bool incluirInativos = false)
        {
            var painel = await ObterDadosPainelAsync(incluirInativos);
            ViewData["totalvenda"] = string.Format(new CultureInfo("pt-BR", false), "{0:c0}", painel.TotalVendasAtivas);
            ViewData["totalvendaNumerico"] = painel.TotalVendasAtivas;
            ViewData["projecao"] = painel.Projecao;
            ViewData["qtdvendedores"] = painel.QuantidadeVendedoresAtivos;
            ViewData["IncluirInativos"] = incluirInativos;

            return View(painel.Vendedores);
        }

        private async Task<(List<VendedorVM> Vendedores, decimal TotalVendasAtivas, int Projecao, int QuantidadeVendedoresAtivos, long ProjecaoIndividual)> ObterDadosPainelAsync(bool incluirInativos)
        {
            int quantidadeVendedoresAtivos = await _db.Vendedores.CountAsync(v => v.DtExclusao == null);
            var ano = DateTime.Now.Year.ToString();
            var projecaoTexto = _db.Projecoes.FirstOrDefault(p => p.Ano == ano)?.Valor.ToString();
            long projecao = Convert.ToInt64(projecaoTexto);
            var vendedores = await (from v in _db.Vendedores
                                    join ve in _db.Vendas on v.Id equals ve.VendedorId
                                    into agrupado
                                    let total = agrupado.Where(a => a.DtExclusao == null).Sum(ve => ve.Valor)
                                    let dt = agrupado.Select(ve => ve.DtInclusao).First()
                                    select new VendedorVM
                                    {
                                        Id = v.Id,
                                        NomeCompleto = v.NomeCompleto,
                                        Email = v.Email,
                                        Telefone = v.Telefone,
                                        Relacionamento = v.Relacionamento,
                                        DtInclusao = v.DtInclusao,
                                        DtExclusao = v.DtExclusao,
                                        DtExclusaoV = dt,
                                        Situacao = v.Situacao,
                                        ValorTotal = total
                                    }).ToListAsync();

            long projecaoIndividual = quantidadeVendedoresAtivos > 0
                ? projecao / quantidadeVendedoresAtivos
                : 0;
            foreach (var vendedor in vendedores)
            {
                vendedor.ValorTotalCurrency = string.Format(
                    new CultureInfo("pt-BR", false),
                    "{0:c0}",
                    vendedor.ValorTotal);
                vendedor.Perc = projecaoIndividual > 0
                    ? (vendedor.ValorTotal / projecaoIndividual).ToString("0.00%", CultureInfo.GetCultureInfo("pt-BR"))
                    : "0.00%";
                if (vendedor.DtExclusao != null)
                {
                    vendedor.Situacao = "Inativo";
                }
            }

            var vendedoresAtivos = vendedores
                .Where(v => v.DtExclusao == null)
                .OrderByDescending(v => v.ValorTotal)
                .ThenByDescending(v => v.NomeCompleto)
                .ToList();
            var vendedoresParaGrid = incluirInativos
                ? vendedores.OrderByDescending(v => v.ValorTotal).ThenByDescending(v => v.NomeCompleto).ToList()
                : vendedoresAtivos;

            return (
                vendedoresParaGrid,
                vendedoresAtivos.Sum(v => v.ValorTotal),
                Convert.ToInt32(projecao),
                quantidadeVendedoresAtivos,
                projecaoIndividual);
        }

        public async Task<IActionResult> Details(long? id)
        {
            if (id == null)
                return NotFound();

            Vendedor? vendedor = await _db.Vendedores.FindAsync(id);
            if (vendedor == null)
                return NotFound();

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

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(long id, bool incluirInativos = false)
        {
            return await AtualizarStatusAsync(id, ativo: false, incluirInativos: incluirInativos);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reactivate(long id, bool incluirInativos = false)
        {
            return await AtualizarStatusAsync(id, ativo: true, incluirInativos: incluirInativos);
        }

        private async Task<IActionResult> AtualizarStatusAsync(
            long id,
            bool ativo,
            bool incluirInativos)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = userId == null ? null : await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            var token = await _jwtTokenService.CreateTokenAsync(user);
            using var client = _httpClientFactory.CreateClient();
            client.BaseAddress = _apiBaseAddress;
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

            var painel = await ObterDadosPainelAsync(incluirInativos);
            var cultura = CultureInfo.GetCultureInfo("pt-BR");
            return Json(new
            {
                totalVendasAtivas = painel.TotalVendasAtivas,
                totalVendasAtivasCurrency = painel.TotalVendasAtivas.ToString("C0", cultura),
                projecao = painel.Projecao,
                quantidadeVendedoresAtivos = painel.QuantidadeVendedoresAtivos,
                projecaoIndividual = painel.ProjecaoIndividual,
                projecaoIndividualCurrency = painel.ProjecaoIndividual.ToString("C", cultura),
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
                    inativo = v.DtExclusao != null
                })
            });
        }
    }

    #endregion SESSÃO DESTINADA AOS MÉTODOS DOS CONTROLADORES
}