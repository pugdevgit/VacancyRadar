namespace VacancyRadar.Infrastructure.Telegram;

/// <summary>Telegram settings, section <c>Telegram</c>. Without a token and a chat id the channel is off.</summary>
public sealed class TelegramOptions
{
    public const string SectionName = "Telegram";

    /// <summary>A secret: user secrets or an environment variable. Whoever has it controls the bot.</summary>
    public string? BotToken { get; set; }

    /// <summary>The number of the chat with the user. The user has to write to the bot first.</summary>
    public string? ChatId { get; set; }

    /// <summary>Whose chat it is: only the vacancies of this user are sent to it.</summary>
    public string? UserEmail { get; set; }

    /// <summary>Changed only in tests.</summary>
    public Uri ApiUrl { get; set; } = new("https://api.telegram.org");

    public bool IsOff => string.IsNullOrEmpty(BotToken) && string.IsNullOrEmpty(ChatId);
}
