namespace LicenseServer.Api.Services;

public class SecurityOptions
{
    public const string SectionName = "Security";
    public const string LoginRateLimitPolicy = "login";
    public const string GameStartRateLimitPolicy = "game-start";

    public int LoginRateLimitPermitLimit { get; set; } = 5;
    public int LoginRateLimitWindowSeconds { get; set; } = 60;

    public int GameStartRateLimitPermitLimit { get; set; } = 10;
    public int GameStartRateLimitWindowSeconds { get; set; } = 60;

    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 5;

    public int SessionLifetimeMinutes { get; set; } = 30;
    public bool EnforceSingleActiveSession { get; set; } = true;

    public long MaxRequestBodyBytes { get; set; } = 16 * 1024;
}
