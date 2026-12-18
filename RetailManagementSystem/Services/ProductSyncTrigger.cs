using System.Threading.Channels;

namespace RetailManagementSystem.Services;
public sealed class ProductSyncTrigger
{
    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = true,
        SingleWriter = false
    });

    public void RequestSync() => _requests.Writer.TryWrite(true);

    public IAsyncEnumerable<bool> ReadAllAsync(CancellationToken ct) => _requests.Reader.ReadAllAsync(ct);

    public bool TryConsumePending() => _requests.Reader.TryRead(out _);
}
