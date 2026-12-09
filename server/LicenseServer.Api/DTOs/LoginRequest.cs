
using System.ComponentModel.DataAnnotations;

namespace LicenseServer.Api.DTOs;

public class LoginRequest
{
    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(256)]
    public string Password { get; set; } = string.Empty;
}
