using Microsoft.EntityFrameworkCore;
using TaskManagementBackend.Application.Interfaces;
using TaskManagementBackend.Domain.Enums;
using TaskManagementBackend.Infrastructure.Persistence;

namespace TaskManagementBackend.Infrastructure.BackgroundProcessing;

public class TaskProcessingService : BackgroundService
{
    private readonly ITaskQueue _queue;
    private readonly IServiceProvider _services;
    private readonly ILogger<TaskProcessingService> _logger;

    public TaskProcessingService(
        ITaskQueue queue,
        IServiceProvider services,
        ILogger<TaskProcessingService> logger)
    {
        _queue = queue;
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Task processor started.");

        await foreach (var taskId in _queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                await ProcessOneAsync(taskId, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process task {TaskId}", taskId);
            }
        }
    }

    private async Task ProcessOneAsync(Guid taskId, CancellationToken ct)
    {
        // Simulate work
        await Task.Delay(TimeSpan.FromSeconds(2), ct);

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();

        var task = await db.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);
        if (task is null)
        {
            _logger.LogWarning("Task {TaskId} not found during processing.", taskId);
            return;
        }

        // Move new tasks from Pending to InProgress and stamp the processed time.
        if (task.Status == TaskItemStatus.Pending)
            task.Status = TaskItemStatus.InProgress;

        task.ProcessedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync($"task:{taskId}", ct);

        _logger.LogInformation("Processed task {TaskId}", taskId);
    }
}
