using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Notifier;

/// <summary>Tells <see cref="NotifierWorker"/> that there may be something to send.</summary>
public sealed class NotificationSignal : IDisposable
{
    private readonly SemaphoreSlim _signals = new(0);

    public void Set() => _signals.Release();

    /// <summary>Returns false when no signal came within the time.</summary>
    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _signals.WaitAsync(timeout, ct);

    /// <summary>Forgets all signals so far.</summary>
    public void Reset()
    {
        while (_signals.Wait(0))
        {
        }
    }

    public void Dispose() => _signals.Dispose();
}

/// <summary>
/// Only wakes the worker up: what to send is read from the database. So a repeated message sends nothing twice,
/// and the message may leave the queue before the email is sent, because the vacancy stays unsent in the database.
/// </summary>
public sealed class VacancyMatchedHandler(NotificationSignal signal) : IMessageHandler<VacancyMatched>
{
    public Task HandleAsync(VacancyMatched message, CancellationToken ct)
    {
        signal.Set();
        return Task.CompletedTask;
    }
}
