using System.ComponentModel.DataAnnotations;

namespace TaskManagementBackend.Application.DTOs.Auth;

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}
