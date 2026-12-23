using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Infrastructure.Email;

public static class EmailServiceCollectionExtensions
{
    /// <summary>Registers sending emails via SMTP; wrong settings stop the program at startup.</summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        const string section = SmtpOptions.SectionName;
        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(section))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Host), $"{section}:Host is not configured.")
            .Validate(o => o.Port is > 0 and <= 65535, $"{section}:Port must be from 1 to 65535.")
            .Validate(
                o => MailAddress.TryCreate(o.From, out var address) && address.Address == o.From,
                $"{section}:From must be an email address.")
            .Validate(
                o => string.IsNullOrEmpty(o.UserName) == string.IsNullOrEmpty(o.Password),
                $"{section}:UserName and {section}:Password must be set together.")
            .Validate(
                o => string.IsNullOrEmpty(o.Password) || o.Security != SmtpSecurity.None,
                $"{section}:Security must be StartTls or Tls when a password is used.")
            .ValidateOnStart();

        services.AddTransient<IEmailSender, SmtpEmailSender>();
        services.AddTransient<INotificationSender, EmailNotificationSender>();
        return services;
    }
}
