
namespace LicenseServer.Api.Models;

public class License
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public bool IsActive { get; set; }

    public DateTime? ExpiresAt { get; set; }
}
