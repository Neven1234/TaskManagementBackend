using System.ComponentModel.DataAnnotations;
using TaskManagementBackend.Domain.Enums;

namespace TaskManagementBackend.Application.DTOs.Tasks;

public class CreateTaskRequest
{
    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    [Required]
    public Guid UserId { get; set; }
}
