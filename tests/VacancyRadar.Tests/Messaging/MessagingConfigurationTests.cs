using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Messaging;

public sealed class MessagingConfigurationTests
{
    [Fact]
    public void Defaults_fit_the_server_from_docker_compose()
    {
        var options = Read([]);

        Assert.Equal(("localhost", 5672), (options.Host, options.Port));
        Assert.Equal(("guest", "guest"), (options.UserName, options.Password));
    }

    [Theory]
    [InlineData("Host", " ")]
    [InlineData("Port", "0")]
    [InlineData("Port", "65536")]
    [InlineData("Timeout", "00:00:00")]
    [InlineData("Workers", "0")]
    [InlineData("Workers", "33")]
    public void Wrong_setting_is_named_in_the_error(string name, string value)
    {
        var error = Assert.Throws<OptionsValidationException>(
            () => Read(new() { [$"{RabbitMqOptions.SectionName}:{name}"] = value }));

        Assert.StartsWith($"{RabbitMqOptions.SectionName}:{name}", error.Message);
    }

    [Theory]
    [InlineData("VacancyRadar.Matcher", 4)]
    [InlineData("VacancyRadar.Notifier", 1)]
    public void Every_service_has_its_number_of_workers(string service, int expected)
    {
        var options = ServiceConfiguration.Load(service, "Production")
            .GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>() ?? new RabbitMqOptions();

        Assert.Equal(expected, options.Workers);
    }

    [Fact]
    public async Task Registered_handler_gets_a_consumer()
    {
        await using var services = Register([])
            .AddMessageHandler<VacancyMatched, NoHandler>()
            .BuildServiceProvider(validateScopes: true);

        Assert.Contains(services.GetServices<IHostedService>(), s => s is RabbitMqConsumer<VacancyMatched>);
        await using var scope = services.CreateAsyncScope();
        Assert.IsType<NoHandler>(scope.ServiceProvider.GetRequiredService<IMessageHandler<VacancyMatched>>());
        Assert.IsType<RabbitMqPublisher>(services.GetRequiredService<IMessagePublisher>());
    }

    private static RabbitMqOptions Read(Dictionary<string, string?> settings)
    {
        using var services = Register(settings).BuildServiceProvider();
        return services.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
    }

    private static IServiceCollection Register(Dictionary<string, string?> settings) =>
        new ServiceCollection()
            .AddLogging()
            .AddMessaging(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

    private sealed class NoHandler : IMessageHandler<VacancyMatched>
    {
        public Task HandleAsync(VacancyMatched message, CancellationToken ct) => Task.CompletedTask;
    }
}
