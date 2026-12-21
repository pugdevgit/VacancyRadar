using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Infrastructure.Email;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Email;

/// <summary>Mailpit from docker-compose.yml: a real SMTP server that shows what it received through its HTTP API.</summary>
public sealed class MailpitFixture : IAsyncLifetime
{
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;

    private readonly IContainer _container = new ContainerBuilder(ComposeImages.Mailpit)
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(HttpPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(HttpPort).ForPath("/readyz")))
        .Build();

    public SmtpOptions Settings => new()
    {
        Host = _container.Hostname,
        Port = _container.GetMappedPublicPort(SmtpPort),
        Security = SmtpSecurity.None,
        From = "vacancyradar@example.com",
    };

    public HttpClient CreateApiClient() =>
        new() { BaseAddress = new Uri($"http://{_container.Hostname}:{_container.GetMappedPublicPort(HttpPort)}/api/v1/") };

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

public sealed class SmtpEmailSenderTests(MailpitFixture mailpit) : IClassFixture<MailpitFixture>
{
    private static readonly EmailMessage Message = new(
        "user@example.com", "Тема: 2 new vacancies", "Текст\nSecond line\n", "<p>Текст</p>");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Email_arrives_as_it_was_written()
    {
        using var api = mailpit.CreateApiClient();
        await api.DeleteAsync("messages", Ct);

        await SendAsync(mailpit.Settings);

        var list = await api.GetFromJsonAsync<JsonElement>("messages", Ct);
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var email = await api.GetFromJsonAsync<JsonElement>("message/latest", Ct);
        Assert.Equal("vacancyradar@example.com", email.GetProperty("From").GetProperty("Address").GetString());
        Assert.Equal("VacancyRadar", email.GetProperty("From").GetProperty("Name").GetString());
        var recipient = Assert.Single(email.GetProperty("To").EnumerateArray());
        Assert.Equal(Message.To, recipient.GetProperty("Address").GetString());
        Assert.Equal(Message.Subject, email.GetProperty("Subject").GetString());
        Assert.Equal(Message.Text, email.GetProperty("Text").GetString()!.ReplaceLineEndings("\n"));
        Assert.Equal(Message.Html, email.GetProperty("HTML").GetString()!.Trim());
        // The default id contains the name of the computer.
        Assert.EndsWith("@example.com", email.GetProperty("MessageID").GetString());
    }

    [Fact]
    public async Task Server_without_encryption_is_refused_when_encryption_is_required()
    {
        var settings = mailpit.Settings;
        settings.Security = SmtpSecurity.StartTls;

        var error = await Assert.ThrowsAsync<EmailSendingException>(() => SendAsync(settings));

        Assert.Contains("while connecting", error.Message);
    }

    [Fact]
    public async Task Unreachable_server_is_reported()
    {
        var settings = mailpit.Settings;
        (settings.Host, settings.Port) = ("127.0.0.1", 1);

        var error = await Assert.ThrowsAsync<EmailSendingException>(() => SendAsync(settings));

        Assert.Contains("while connecting", error.Message);
    }

    /// <summary>Mail servers like to repeat the address in the error, and errors go to the logs.</summary>
    [Fact]
    public async Task Rejected_recipient_is_reported_without_the_address()
    {
        using var server = new ScriptedSmtpServer(
            recipientReply: $"550 5.1.1 <{Message.To}> unknown user");

        var error = await Assert.ThrowsAsync<EmailSendingException>(() => SendAsync(server.Settings));

        Assert.Contains("while sending, status 550", error.Message);
        Assert.DoesNotContain(Message.To, error.ToString());
    }

    /// <summary>An error here would send the same email again on the next run.</summary>
    [Fact]
    public async Task Connection_lost_after_the_email_was_accepted_is_not_an_error()
    {
        using var server = new ScriptedSmtpServer(recipientReply: "250 OK", dropAfterData: true);

        await SendAsync(server.Settings);

        Assert.True(server.EmailAccepted);
    }

    private static Task SendAsync(SmtpOptions settings) =>
        new SmtpEmailSender(Options.Create(settings)).SendAsync(Message, Ct);

    /// <summary>Answers one client with fixed replies: Mailpit never rejects and never drops a connection.</summary>
    private sealed class ScriptedSmtpServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public ScriptedSmtpServer(string recipientReply, bool dropAfterData = false)
        {
            _listener.Start();
            _ = ServeAsync(recipientReply, dropAfterData);
        }

        public bool EmailAccepted { get; private set; }

        public SmtpOptions Settings => new()
        {
            Host = "127.0.0.1",
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port,
            Security = SmtpSecurity.None,
            From = "vacancyradar@example.com",
        };

        public void Dispose() => _listener.Dispose();

        private async Task ServeAsync(string recipientReply, bool dropAfterData)
        {
            using var client = await _listener.AcceptTcpClientAsync(Ct);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };

            await writer.WriteLineAsync("220 test");
            while (await reader.ReadLineAsync(Ct) is { } line)
            {
                if (line == "DATA")
                {
                    await writer.WriteLineAsync("354 go on");
                    while (await reader.ReadLineAsync(Ct) != ".")
                    {
                    }

                    EmailAccepted = true;
                    await writer.WriteLineAsync("250 OK");
                    if (dropAfterData)
                    {
                        return;
                    }
                }
                else
                {
                    await writer.WriteLineAsync(line.StartsWith("RCPT", StringComparison.Ordinal) ? recipientReply : "250 OK");
                }
            }
        }
    }
}
