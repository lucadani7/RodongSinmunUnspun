namespace RodongSinmunUnspun.Services;

public sealed class DraftSyncBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DraftSyncBackgroundWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = int.TryParse(
            Environment.GetEnvironmentVariable("UNSPIN_SYNC_INTERVAL_MINUTES"),
            out var parsedInterval)
            ? parsedInterval
            : 15;

        if (intervalMinutes <= 0)
        {
            logger.LogInformation("DraftSyncBackgroundWorker is disabled (UNSPIN_SYNC_INTERVAL_MINUTES <= 0).");
            return;
        }

        var batchLimit = int.TryParse(
            Environment.GetEnvironmentVariable("UNSPIN_SYNC_BATCH_LIMIT"),
            out var parsedLimit)
            ? Math.Clamp(parsedLimit, 1, 50)
            : 25;

        logger.LogInformation(
            "DraftSyncBackgroundWorker started (interval: {IntervalMinutes} min, batch limit: {BatchLimit}).",
            intervalMinutes,
            batchLimit);

        // Give Kestrel and PostgreSQL a brief window to finish startup
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        await RunSyncCycleAsync(batchLimit, stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunSyncCycleAsync(batchLimit, stoppingToken);
        }
    }

    private async Task RunSyncCycleAsync(int batchLimit, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var syncService = scope.ServiceProvider.GetRequiredService<EditorialDraftSyncService>();

            var summary = await syncService.SyncPendingPostsAsync(
                limit: batchLimit,
                specificPostId: null,
                overwriteExisting: false,
                ct: ct);

            if (summary.ProcessedCount > 0)
            {
                logger.LogInformation(
                    "Background draft sync finished: {Updated}/{Processed} posts updated.",
                    summary.UpdatedCount,
                    summary.ProcessedCount);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred during scheduled draft sync cycle.");
        }
    }
}
