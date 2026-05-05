using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Application.Interfaces.Repositories;

public interface ITaskRepository
{
    Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<TaskItem?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<List<TaskItem>> GetAllForUserAsync(Guid userId, CancellationToken ct = default);
    Task<bool> ExistsForUserOnDateAsync(Guid userId, string title, DateTime date, CancellationToken ct = default);
    Task AddAsync(TaskItem task, CancellationToken ct = default);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
