using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Notifications;
using VacancyRadar.Infrastructure.Http;

namespace VacancyRadar.Infrastructure.Telegram;

public static partial class TelegramServiceCollectionExtensions
{
    /// <summary>
    /// Registers sending to Telegram if it is configured; wrong settings stop the program at startup.
    /// The error messages never quote the values, because one of them is the token.
    /// </summary>
    public static IServiceCollection AddTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        const string name = TelegramOptions.SectionName;
        var section = configuration.GetSection(name);
        if (section.Get<TelegramOptions>()?.IsOff ?? true)
        {
            return services;
        }

        services.AddOptions<TelegramOptions>()
            .Bind(section)
            .Validate(
                o => !string.IsNullOrEmpty(o.BotToken) && !string.IsNullOrEmpty(o.ChatId),
                $"{name}:BotToken and {name}:ChatId must be set together.")
            .Validate(
                o => string.IsNullOrEmpty(o.BotToken) || TokenFormat().IsMatch(o.BotToken),
                $"{name}:BotToken must look like 123456:ABC-def, as @BotFather shows it.")
            .Validate(
                o => string.IsNullOrEmpty(o.ChatId)
                    || long.TryParse(o.ChatId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _),
                $"{name}:ChatId must be a number.")
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.UserEmail),
                $"{name}:UserEmail must be set: the email of the user the chat belongs to.")
            .Validate(
                o => o.ApiUrl.IsAbsoluteUri && (o.ApiUrl.Scheme == Uri.UriSchemeHttps || o.ApiUrl.IsLoopback),
                $"{name}:ApiUrl must be an https address.")
            .ValidateOnStart();

        services.AddHttpClient<TelegramSender>(client => client.Timeout = HttpDefaults.Timeout)
            // By default every request is logged with its address, and the token is part of it.
            .RemoveAllLoggers();
        services.AddTransient<INotificationSender>(sp => sp.GetRequiredService<TelegramSender>());
        return services;
    }

    [GeneratedRegex(@"\A[0-9]+:[A-Za-z0-9_-]+\z")]
    private static partial Regex TokenFormat();
}
