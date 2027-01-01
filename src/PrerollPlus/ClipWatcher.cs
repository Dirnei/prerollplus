using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PrerollPlus;

/// <summary>Keeps up with the clips folder and the library. File system events would not arrive from network shares.</summary>
public sealed class ClipWatcher(ClipLibrary clips, TitleLibrary titles, ILogger<ClipWatcher> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await clips.SyncAsync(stoppingToken).ConfigureAwait(false);
                titles.Prepare();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Cannot read the clips folder or the library");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
