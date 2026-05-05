using System.ComponentModel.DataAnnotations;
using TaskManagementBackend.Domain.Enums;

namespace TaskManagementBackend.Application.DTOs.Users;

public class CreateUserRequest
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6), MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;
}
