using TaskManagementBackend.Domain.Enums;

namespace TaskManagementBackend.Application.Interfaces;

public interface ICurrentUser
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
}
