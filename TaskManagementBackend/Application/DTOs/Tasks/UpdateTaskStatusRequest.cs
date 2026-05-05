using System.ComponentModel.DataAnnotations;
using TaskManagementBackend.Domain.Enums;

namespace TaskManagementBackend.Application.DTOs.Tasks;

public class UpdateTaskStatusRequest
{
    [Required]
    public TaskItemStatus Status { get; set; }
}
