namespace VacancyRadar.Core.Messaging;

/// <summary>A port for sending messages to other services. Implementations live in Infrastructure.</summary>
public interface IMessagePublisher
{
    /// <summary>
    /// Returns when the queue has stored all messages. After an exception some of them may have been stored,
    /// so sending them again may repeat a message.
    /// </summary>
    Task PublishAsync<T>(IReadOnlyCollection<T> messages, CancellationToken ct) where T : notnull;
}
