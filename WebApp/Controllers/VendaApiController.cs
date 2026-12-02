using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers
{
    [Authorize]
    public class VendaAPIController : Controller
    {
        #region SESSÃO DESTINADA A VARIÁVEIS

        private readonly Data.AppContext _db;
        private readonly UserManager<Users> userManager;
        private readonly IJwtTokenService jwtTokenService;

        public VendaAPIController(
            Data.AppContext db,
            UserManager<Users> userManager,
            IJwtTokenService jwtTokenService)
        {
            _db = db;
            this.userManager = userManager;
            this.jwtTokenService = jwtTokenService;

            string? local = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            Uri = string.Equals(local, "Development", StringComparison.OrdinalIgnoreCase)
                ? new Uri("http://localhost:5152/")
                : new Uri("https://localhost:8081/");
            Jsonserializersettings = new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore,
                MissingMemberHandling = MissingMemberHandling.Ignore
            };
        }

        public Uri Uri { get; }

        public JsonSerializerSettings Jsonserializersettings { get; }

        #endregion VARIÁVEIS - SESSÃO DESTINADA A VARIÁVEIS GLOBAIS

        #region API - SESSÃO DESTINADA AOS MÉTODOS DE ACESSO A APIS

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            try
            {
                IEnumerable<VendaVM>? venda = new List<VendaVM>();
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var user = userId == null ? null : await userManager.FindByIdAsync(userId);
                if (user == null)
                {
                    return Unauthorized();
                }

                var token = await jwtTokenService.CreateTokenAsync(user);
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Bearer", token.AccessToken);
                    client.BaseAddress = Uri;
                    using HttpResponseMessage response = await client.GetAsync("api/v1/venda").ConfigureAwait(true);
                    if (!response.IsSuccessStatusCode)
                    {
                        return View(
                            "ErroAPI",
                            new ErroAPIViewModel
                            {
                                Erro = true,
                                Mensagem = "A API retornou um erro ao carregar as vendas.",
                                StatusCode = (int)response.StatusCode,
                                Url = Uri.ToString() + "api/v1/venda",
                                Site = "API Web"
                            });
                    }

                    var result = await response.Content.ReadAsStringAsync();
                    venda = JsonConvert.DeserializeObject<IEnumerable<VendaVM>>(result, Jsonserializersettings)
                        ?? throw new InvalidDataException("A API retornou uma resposta vazia ou inválida.");
                }

                var listavenda = venda?.Select(
                    v =>
                    {
                        v.ValorCurrency = string.Format(new CultureInfo("pt-BR", false), "{0:c0}", v.Valor);
                        v.DtInclusaoStr = v.DtInclusao.ToString("dd/MM/yyyy");
                        return v;
                    })
                    .OrderByDescending(o => o.Valor)
                    .ThenBy(o => o.VendedorNome);

                return View(listavenda);
            }
            catch (Exception ex)
            {
                return View(
                    "ErroAPI",
                    new ErroAPIViewModel
                    {
                        Erro = true,
                        Mensagem = ex.Message,
                        StatusCode = (int)HttpStatusCode.InternalServerError,
                        Url = Uri.ToString(),
                        Site = "API Web"
                    });
            }
        }

        #endregion API - SESSÃO DESTINADA AOS MÉTODOS DE ACESSO A APIS
    }
}