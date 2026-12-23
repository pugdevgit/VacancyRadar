using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Core.Scoring;
using VacancyRadar.Infrastructure.Telegram;

namespace VacancyRadar.Tests.Telegram;

/// <summary>The real registration with a fake Telegram behind the HTTP client.</summary>
public sealed class TelegramSenderTests : IDisposable
{
    private const string Token = "123456:TEST-token_x";

    private readonly FakeTelegram _telegram = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ServiceProvider _services;

    public TelegramSenderTests()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotToken"] = Token,
            ["Telegram:ChatId"] = "-1001234567890",
            ["Telegram:UserEmail"] = "user@example.com",
        }).Build();
        _services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(_logs))
            .AddTelegram(configuration)
            .ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => _telegram))
            .BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task Message_goes_to_the_chat_as_html_without_a_preview()
    {
        Assert.Equal([1, 2], (await SendAsync(count: 2)).SelectMany(ids => ids));

        var (method, address, body) = Assert.Single(_telegram.Requests);
        Assert.Equal(HttpMethod.Post, method);
        Assert.Equal($"https://api.telegram.org/bot{Token}/sendMessage", address);
        Assert.Equal(-1001234567890, body.GetProperty("chat_id").GetInt64());
        Assert.Equal("HTML", body.GetProperty("parse_mode").GetString());
        Assert.StartsWith("<b>2 new vacancies</b>", body.GetProperty("text").GetString());
        Assert.True(body.GetProperty("link_preview_options").GetProperty("is_disabled").GetBoolean());
    }

    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("User@Example.com", true)]
    [InlineData("other@example.com", false)]
    public void Chat_belongs_to_one_user(string email, bool expected) =>
        Assert.Equal(expected, _services.GetRequiredService<INotificationSender>().CanReach(email));

    [Theory]
    [InlineData(400, """{"ok":false,"error_code":400,"description":"Bad Request: chat not found"}""", "status 400, Bad Request: chat not found")]
    [InlineData(429, """{"ok":false,"error_code":429,"description":"Too Many Requests: retry after 5","parameters":{"retry_after":5}}""", "retry after 5")]
    [InlineData(200, """{"ok":false,"description":"Strange"}""", "status 200, Strange")]
    [InlineData(502, "<html>Bad gateway</html>", "status 502, no description")]
    [InlineData(200, "", "status 200, no description")]
    public async Task Refusal_is_an_error_with_the_reason(int status, string answer, string reason)
    {
        _telegram.Answer = _ => Respond(status, answer);

        var error = await Assert.ThrowsAsync<TelegramSendingException>(() => SendAsync(count: 1));

        Assert.Contains(reason, error.Message);
    }

    /// <summary>The vacancies of the first message can be marked before the second one fails.</summary>
    [Fact]
    public async Task Accepted_messages_are_reported_before_a_later_one_fails()
    {
        _telegram.Answer = request => request == 1 ? Respond(200, """{"ok":true}""") : throw new HttpRequestException("down");
        var sent = new List<long>();

        await Assert.ThrowsAsync<TelegramSendingException>(async () =>
        {
            await foreach (var ids in Sender.SendAsync(Vacancies(25), Ct))
            {
                sent.AddRange(ids);
            }
        });

        Assert.Equal(Enumerable.Range(1, 20).Select(i => (long)i), sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Token_is_neither_in_the_logs_nor_in_the_error(bool works)
    {
        if (!works)
        {
            _telegram.Answer = _ => throw new HttpRequestException($"https://api.telegram.org/bot{Token}/sendMessage failed");
        }

        var error = await Record.ExceptionAsync(() => SendAsync(count: 1));

        Assert.Equal(works, error is null);
        Assert.DoesNotContain(Token, error?.ToString() ?? "");
        Assert.DoesNotContain(_logs.Lines, line => line.Contains("TEST-token_x"));
    }

    [Fact]
    public async Task Shutdown_is_not_reported_as_a_failure_of_telegram()
    {
        using var shutdown = new CancellationTokenSource();
        _telegram.Answer = _ =>
        {
            shutdown.Cancel();
            throw new OperationCanceledException(shutdown.Token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SendAsync(count: 1, shutdown.Token));
    }

    private INotificationSender Sender => _services.GetRequiredService<INotificationSender>();

    private async Task<List<IReadOnlyList<long>>> SendAsync(int count, CancellationToken? ct = null) =>
        await Sender.SendAsync(Vacancies(count), ct ?? Ct).ToListAsync(Ct);

    private static UnsentVacancies Vacancies(int count) => new(1, "user@example.com", Enumerable.Range(1, count)
        .Select(i => new SuitableVacancy(
            i, $"Job {i}", null, null, null, new Uri($"https://example.test/{i}"), 10, [new ScoreReason(".NET", 10)], []))
        .ToArray());

    private static HttpResponseMessage Respond(int status, string body) =>
        new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakeTelegram : HttpMessageHandler
    {
        public List<(HttpMethod Method, string? Address, JsonElement Body)> Requests { get; } = [];

        /// <summary>Gets the number of the request, from 1.</summary>
        public Func<int, HttpResponseMessage> Answer { get; set; } = _ => Respond(200, """{"ok":true,"result":{}}""");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement;
            Requests.Add((request.Method, request.RequestUri?.AbsoluteUri, body));
            return Answer(Requests.Count);
        }
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Lines { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Lines.Add(state.ToString() ?? "");
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
