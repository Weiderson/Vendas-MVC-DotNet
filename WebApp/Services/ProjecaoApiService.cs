using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using WebApp.Models;

namespace WebApp.Services;

public sealed class ProjecaoApiService(
    IHttpClientFactory httpClientFactory,
    IJwtTokenService jwtTokenService,
    UserManager<Users> userManager,
    IHttpContextAccessor httpContextAccessor)
{
    public async Task<IReadOnlyList<MetaApiItem>> ListarAsync(CancellationToken cancellationToken)
    {
        using var client = await CreateClientAsync();
        using var response = await client.GetAsync("api/v1/projecao", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            var message = response.Content.Headers.ContentType?.MediaType == "application/json"
                ? await response.Content.ReadFromJsonAsync<string>(cancellationToken: cancellationToken)
                : await response.Content.ReadAsStringAsync(cancellationToken);
            if (message?.Trim() == "Lista de projeções vazia.")
                return [];
        }

        EnsureSuccess(response);
        var projecoes = await response.Content.ReadFromJsonAsync<List<ProjecaoResponse?>>(cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("A API retornou uma lista de projeções inválida.");
        var metas = new List<MetaApiItem>();
        foreach (var projecao in projecoes)
        {
            if (projecao == null)
                throw new InvalidDataException("A API retornou uma projeção inválida.");
            if (projecao.DtExclusao != null)
                continue;
            if (projecao.Id is not long id || id <= 0 ||
                !int.TryParse(projecao.Ano, NumberStyles.None, CultureInfo.InvariantCulture, out var ano) ||
                ano is < 1 or > 9998 || projecao.Valor is not long valor || valor is < int.MinValue or > int.MaxValue)
                throw new InvalidDataException("A API retornou uma projeção inválida.");
            metas.Add(new MetaApiItem(ano, valor));
        }
        return metas.OrderByDescending(meta => meta.Ano).ToList();
    }

    public async Task CriarMetaAsync(int ano, long valor, CancellationToken cancellationToken)
    {
        using var client = await CreateClientAsync();
        using var response = await client.PostAsJsonAsync(
            "api/v1/projecao", new { ano = ano.ToString(CultureInfo.InvariantCulture), valor }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            throw new HttpRequestException("Já existe uma projeção para este ano ou os dados são inválidos.", null, response.StatusCode);
        EnsureSuccess(response);
    }

    public async Task SalvarMetaAsync(int ano, long valor, CancellationToken cancellationToken)
    {
        using var client = await CreateClientAsync();
        using var response = await client.PutAsJsonAsync(YearPath(ano), new { valor }, cancellationToken);
        EnsureSuccess(response);
    }

    private async Task<HttpClient> CreateClientAsync()
    {
        var userId = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId == null ? null : await userManager.FindByIdAsync(userId);
        if (user == null)
            throw new UnauthorizedAccessException("A conta autenticada não foi encontrada.");

        var token = await jwtTokenService.CreateTokenAsync(user);
        var client = httpClientFactory.CreateClient(WebApiClientSettings.ClientName);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    private static string YearPath(int ano) =>
        $"api/v1/projecao/ano/{ano.ToString(CultureInfo.InvariantCulture)}";

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException("A API de projeções não conseguiu concluir a operação.", null, response.StatusCode);
    }

    private sealed class ProjecaoResponse
    {
        public long? Id { get; set; }
        public string? Ano { get; set; }
        public long? Valor { get; set; }
        public DateTime? DtExclusao { get; set; }
    }
}

public sealed record MetaApiItem(int Ano, long Valor);
