namespace VacancyRadar.Core.Notifications;

/// <summary>A way to reach the user. What was sent is remembered for each channel separately.</summary>
public enum NotificationChannel
{
    Email,
    Telegram,
}

/// <summary>A port for one channel. Implementations live in Infrastructure; a channel that is off has none.</summary>
public interface INotificationSender
{
    NotificationChannel Channel { get; }

    /// <summary>
    /// Sends the vacancies in one or more messages. After each accepted message returns the ids of its vacancies,
    /// so the caller can mark them before the next message is sent and a failure in the middle repeats nothing.
    /// </summary>
    IAsyncEnumerable<IReadOnlyList<long>> SendAsync(UnsentVacancies unsent, CancellationToken ct);
}
