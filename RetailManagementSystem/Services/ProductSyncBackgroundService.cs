namespace RetailManagementSystem.Services;
public sealed class ProductSyncBackgroundService(
    ProductSyncTrigger trigger,
    IServiceScopeFactory scopeFactory,
    ILogger<ProductSyncBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PeriodicCheck = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        trigger.RequestSync();
        return Task.WhenAll(ProcessRequestsAsync(stoppingToken), PeriodicChecksAsync(stoppingToken));
    }

    private async Task ProcessRequestsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var _ in trigger.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await Task.Delay(Debounce, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                while (trigger.TryConsumePending()) { }

                await RunSyncAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task PeriodicChecksAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PeriodicCheck);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                trigger.RequestSync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunSyncAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var sync = scope.ServiceProvider.GetRequiredService<ProductSyncService>();
            var result = await sync.SyncAsync(stoppingToken);

            if (result.Error is not null)
            {
                logger.LogWarning("Automatic StockVision catalog sync could not run: {Error}", result.Error);
                await RetryIfTransientAsync(result.RetryableFailure, stoppingToken);
                return;
            }

            logger.LogInformation(
                "Automatic StockVision sync: {Created} created, {Updated} updated, {Incomplete} incomplete, {Duplicate} duplicate, {Failed} failed.",
                result.Created, result.Updated, result.SkippedIncomplete, result.SkippedDuplicate, result.Failed);
            await RetryIfTransientAsync(result.RetryableFailure, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Automatic StockVision catalog sync failed.");
        }
    }

    private async Task RetryIfTransientAsync(bool retryable, CancellationToken stoppingToken)
    {
        if (!retryable || stoppingToken.IsCancellationRequested) return;
        try
        {
            await Task.Delay(RetryDelay, stoppingToken);
            trigger.RequestSync();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
