namespace LicenseServer.Api.Models;

public class User
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutUntilUtc { get; set; }
}
