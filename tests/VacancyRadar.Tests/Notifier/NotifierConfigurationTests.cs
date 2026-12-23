using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Infrastructure.Email;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Telegram;
using VacancyRadar.Notifier;
using VacancyRadar.Tests.Support;

namespace VacancyRadar.Tests.Notifier;

/// <summary>Checks the notifier registration without starting it and without any server.</summary>
public class NotifierConfigurationTests
{
    [Fact]
    public void Settings_file_waits_30_seconds_and_checks_every_30_minutes()
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Notifier", "Production")
            .GetSection(NotifierOptions.SectionName).Get<NotifierOptions>();

        Assert.Equal(TimeSpan.FromSeconds(30), options!.BatchDelay);
        Assert.Equal(TimeSpan.FromMinutes(30), options.CheckInterval);
    }

    [Theory]
    [InlineData("BatchDelay", "-00:00:01")]
    [InlineData("BatchDelay", "30")] // 30 days, not 30 seconds
    [InlineData("CheckInterval", "00:00:00")]
    [InlineData("CheckInterval", "30")]
    public void Wrong_time_is_rejected(string name, string value)
    {
        using var provider = Build(new() { [$"Notifier:{name}"] = value });

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<NotifierOptions>>().Value);
        Assert.Contains($"Notifier:{name}", error.Message);
    }

    [Theory]
    [InlineData("Smtp:Host", "")]
    [InlineData("Smtp:Port", "0")]
    [InlineData("Smtp:From", "")]
    [InlineData("Smtp:From", "VacancyRadar <a@example.com>")]
    [InlineData("Smtp:UserName", "user")]
    [InlineData("Smtp:Password", "secret")]
    public void Wrong_mail_setting_is_rejected(string key, string value)
    {
        using var provider = Build(new() { [key] = value });

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);
        Assert.Contains(key, error.Message);
        Assert.DoesNotContain("secret", error.Message);
    }

    [Theory]
    [InlineData("None", false)]
    [InlineData("StartTls", true)]
    [InlineData("Tls", true)]
    [InlineData(null, true)] // not set: encrypted by default
    public void Password_is_allowed_only_with_encryption(string? security, bool allowed)
    {
        var settings = new Dictionary<string, string?> { ["Smtp:UserName"] = "user", ["Smtp:Password"] = "secret" };
        if (security is not null)
        {
            settings["Smtp:Security"] = security;
        }

        using var provider = Build(settings);

        var error = Record.Exception(() => provider.GetRequiredService<IOptions<SmtpOptions>>().Value);

        Assert.Equal(allowed, error is null);
    }

    [Fact]
    public void Development_sends_emails_to_mailpit_on_this_computer()
    {
        var options = ServiceConfiguration.Load("VacancyRadar.Notifier", "Development")
            .GetSection(SmtpOptions.SectionName).Get<SmtpOptions>();

        Assert.Equal(("localhost", 1025), (options!.Host, options.Port));
    }

    [Theory]
    [InlineData(null, null, new[] { NotificationChannel.Email })]
    [InlineData("", "", new[] { NotificationChannel.Email })] // Compose passes unset variables as empty ones
    [InlineData("123:abc", "42", new[] { NotificationChannel.Email, NotificationChannel.Telegram })]
    public async Task Telegram_is_off_until_it_is_configured(string? token, string? chatId, NotificationChannel[] expected)
    {
        await using var provider = Build(new() { ["Telegram:BotToken"] = token, ["Telegram:ChatId"] = chatId, ["Telegram:UserEmail"] = "user@example.com" });
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal(expected, scope.ServiceProvider.GetServices<INotificationSender>().Select(s => s.Channel));
    }

    [Theory]
    [InlineData("123:secret", "", "Telegram:ChatId")]
    [InlineData("", "42", "Telegram:BotToken")]
    [InlineData("secret", "42", "Telegram:BotToken")]
    [InlineData("123:secret/x", "42", "Telegram:BotToken")] // would change the address of the request
    [InlineData("123:secret\n", "42", "Telegram:BotToken")]
    [InlineData("123:secret", "@secret", "Telegram:ChatId")]
    [InlineData("123:secret", "42", "Telegram:ApiUrl", "http://example.com")] // the token would travel unencrypted
    [InlineData("123:secret", "42", "Telegram:UserEmail", "https://example.com", "")] // otherwise nobody would get messages
    public async Task Wrong_telegram_setting_is_rejected_without_showing_it(
        string token, string chatId, string key, string apiUrl = "https://example.com", string userEmail = "user@example.com")
    {
        await using var provider = Build(new()
        {
            ["Telegram:BotToken"] = token, ["Telegram:ChatId"] = chatId, ["Telegram:ApiUrl"] = apiUrl,
            ["Telegram:UserEmail"] = userEmail,
        });

        var error = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<TelegramOptions>>().Value);
        Assert.Contains(key, error.Message);
        Assert.DoesNotContain("secret", error.Message);
    }

    [Fact]
    public async Task Worker_and_reader_of_messages_are_registered()
    {
        // Disposed asynchronously, because the RabbitMQ connection supports only that.
        await using var provider = Build([]);
        await using var scope = provider.CreateAsyncScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<VacancyNotifier>());
        Assert.IsType<VacancyMatchedHandler>(scope.ServiceProvider.GetRequiredService<IMessageHandler<VacancyMatched>>());
        var hosted = provider.GetServices<IHostedService>().ToArray();
        Assert.Contains(hosted, s => s is NotifierWorker);
        Assert.Contains(hosted, s => s is RabbitMqConsumer<VacancyMatched>);
    }

    private static ServiceProvider Build(Dictionary<string, string?> changes)
    {
        var settings = new Dictionary<string, string?>
        {
            // Never used to connect: AddDbContext only stores it.
            ["ConnectionStrings:VacancyRadar"] = "Host=localhost;Database=unused",
            ["Smtp:Host"] = "localhost",
            ["Smtp:From"] = "vacancyradar@example.com",
        };
        foreach (var (key, value) in changes)
        {
            settings[key] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection()
            .AddLogging()
            .AddNotifier(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
