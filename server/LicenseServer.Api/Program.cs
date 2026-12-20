using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using LicenseServer.Api.Data;
using LicenseServer.Api.Middleware;
using LicenseServer.Api.Models;
using LicenseServer.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var securityOptions = builder.Configuration
    .GetSection(SecurityOptions.SectionName)
    .Get<SecurityOptions>() ?? new SecurityOptions();

builder.Services.Configure<SecurityOptions>(
    builder.Configuration.GetSection(SecurityOptions.SectionName));

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = securityOptions.MaxRequestBodyBytes;
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var key = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("JWT signing key is missing.");

var keyBytes = Convert.FromBase64String(key);

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT signing key must be at least 256 bits.");
}

var signingKey = new SymmetricSecurityKey(keyBytes);

builder.Services.AddSingleton(signingKey);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<LicenseService>();
builder.Services.AddScoped<TokenRevocationService>();
builder.Services.AddSingleton<SecurityAuditService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = TokenService.Issuer,

            ValidateAudience = true,
            ValidAudience = TokenService.Audience,

            ValidateLifetime = true,
            RequireExpirationTime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidAlgorithms = new[]
            {
                SecurityAlgorithms.HmacSha256
            },

            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                string? jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                string? sub = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

                var revocationService = context.HttpContext.RequestServices
                    .GetRequiredService<TokenRevocationService>();

                if (string.IsNullOrWhiteSpace(jti) || await revocationService.IsRevokedAsync(jti))
                {
                    var auditService = context.HttpContext.RequestServices
                        .GetRequiredService<SecurityAuditService>();

                    int? userId = int.TryParse(sub, out int parsedId) ? parsedId : null;
                    await auditService.RecordAsync(
                        "TokenRejectedRevoked",
                        context.HttpContext,
                        userId: userId,
                        details: $"Rejected revoked/missing jti={jti ?? "<none>"}");

                    context.Fail("Token has been revoked.");
                }
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(SecurityOptions.LoginRateLimitPolicy, httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = securityOptions.LoginRateLimitPermitLimit,
            Window = TimeSpan.FromSeconds(securityOptions.LoginRateLimitWindowSeconds),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.AddPolicy(SecurityOptions.GameStartRateLimitPolicy, httpContext =>
    {
        string? sub = httpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        string partitionKey = !string.IsNullOrWhiteSpace(sub)
            ? $"user:{sub}"
            : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = securityOptions.GameStartRateLimitPermitLimit,
            Window = TimeSpan.FromSeconds(securityOptions.GameStartRateLimitWindowSeconds),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });

    options.OnRejected = async (context, cancellationToken) =>
    {
        string requestId = context.HttpContext.TraceIdentifier;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            int seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            context.HttpContext.Response.Headers["Retry-After"] = seconds.ToString();
        }

        var auditService = context.HttpContext.RequestServices
            .GetRequiredService<SecurityAuditService>();

        string? sub = context.HttpContext.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        int? userId = int.TryParse(sub, out int parsedId) ? parsedId : null;

        await auditService.RecordAsync(
            "RateLimitHit",
            context.HttpContext,
            userId: userId,
            details: $"Path={context.HttpContext.Request.Path}",
            cancellationToken: cancellationToken);

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            message = "Too many requests. Please try again later.",
            requestId
        }, cancellationToken);
    };
});

var app = builder.Build();

if (app.Configuration.GetValue<bool>("SeedDemo"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException("Demo seeding is only allowed in Development.");
    }

    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

    await DatabaseSeeder.SeedAsync(db, app.Configuration, passwordHasher);

    return;
}

app.UseMiddleware<RequestTrackingMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        string requestId = context.TraceIdentifier;
        var feature = context.Features.Get<IExceptionHandlerPathFeature>();

        var logger = context.RequestServices
            .GetRequiredService<ILogger<Program>>();
        logger.LogError(
            feature?.Error,
            "Unhandled server error. Path: {Path}, RequestId: {RequestId}",
            feature?.Path,
            requestId);

        var auditService = context.RequestServices
            .GetRequiredService<SecurityAuditService>();
        await auditService.RecordAsync(
            "UnhandledException",
            context,
            details: $"Path={feature?.Path}");

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "An unexpected error occurred.",
            requestId
        });
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.Run();
