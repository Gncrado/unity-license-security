
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using LicenseServer.Api.Data;
using LicenseServer.Api.DTOs;
using LicenseServer.Api.Models;
using LicenseServer.Api.Services;

namespace LicenseServer.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly TokenService _tokenService;

    public AuthController(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        TokenService tokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginRequest request)
    {
        var user = await _db.Users
            .SingleOrDefaultAsync(
                u => u.Username == request.Username);

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Invalid credentials."
            });
        }

        var result = _passwordHasher
            .VerifyHashedPassword(
                user,
                user.PasswordHash,
                request.Password);

        if (result == PasswordVerificationResult.Failed)
        {
            return Unauthorized(new
            {
                message = "Invalid credentials."
            });
        }

        var token = _tokenService.GenerateToken(user);

        return Ok(new
        {
            token,
            tokenType = "Bearer",
            expiresIn = _tokenService.LifetimeSeconds
        });
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            userId = User.FindFirst(
                JwtRegisteredClaimNames.Sub)?.Value,

            username = User.FindFirst(
                JwtRegisteredClaimNames.UniqueName)?.Value
        });
    }
}
