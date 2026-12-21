using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Utils;
using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Infrastructure.Email;

/// <summary>Sends emails via SMTP with a new connection for each one: there are only a few per run.</summary>
public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        var settings = options.Value;
        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };

        var step = "connecting";
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, ToSocketOptions(settings.Security), ct);
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                step = "logging in";
                await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", ct);
            }

            step = "sending";
            // This kind of request throws if the server rejects the recipient.
            await client.SendAsync(new SmtpSendRequest(ToMimeMessage(message, settings.From)), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The text of the original error may quote the address of the user, so it is not passed on.
            var status = ex is SmtpCommandException command ? $", status {(int)command.StatusCode}" : "";
            throw new EmailSendingException($"Email was not sent: {ex.GetType().Name} while {step}{status}.");
        }

        // The email is accepted by now. MailKit ignores a lost connection here, so the email is not sent twice.
        await client.DisconnectAsync(quit: true, ct);
    }

    private static MimeMessage ToMimeMessage(EmailMessage message, string from)
    {
        var sender = new MailboxAddress("VacancyRadar", from);
        return new MimeMessage
        {
            From = { sender },
            To = { MailboxAddress.Parse(message.To) },
            Subject = message.Subject,
            Body = new BodyBuilder { TextBody = message.Text, HtmlBody = message.Html }.ToMessageBody(),
            // By default the id contains the name of the computer.
            MessageId = MimeUtils.GenerateMessageId(sender.Domain),
        };
    }

    private static SecureSocketOptions ToSocketOptions(SmtpSecurity security) => security switch
    {
        SmtpSecurity.None => SecureSocketOptions.None,
        // Unlike StartTlsWhenAvailable, it fails if the server offers no encryption.
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.Tls => SecureSocketOptions.SslOnConnect,
        _ => throw new ArgumentOutOfRangeException(nameof(security), security, message: null),
    };
}
