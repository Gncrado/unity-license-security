using System.IdentityModel.Tokens.Jwt;
using LicenseServer.Api.Data;
using LicenseServer.Api.DTOs;
using LicenseServer.Api.Models;
using LicenseServer.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LicenseServer.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private static readonly User DummyUser = new() { Username = "__timing_guard__" };
    private static readonly string DummyPasswordHash =
        new PasswordHasher<User>().HashPassword(DummyUser, "Dummy!Timing#Guard@2026");

    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly TokenService _tokenService;
    private readonly TokenRevocationService _revocationService;
    private readonly SecurityAuditService _auditService;
    private readonly SecurityOptions _securityOptions;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        TokenService tokenService,
        TokenRevocationService revocationService,
        SecurityAuditService auditService,
        IOptions<SecurityOptions> securityOptions,
        ILogger<AuthController> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _revocationService = revocationService;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
        _logger = logger;
    }

    [AllowAnonymous]
    [EnableRateLimiting(SecurityOptions.LoginRateLimitPolicy)]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        string requestId = HttpContext.TraceIdentifier;
        DateTime now = DateTime.UtcNow;

        var user = await _db.Users
            .SingleOrDefaultAsync(u => u.Username == request.Username);

        if (user == null)
        {
            // Run PBKDF2 verification against a dummy hash to prevent timing-based username enumeration.
            _passwordHasher.VerifyHashedPassword(
                DummyUser,
                DummyPasswordHash,
                request.Password);

            await _auditService.RecordAsync(
                "LoginFailed",
                HttpContext,
                username: request.Username,
                details: "Unknown username");

            return Unauthorized(new
            {
                message = "Invalid credentials.",
                requestId
            });
        }

        if (user.LockoutUntilUtc.HasValue && user.LockoutUntilUtc.Value > now)
        {
            int retryAfterSeconds = Math.Max(
                1,
                (int)Math.Ceiling((user.LockoutUntilUtc.Value - now).TotalSeconds));

            Response.Headers["Retry-After"] = retryAfterSeconds.ToString();

            _logger.LogWarning(
                "Locked account login attempt blocked. UserId: {UserId}, RequestId: {RequestId}",
                user.Id,
                requestId);

            await _auditService.RecordAsync(
                "AccountLocked",
                HttpContext,
                userId: user.Id,
                username: user.Username,
                details: $"Locked until {user.LockoutUntilUtc.Value:O}");

            return StatusCode(
                StatusCodes.Status423Locked,
                new
                {
                    message = "Account is temporarily locked due to too many failed login attempts.",
                    lockoutUntilUtc = user.LockoutUntilUtc.Value,
                    requestId
                });
        }

        var result = _passwordHasher.VerifyHashedPassword(
            user,
            user.PasswordHash,
            request.Password);

        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            bool triggeredLockout = false;

            if (user.FailedLoginCount >= _securityOptions.MaxFailedLoginAttempts)
            {
                user.LockoutUntilUtc = now.AddMinutes(_securityOptions.LockoutMinutes);
                user.FailedLoginCount = 0;
                triggeredLockout = true;
            }

            await _db.SaveChangesAsync();

            if (triggeredLockout)
            {
                _logger.LogWarning(
                    "Account locked after repeated failed logins. UserId: {UserId}, Until: {LockoutUntilUtc}, RequestId: {RequestId}",
                    user.Id,
                    user.LockoutUntilUtc,
                    requestId);

                await _auditService.RecordAsync(
                    "AccountLocked",
                    HttpContext,
                    userId: user.Id,
                    username: user.Username,
                    details: $"Threshold ({_securityOptions.MaxFailedLoginAttempts}) reached; locked until {user.LockoutUntilUtc:O}");
            }
            else
            {
                await _auditService.RecordAsync(
                    "LoginFailed",
                    HttpContext,
                    userId: user.Id,
                    username: user.Username,
                    details: $"Failed attempt {user.FailedLoginCount}/{_securityOptions.MaxFailedLoginAttempts}");
            }

            return Unauthorized(new
            {
                message = "Invalid credentials.",
                requestId
            });
        }

        if (user.FailedLoginCount != 0 || user.LockoutUntilUtc.HasValue)
        {
            user.FailedLoginCount = 0;
            user.LockoutUntilUtc = null;
            await _db.SaveChangesAsync();
        }

        var token = _tokenService.GenerateToken(user);

        await _auditService.RecordAsync(
            "LoginSuccess",
            HttpContext,
            userId: user.Id,
            username: user.Username);

        return Ok(new
        {
            token,
            tokenType = "Bearer",
            expiresIn = _tokenService.LifetimeSeconds
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        string requestId = HttpContext.TraceIdentifier;
        string? sub = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        string? jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        string? expClaim = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;

        if (!int.TryParse(sub, out int userId) || userId <= 0 || string.IsNullOrWhiteSpace(jti))
        {
            return Unauthorized();
        }

        DateTime expiresAtUtc = long.TryParse(expClaim, out long expUnix)
            ? DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime
            : DateTime.UtcNow.AddSeconds(_tokenService.LifetimeSeconds);

        await _revocationService.RevokeTokenAsync(
            jti,
            userId,
            expiresAtUtc,
            "logout");

        DateTime now = DateTime.UtcNow;
        var activeSessions = await _db.GameSessions
            .Where(s => s.UserId == userId && s.IsActive && s.TokenJti == jti)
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

        _logger.LogInformation(
            "Token revoked via logout. UserId: {UserId}, Jti: {Jti}, ClosedSessions: {ClosedSessions}, RequestId: {RequestId}",
            userId,
            jti,
            activeSessions.Count,
            requestId);

        await _auditService.RecordAsync(
            "TokenRevoked",
            HttpContext,
            userId: userId,
            details: $"Logout revoked jti={jti}; closedSessions={activeSessions.Count}");

        return Ok(new
        {
            message = "Logged out. Token revoked.",
            closedSessions = activeSessions.Count,
            requestId
        });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value,
            username = User.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value
        });
    }
}
