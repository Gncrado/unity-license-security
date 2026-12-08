
namespace LicenseServer.Api.Models;

public class GameSession
{
    public Guid Id { get; set; }

    public int UserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public string RequestId { get; set; } = string.Empty;
}
