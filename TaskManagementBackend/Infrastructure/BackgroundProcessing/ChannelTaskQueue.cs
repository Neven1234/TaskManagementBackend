using System.Threading.Channels;
using TaskManagementBackend.Application.Interfaces;

namespace TaskManagementBackend.Infrastructure.BackgroundProcessing;

public class ChannelTaskQueue : ITaskQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

    public ValueTask EnqueueAsync(Guid taskId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(taskId, ct);

    public IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
