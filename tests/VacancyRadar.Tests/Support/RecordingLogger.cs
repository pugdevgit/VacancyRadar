using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace VacancyRadar.Tests.Support;

/// <summary>Keeps the log entries, for tests where the log is what a person acts on.</summary>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    public ConcurrentQueue<(LogLevel Level, string Text)> Entries { get; } = new();

    /// <summary>Gets the text of each entry; may throw like a broken log.</summary>
    public Action<string>? OnEntry { get; set; }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var text = formatter(state, exception);
        Entries.Enqueue((logLevel, text));
        OnEntry?.Invoke(text);
    }
}
