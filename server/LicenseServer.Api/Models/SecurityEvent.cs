namespace LicenseServer.Api.Models;

public class SecurityEvent
{
    public int Id { get; set; }

    public DateTime TimestampUtc { get; set; }

    public string EventType { get; set; } = string.Empty;

    public int? UserId { get; set; }

    public string? Username { get; set; }

    public string? IpAddress { get; set; }

    public string RequestId { get; set; } = string.Empty;

    public string? Details { get; set; }
}
