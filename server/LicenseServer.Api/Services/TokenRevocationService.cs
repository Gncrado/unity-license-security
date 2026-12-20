using LicenseServer.Api.Data;
using LicenseServer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LicenseServer.Api.Services;

public class TokenRevocationService
{
    private readonly AppDbContext _db;

    public TokenRevocationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return true;
        }

        return await _db.RevokedTokens
            .AsNoTracking()
            .AnyAsync(t => t.Jti == jti, cancellationToken);
    }

    public async Task RevokeTokenAsync(
        string jti,
        int userId,
        DateTime expiresAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        DateTime now = DateTime.UtcNow;

        bool alreadyRevoked = await _db.RevokedTokens
            .AnyAsync(t => t.Jti == jti, cancellationToken);

        if (!alreadyRevoked)
        {
            _db.RevokedTokens.Add(new RevokedToken
            {
                Jti = jti,
                UserId = userId,
                RevokedAtUtc = now,
                ExpiresAtUtc = expiresAtUtc,
                Reason = reason
            });
        }

        // Prune expired revocation entries opportunistically to keep SQLite compact.
        var expired = await _db.RevokedTokens
            .Where(t => t.ExpiresAtUtc <= now)
            .ToListAsync(cancellationToken);

        if (expired.Count > 0)
        {
            _db.RevokedTokens.RemoveRange(expired);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
