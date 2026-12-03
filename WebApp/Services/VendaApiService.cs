using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Newtonsoft.Json;
using WebApp.Models;
using WebApp.ViewModels;
using WebApp.Model;

namespace WebApp.Services;

public sealed class VendaApiService : IVendaApiService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly UserManager<Users> _userManager;
    private readonly ClaimsPrincipal _user;
    private readonly JsonSerializerSettings _serializerSettings;

    public VendaApiService(
        IHttpClientFactory httpClientFactory,
        IJwtTokenService jwtTokenService,
        UserManager<Users> userManager,
        IHttpContextAccessor httpContextAccessor)
    {
        _httpClientFactory = httpClientFactory;
        _jwtTokenService = jwtTokenService;
        _userManager = userManager;
        _user = httpContextAccessor.HttpContext?.User
            ?? throw new InvalidOperationException("The HTTP context is not available.");
        _serializerSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };
    }

    public async Task<IReadOnlyList<VendaVM>> ObterVendasAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = _user.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId == null
            ? null
            : await _userManager.FindByIdAsync(userId);

        if (user == null)
        {
            throw new UnauthorizedAccessException("The authenticated user was not found.");
        }

        var token = await _jwtTokenService.CreateTokenAsync(user);
        using var client = _httpClientFactory.CreateClient(WebApiClientSettings.ClientName);
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token.AccessToken);

        using var response = await client.GetAsync("api/v1/venda", cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new UnauthorizedAccessException("The API rejected the access token.");
        }
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"The API returned HTTP {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        var result = await response.Content.ReadAsStringAsync(cancellationToken);
        var vendas = JsonConvert.DeserializeObject<List<VendaVM>>(
            result,
            _serializerSettings);

        if (vendas == null)
        {
            throw new InvalidDataException("The API returned an empty or invalid response.");
        }

        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        foreach (var venda in vendas)
        {
            venda.ValorCurrency = venda.Valor.ToString("C0", cultura);
            venda.DtInclusao = HoraBrasil.Converter(venda.DtInclusao);
            venda.DtInclusaoStr = venda.DtInclusao.ToString("dd/MM/yyyy", cultura);
        }

        return vendas
            .OrderByDescending(venda => venda.Valor)
            .ThenBy(venda => venda.VendedorNome)
            .ToList();
    }

    public async Task<IReadOnlyList<VendedorVendaOptionVM>> ObterVendedoresAtivosAsync(
        CancellationToken cancellationToken = default)
    {
        var client = await CreateAuthenticatedClientAsync(cancellationToken);
        using (client)
        {
            using var response = await client.GetAsync("api/v1/vendedor", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"The API returned HTTP {(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            var result = await response.Content.ReadAsStringAsync(cancellationToken);
            var vendedores = JsonConvert.DeserializeObject<List<VendedorVendaOptionVM>>(
                result,
                _serializerSettings);

            return vendedores?
                .Where(vendedor => vendedor.Id.HasValue)
                .OrderBy(vendedor => vendedor.NomeCompleto)
                .ToList()
                ?? [];
        }
    }

    public async Task CriarVendaAsync(
        Venda venda,
        CancellationToken cancellationToken = default)
    {
        var client = await CreateAuthenticatedClientAsync(cancellationToken);
        using (client)
        using (var response = await client.PostAsJsonAsync("api/v1/venda", venda, cancellationToken))
        {
            await EnsureMutationSuccessAsync(response, "criar", cancellationToken);
        }
    }

    public async Task AtualizarVendaAsync(
        Venda venda,
        CancellationToken cancellationToken = default)
    {
        var client = await CreateAuthenticatedClientAsync(cancellationToken);
        using (client)
        using (var response = await client.PutAsJsonAsync("api/v1/venda", venda, cancellationToken))
        {
            await EnsureMutationSuccessAsync(response, "atualizar", cancellationToken);
        }
    }

    public async Task ExcluirVendaAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        var client = await CreateAuthenticatedClientAsync(cancellationToken);
        using (client)
        using (var response = await client.DeleteAsync($"api/v1/venda/{id}", cancellationToken))
        {
            await EnsureMutationSuccessAsync(response, "excluir", cancellationToken);
        }
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(
        CancellationToken cancellationToken)
    {
        var userId = _user.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId == null
            ? null
            : await _userManager.FindByIdAsync(userId);

        if (user == null)
        {
            throw new UnauthorizedAccessException("The authenticated user was not found.");
        }

        var token = await _jwtTokenService.CreateTokenAsync(user);
        var client = _httpClientFactory.CreateClient(WebApiClientSettings.ClientName);
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    private static async Task EnsureMutationSuccessAsync(
        HttpResponseMessage response,
        string action,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(
            string.IsNullOrWhiteSpace(detail)
                ? $"Não foi possível {action} a venda."
                : detail,
            null,
            response.StatusCode);
    }
}
