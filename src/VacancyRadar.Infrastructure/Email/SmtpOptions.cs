namespace VacancyRadar.Infrastructure.Email;

/// <summary>Mail server settings, section <c>Smtp</c>. The password is a secret: user secrets or an environment variable.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; set; } = "";

    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    /// <summary>Empty when the server needs no login, like Mailpit.</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>The address the emails are sent from.</summary>
    public string From { get; set; } = "";
}

public enum SmtpSecurity
{
    /// <summary>No encryption: only for a server on the same computer.</summary>
    None,

    /// <summary>The connection starts as plain text and must switch to encryption, usually port 587.</summary>
    StartTls,

    /// <summary>The connection is encrypted from the start, usually port 465.</summary>
    Tls,
}
