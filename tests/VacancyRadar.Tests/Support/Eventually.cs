namespace VacancyRadar.Tests.Support;

internal static class Eventually
{
    /// <summary>Waits for something that a service does in the background; fails after 20 seconds.</summary>
    public static async Task UntilAsync(Func<Task<bool>> condition, int pauseMs = 100)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        while (!await condition())
        {
            await Task.Delay(pauseMs, timeout.Token);
        }
    }
}
