using LicenseServer.Api.Data;
using LicenseServer.Api.Models;

namespace LicenseServer.Api.Services;

public class SecurityAuditService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SecurityAuditService> _logger;

    public SecurityAuditService(
        IServiceScopeFactory scopeFactory,
        ILogger<SecurityAuditService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task RecordAsync(
        string eventType,
        HttpContext? httpContext,
        int? userId = null,
        string? username = null,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        string requestId = httpContext?.TraceIdentifier ?? string.Empty;
        string? ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            db.SecurityEvents.Add(new SecurityEvent
            {
                TimestampUtc = DateTime.UtcNow,
                EventType = eventType,
                UserId = userId,
                Username = username,
                IpAddress = ipAddress,
                RequestId = requestId,
                Details = details
            });

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to persist security audit event. EventType: {EventType}, RequestId: {RequestId}",
                eventType,
                requestId);
        }
    }
}
