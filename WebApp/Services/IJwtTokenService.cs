using WebApp.Models;

namespace WebApp.Services;

public interface IJwtTokenService
{
    Task<IssuedJwtToken> CreateTokenAsync(Users user);
}

public sealed record IssuedJwtToken(string AccessToken, DateTime ExpiresAtUtc);
