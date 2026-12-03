using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using System.Security.Claims;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class ApiTokenController : ControllerBase
{
    private readonly SignInManager<Users> _signInManager;
    private readonly UserManager<Users> _userManager;
    private readonly IJwtTokenService _jwtTokenService;

    public ApiTokenController(
        SignInManager<Users> signInManager,
        UserManager<Users> userManager,
        IJwtTokenService jwtTokenService)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
    }

    [AllowAnonymous]
    [HttpPost("token")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateToken([FromBody] ApiTokenRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null)
        {
            return Unauthorized();
        }
        if (!user.EmailConfirmed)
        {
            return Unauthorized();
        }

        var signInResult = await _signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);
        if (!signInResult.Succeeded)
        {
            return Unauthorized();
        }

        var token = await _jwtTokenService.CreateTokenAsync(user);
        return Ok(new
        {
            access_token = token.AccessToken,
            token_type = "Bearer",
            expires_in = (int)JwtTokenService.TokenLifetime.TotalSeconds
        });
    }

    [AllowAnonymous]
    [HttpPost("autorizar-administrador")]
    public async Task<IActionResult> AutorizarAdministrador()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(authorization.Parameter))
            return Unauthorized();

        var principal = _jwtTokenService.ValidateToken(authorization.Parameter);
        var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = userId == null ? null : await _userManager.FindByIdAsync(userId);
        if (user == null || !user.EmailConfirmed)
            return Unauthorized();

        return await _userManager.IsInRoleAsync(user, PerfisAcesso.Administrador)
            ? NoContent()
            : StatusCode(StatusCodes.Status403Forbidden);
    }
}
