using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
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
