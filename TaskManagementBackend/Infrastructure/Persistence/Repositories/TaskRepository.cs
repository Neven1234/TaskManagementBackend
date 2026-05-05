using Microsoft.EntityFrameworkCore;
using TaskManagementBackend.Application.Interfaces.Repositories;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Infrastructure.Persistence.Repositories;

public class TaskRepository : ITaskRepository
{
    private readonly AppDbContext _db;

    public TaskRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.Tasks.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<TaskItem?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken ct = default) =>
        _db.Tasks.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct);

    public Task<List<TaskItem>> GetAllForUserAsync(Guid userId, CancellationToken ct = default) =>
        _db.Tasks
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.Priority)
            .ThenByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

    public Task<bool> ExistsForUserOnDateAsync(Guid userId, string title, DateTime date, CancellationToken ct = default)
    {
        var start = date.Date;
        var end = start.AddDays(1);
        return _db.Tasks.AnyAsync(
            t => t.UserId == userId
              && t.Title == title
              && t.CreatedAt >= start
              && t.CreatedAt < end,
            ct);
    }

    public async Task AddAsync(TaskItem task, CancellationToken ct = default) =>
        await _db.Tasks.AddAsync(task, ct);

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}
