using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace VacancyRadar.Tests.Services;

/// <summary>A local web server in place of the Bot API, so nothing leaves the computer.</summary>
internal sealed class FakeTelegramServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeTelegramServer(WebApplication app) => _app = app;

    public ConcurrentQueue<string> Messages { get; } = new();

    public Dictionary<string, string?> Settings => new()
    {
        ["Telegram:ApiUrl"] = _app.Urls.Single(),
        ["Telegram:BotToken"] = "123456:TEST-token",
        ["Telegram:ChatId"] = "1",
        ["Telegram:UserEmail"] = "user@example.com",
    };

    public static async Task<FakeTelegramServer> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        var server = new FakeTelegramServer(builder.Build());
        server._app.Urls.Add("http://127.0.0.1:0");
        server._app.MapPost("/bot{token}/sendMessage", (JsonElement message) =>
        {
            server.Messages.Enqueue(message.GetProperty("text").GetString()!);
            return Results.Json(new { ok = true });
        });
        await server._app.StartAsync(TestContext.Current.CancellationToken);
        return server;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
