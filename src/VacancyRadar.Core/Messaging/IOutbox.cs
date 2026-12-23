namespace VacancyRadar.Core.Messaging;

/// <summary>
/// A port for messages that were saved together with the data they are about and still have to be sent.
/// Implementations live in Infrastructure.
/// </summary>
public interface IOutbox
{
    /// <summary>
    /// Sends the saved messages of one type and deletes those that the queue has confirmed. After an exception
    /// they stay and are sent by the next call, so a message may be sent twice but is not lost.
    /// </summary>
    /// <returns>The number of messages sent.</returns>
    Task<int> SendAsync<T>(CancellationToken ct) where T : notnull;
}
