
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using LicenseServer.Api.Models;

namespace LicenseServer.Api.Services;

public class TokenService
{
    public const string Issuer = "LicenseServer";
    public const string Audience = "UnityGame";

    private readonly SymmetricSecurityKey _signingKey;

    public int LifetimeSeconds { get; }

    public TokenService(
        SymmetricSecurityKey signingKey,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _signingKey = signingKey;

        LifetimeSeconds = environment.IsDevelopment()
            ? configuration.GetValue<int>(
                "Jwt:LifetimeSeconds", 900)
            : 900;

        if (LifetimeSeconds < 1 || LifetimeSeconds > 900)
        {
            throw new InvalidOperationException(
                "Invalid JWT lifetime.");
        }
    }

    public string GenerateToken(User user)
    {
        var claims = new[]
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                user.Id.ToString()),

            new Claim(
                JwtRegisteredClaimNames.UniqueName,
                user.Username),

            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString())
        };

        var credentials = new SigningCredentials(
            _signingKey,
            SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: now,
            expires: now.AddSeconds(LifetimeSeconds),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }
}
