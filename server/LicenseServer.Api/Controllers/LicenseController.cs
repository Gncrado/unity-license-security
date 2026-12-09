
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using LicenseServer.Api.Services;

namespace LicenseServer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/license")]
public class LicenseController : ControllerBase
{
    private readonly LicenseService _licenseService;

    public LicenseController(LicenseService licenseService)
    {
        _licenseService = licenseService;
    }

    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var userIdClaim = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!int.TryParse(userIdClaim, out int userId)
            || userId <= 0)
        {
            return Unauthorized();
        }

        bool hasActiveLicense =
            await _licenseService.HasActiveLicenseAsync(userId);

        return Ok(new
        {
            hasActiveLicense
        });
    }
}
