using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EcoKoin.Api.Security;

/// <summary>Issues and validates the signed access tokens (JWT, HS256) the desktop app sends with every request.</summary>
public sealed class TokenService
{
    public const string Issuer = "ecokoin-api";
    public const string Audience = "ecokoin-app";
    public const int MinimumSecretLength = 32;

    private readonly SymmetricSecurityKey _key;
    private readonly TimeSpan _lifetime;
    private readonly Func<DateTime> _utcNow;

    public TokenService(string secret, TimeSpan lifetime, Func<DateTime>? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < MinimumSecretLength)
            throw new InvalidOperationException(
                $"ECOKOIN_JWT_SECRET must be set to a random value of at least {MinimumSecretLength} characters.");

        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        _lifetime = lifetime;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    public (string Token, DateTime ExpiresAtUtc) Create(string userId, string email)
    {
        DateTime now = _utcNow();
        DateTime expires = now.Add(_lifetime);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim(JwtRegisteredClaimNames.Email, email),
            }),
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = _key,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
        LifetimeValidator = (notBefore, expires, _, _) =>
        {
            DateTime now = _utcNow();
            return (notBefore is null || notBefore <= now.AddMinutes(1)) && (expires is null || expires > now.AddMinutes(-1));
        },
    };
}
