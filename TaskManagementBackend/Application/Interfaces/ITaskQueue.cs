namespace TaskManagementBackend.Application.Interfaces;

public interface ITaskQueue
{
    ValueTask EnqueueAsync(Guid taskId, CancellationToken ct = default);
    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken ct);
}
