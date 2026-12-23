namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>RabbitMQ settings, section <c>RabbitMq</c>. The defaults fit the server from docker-compose.yml.</summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    /// <summary>More would only wait for each other: every worker needs its own database connection.</summary>
    public const int MostWorkers = 32;

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 5672;

    public string UserName { get; set; } = "guest";

    public string Password { get; set; } = "guest";

    /// <summary>
    /// How long to wait for the server: for all messages of one call, and for any other answer.
    /// A server that is short of memory or disk space accepts nothing and reports no error.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>How many messages of one type the service handles at the same time.</summary>
    public int Workers { get; set; } = 1;
}
