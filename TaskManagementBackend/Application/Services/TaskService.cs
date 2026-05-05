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
    private readonly ITaskQueue _queue;

    public TaskService(ITaskRepository tasks, IUserRepository users, ICacheService cache, ITaskQueue queue)
    {
        _tasks = tasks;
        _users = users;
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
        var key = TaskCachePrefix + id;
       

        var task = await _tasks.GetByIdAsync(id, ct)
            ?? throw new NotFoundException("Task not found.");

        if (task.UserId != userId)
            throw new ForbiddenException("You do not own this task.");

        var dto = Map(task);
        return dto;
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
        
            var task = await _tasks.GetByIdForUserAsync(id, userId, ct)
                ?? throw new NotFoundException("Task not found.");

            task.Status = request.Status;
            await _tasks.SaveChangesAsync(ct);

           

            return Map(task);
        
       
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
