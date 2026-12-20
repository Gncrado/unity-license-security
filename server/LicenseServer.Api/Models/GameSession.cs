namespace LicenseServer.Api.Models;

public class GameSession
{
    public Guid Id { get; set; }

    public int UserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? EndedAt { get; set; }

    public string RequestId { get; set; } = string.Empty;

    public string? TokenJti { get; set; }

    public string? IdempotencyKey { get; set; }
}
