using Microsoft.IdentityModel.JsonWebTokens;

namespace Shop.Api.Auth;

/// <summary>Назви клеймів у токені. Короткі, як у специфікації JWT: sub, email, role.</summary>
public static class AppClaims
{
    public const string UserId = JwtRegisteredClaimNames.Sub;
    public const string Email = JwtRegisteredClaimNames.Email;
    public const string Role = "role";
}
