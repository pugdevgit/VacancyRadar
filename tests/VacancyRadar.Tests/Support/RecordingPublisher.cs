using VacancyRadar.Core.Messaging;

namespace VacancyRadar.Tests.Support;

/// <summary>Keeps the messages instead of sending them.</summary>
internal sealed class RecordingPublisher : IMessagePublisher
{
    public List<object> Sent { get; } = [];

    /// <summary>Behaves like RabbitMQ that is switched off.</summary>
    public bool IsDown { get; set; }

    public Task PublishAsync<T>(IReadOnlyCollection<T> messages, CancellationToken ct) where T : notnull
    {
        if (IsDown)
        {
            return Task.FromException(new TimeoutException("RabbitMQ is down."));
        }

        Sent.AddRange(messages.Cast<object>());
        return Task.CompletedTask;
    }
}
