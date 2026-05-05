using TaskManagementBackend.Application.Common.Exceptions;
using TaskManagementBackend.Application.DTOs.Tasks;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Application.Interfaces.Repositories;
using TaskManagementBackend.Domain.Entities;

namespace TaskManagementBackend.Application.Services;

public class TaskService
{
    private const string TaskCachePrefix = "task:";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

    private readonly ITaskRepository _tasks;
    private readonly IUserRepository _users;
    private readonly ICacheService _cache;
    private readonly ITaskQueue _queue;

    public TaskService(ITaskRepository tasks, IUserRepository users, ICacheService cache, ITaskQueue queue)
    {
        _tasks = tasks;
        _users = users;
        _cache = cache;
        _queue = queue;
    }

    public async Task<TaskResponse> CreateAsync(CreateTaskRequest request, CancellationToken ct)
    {
        var assigneeId = request.UserId;
        if (await _users.GetByIdAsync(assigneeId, ct) is null)
            throw new NotFoundException("Assignee user not found.");

        var title = request.Title.Trim();
        var today = DateTime.UtcNow.Date;

        if (await _tasks.ExistsForUserOnDateAsync(assigneeId, title, today, ct))
            throw new ConflictException("A task with this title was already created today for this user.");

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = title,
            Description = request.Description?.Trim() ?? string.Empty,
            Priority = request.Priority,
            Status = Domain.Enums.TaskItemStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UserId = assigneeId
        };

        await _tasks.AddAsync(task, ct);
        await _tasks.SaveChangesAsync(ct);

        await _queue.EnqueueAsync(task.Id, ct);

        return Map(task);
    }

    public async Task<TaskResponse> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken ct)
    {
        try
        {
            var key = TaskCachePrefix + id;
            var cached = await _cache.GetAsync<TaskResponse>(key, ct);
            if (cached is not null)
            {
                // Enforce ownership at the application layer even when serving from cache.
                if (cached.UserId != userId) throw new ForbiddenException("You do not own this task.");
                return cached;
            }

            var task = await _tasks.GetByIdAsync(id, ct)
                ?? throw new NotFoundException("Task not found.");

            if (task.UserId != userId)
                throw new ForbiddenException("You do not own this task.");

            var dto = Map(task);
            await _cache.SetAsync(key, dto, CacheTtl, ct);
            return dto;
        }
        catch(Exception ex)
        {
            throw new Exception("");
        }
    }

    public async Task<List<TaskResponse>> GetAllForUserAsync(Guid userId, CancellationToken ct)
    {
        var tasks = await _tasks.GetAllForUserAsync(userId, ct);
        return tasks
            .OrderByDescending(t => t.Priority)
            .ThenByDescending(t => t.CreatedAt)
            .Select(Map)
            .ToList();
    }

    public async Task<TaskResponse> UpdateStatusAsync(Guid id, Guid userId, UpdateTaskStatusRequest request, CancellationToken ct)
    {
        try
        {
            var task = await _tasks.GetByIdForUserAsync(id, userId, ct)
                ?? throw new NotFoundException("Task not found.");

            task.Status = request.Status;
            await _tasks.SaveChangesAsync(ct);

            await _cache.RemoveAsync(TaskCachePrefix + id, CancellationToken.None);

            return Map(task);
        }
        catch(Exception ex)
        {
            throw new NotFoundException("Task not found.");
        }
    }

    private static TaskResponse Map(TaskItem t) => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        Status = t.Status,
        Priority = t.Priority,
        CreatedAt = t.CreatedAt,
        ProcessedAt = t.ProcessedAt,
        UserId = t.UserId
    };
}
