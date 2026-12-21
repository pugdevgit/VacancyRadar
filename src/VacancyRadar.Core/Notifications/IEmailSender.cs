namespace VacancyRadar.Core.Notifications;

/// <summary>A port for sending emails. Implementations live in Infrastructure.</summary>
public interface IEmailSender
{
    /// <summary>Returns when the mail server has accepted the email.</summary>
    /// <exception cref="EmailSendingException">The email was not accepted.</exception>
    Task SendAsync(EmailMessage message, CancellationToken ct);
}

/// <summary>An email with the same content as plain text and as HTML; the mail program shows one of them.</summary>
public sealed record EmailMessage(string To, string Subject, string Text, string Html);

/// <summary>
/// The email was not sent. The message goes to the logs, so it must not contain email addresses (TZ §9);
/// the original exception is left out for the same reason.
/// </summary>
public sealed class EmailSendingException(string message) : Exception(message);
