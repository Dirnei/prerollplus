namespace PrerollPlus.Tests.Jellyfin;

public static class Eventually
{
    /// <summary>Waits up to a minute until the condition holds.</summary>
    public static async Task TrueAsync(Func<Task<bool>> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        while (!await condition())
        {
            await Task.Delay(250, timeout.Token);
        }
    }
}
