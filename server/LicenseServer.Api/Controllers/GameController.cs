
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using LicenseServer.Api.Data;
using LicenseServer.Api.Models;
using LicenseServer.Api.Services;

namespace LicenseServer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/game")]
public class GameController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly LicenseService _licenseService;
    private readonly ILogger<GameController> _logger;

    public GameController(
        AppDbContext db,
        LicenseService licenseService,
        ILogger<GameController> logger)
    {
        _db = db;
        _licenseService = licenseService;
        _logger = logger;
    }

    [HttpPost("start")]
    public async Task<IActionResult> Start()
    {
        string requestId = HttpContext.TraceIdentifier;

        var userIdClaim = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!int.TryParse(userIdClaim, out int userId)
            || userId <= 0)
        {
            return Unauthorized();
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        bool hasActiveLicense =
            await _licenseService
                .HasActiveLicenseAsync(userId);

        if (!hasActiveLicense)
        {
            _logger.LogWarning(
                "Game access denied. UserId: {UserId}, RequestId: {RequestId}",
                userId,
                requestId);

            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    message = "Active license required.",
                    requestId
                });
        }

        var session = new GameSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            RequestId = requestId
        };

        _db.GameSessions.Add(session);

        await _db.SaveChangesAsync();

        await transaction.CommitAsync();

        _logger.LogInformation(
            "Game session created. UserId: {UserId}, SessionId: {SessionId}, RequestId: {RequestId}",
            userId,
            session.Id,
            requestId);

        return Ok(new
        {
            message = "Game session created.",
            sessionId = session.Id,
            requestId,
            createdAt = session.CreatedAt
        });
    }
}
