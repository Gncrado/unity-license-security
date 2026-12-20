using System.IdentityModel.Tokens.Jwt;
using LicenseServer.Api.Data;
using LicenseServer.Api.Models;
using LicenseServer.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LicenseServer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/game")]
public class GameController : ControllerBase
{
    private const int MaxIdempotencyKeyLength = 128;

    private readonly AppDbContext _db;
    private readonly LicenseService _licenseService;
    private readonly SecurityAuditService _auditService;
    private readonly SecurityOptions _securityOptions;
    private readonly ILogger<GameController> _logger;

    public GameController(
        AppDbContext db,
        LicenseService licenseService,
        SecurityAuditService auditService,
        IOptions<SecurityOptions> securityOptions,
        ILogger<GameController> logger)
    {
        _db = db;
        _licenseService = licenseService;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
        _logger = logger;
    }

    [EnableRateLimiting(SecurityOptions.GameStartRateLimitPolicy)]
    [HttpPost("start")]
    public async Task<IActionResult> Start()
    {
        string requestId = HttpContext.TraceIdentifier;

        string? userIdClaim = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        string? tokenJti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

        if (!int.TryParse(userIdClaim, out int userId) || userId <= 0)
        {
            return Unauthorized();
        }

        string? idempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault()?.Trim();
        if (!string.IsNullOrEmpty(idempotencyKey) && idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            return BadRequest(new
            {
                message = "Idempotency-Key header exceeds maximum allowed length.",
                requestId
            });
        }

        if (string.IsNullOrEmpty(idempotencyKey))
        {
            idempotencyKey = null;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        if (idempotencyKey != null)
        {
            var existing = await _db.GameSessions
                .AsNoTracking()
                .SingleOrDefaultAsync(s => s.UserId == userId && s.IdempotencyKey == idempotencyKey);

            if (existing != null)
            {
                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Game session already created.",
                    sessionId = existing.Id,
                    requestId = existing.RequestId,
                    createdAt = existing.CreatedAt,
                    expiresAt = existing.ExpiresAt,
                    idempotentReplay = true
                });
            }
        }

        bool hasActiveLicense = await _licenseService.HasActiveLicenseAsync(userId);

        if (!hasActiveLicense)
        {
            _logger.LogWarning(
                "Game access denied. UserId: {UserId}, RequestId: {RequestId}",
                userId,
                requestId);

            await _auditService.RecordAsync(
                "LicenseDenied",
                HttpContext,
                userId: userId,
                details: "Active license required");

            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    message = "Active license required.",
                    requestId
                });
        }

        DateTime now = DateTime.UtcNow;
        int supersededCount = 0;

        if (_securityOptions.EnforceSingleActiveSession)
        {
            var previousActive = await _db.GameSessions
                .Where(s => s.UserId == userId && s.IsActive)
                .ToListAsync();

            foreach (var prev in previousActive)
            {
                prev.IsActive = false;
                prev.EndedAt = now;
            }

            supersededCount = previousActive.Count;
        }

        var session = new GameSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_securityOptions.SessionLifetimeMinutes),
            IsActive = true,
            RequestId = requestId,
            TokenJti = tokenJti,
            IdempotencyKey = idempotencyKey
        };

        _db.GameSessions.Add(session);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation(
            "Game session created. UserId: {UserId}, SessionId: {SessionId}, Superseded: {Superseded}, RequestId: {RequestId}",
            userId,
            session.Id,
            supersededCount,
            requestId);

        await _auditService.RecordAsync(
            "SessionStarted",
            HttpContext,
            userId: userId,
            details: $"sessionId={session.Id}; superseded={supersededCount}");

        return Ok(new
        {
            message = "Game session created.",
            sessionId = session.Id,
            requestId,
            createdAt = session.CreatedAt,
            expiresAt = session.ExpiresAt
        });
    }

    [HttpPost("end")]
    public async Task<IActionResult> End()
    {
        string requestId = HttpContext.TraceIdentifier;
        string? userIdClaim = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        if (!int.TryParse(userIdClaim, out int userId) || userId <= 0)
        {
            return Unauthorized();
        }

        DateTime now = DateTime.UtcNow;
        var activeSessions = await _db.GameSessions
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync();

        foreach (var session in activeSessions)
        {
            session.IsActive = false;
            session.EndedAt = now;
        }

        if (activeSessions.Count > 0)
        {
            await _db.SaveChangesAsync();
        }

        await _auditService.RecordAsync(
            "SessionEnded",
            HttpContext,
            userId: userId,
            details: $"closedCount={activeSessions.Count}");

        return Ok(new
        {
            message = "Active game sessions ended.",
            closedCount = activeSessions.Count,
            requestId
        });
    }
}
