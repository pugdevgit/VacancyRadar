namespace VacancyRadar.Core.Messaging;

/// <summary>
/// Handles one message. An exception means "try again later". The same message may come more than once,
/// so handling it again must change nothing.
/// </summary>
public interface IMessageHandler<in T> where T : notnull
{
    Task HandleAsync(T message, CancellationToken ct);
}
