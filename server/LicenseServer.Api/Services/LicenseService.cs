
using Microsoft.EntityFrameworkCore;
using LicenseServer.Api.Data;

namespace LicenseServer.Api.Services;

public class LicenseService
{
    private readonly AppDbContext _db;

    public LicenseService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<bool> HasActiveLicenseAsync(int userId)
    {
        var license = await _db.Licenses
            .AsNoTracking()
            .SingleOrDefaultAsync(l => l.UserId == userId);

        if (license == null)
        {
            return false;
        }

        if (!license.IsActive)
        {
            return false;
        }

        if (license.ExpiresAt.HasValue &&
            license.ExpiresAt.Value <= DateTime.UtcNow)
        {
            return false;
        }

        return true;
    }
}
