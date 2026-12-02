using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WebApi.Contracts;

namespace WebApi.Controllers.v1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth")]
public sealed class AuthController : ControllerBase
{
    private const string WebAppIdentityClient = "WebAppIdentity";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IHttpClientFactory httpClientFactory, ILogger<AuthController> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(ApiTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ApiTokenResponse>> Login(
        [FromBody] ApiLoginRequest request,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClientFactory
                .CreateClient(WebAppIdentityClient)
                .PostAsJsonAsync("api/auth/token", request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Could not reach the WebApp Identity service.");
            return Problem(
                title: "The authentication service is unavailable.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "The WebApp Identity service timed out.");
            return Problem(
                title: "The authentication service timed out.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return Unauthorized();
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                return BadRequest();
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "The WebApp Identity service returned HTTP {StatusCode}.",
                    (int)response.StatusCode);
                return Problem(
                    title: "The authentication service returned an unexpected response.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            ApiTokenResponse? tokenResponse;
            try
            {
                tokenResponse = await response.Content.ReadFromJsonAsync<ApiTokenResponse>(
                    cancellationToken: cancellationToken);
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "The WebApp Identity service returned an invalid token response.");
                return Problem(
                    title: "The authentication service returned an invalid response.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            if (tokenResponse is null
                || string.IsNullOrWhiteSpace(tokenResponse.AccessToken)
                || !string.Equals(tokenResponse.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase)
                || tokenResponse.ExpiresIn <= 0)
            {
                _logger.LogError("The WebApp Identity service returned an incomplete token response.");
                return Problem(
                    title: "The authentication service returned an invalid response.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            return Ok(tokenResponse);
        }
    }
}
