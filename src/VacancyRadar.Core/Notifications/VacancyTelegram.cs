using System.Net;
using System.Text;

namespace VacancyRadar.Core.Notifications;

/// <summary>One Telegram message in the HTML subset of the Bot API, with the vacancies it is about.</summary>
public sealed record TelegramMessage(string Html, IReadOnlyList<long> VacancyIds);

/// <summary>Builds Telegram messages with new vacancies (TZ §7): one, or several when the list is too long.</summary>
public static class VacancyTelegram
{
    /// <summary>The limit of the Bot API. It counts what the user sees: without tags and addresses of links.</summary>
    public const int MaxLength = 4096;

    /// <summary>A longer list is hard to read on a phone, and Telegram also limits the number of formatted pieces.</summary>
    public const int MaxVacancies = 20;

    private const int HeadingLength = 100;

    // One vacancy must always fit, or it would fail with every run. Real vacancies are far below these limits.
    private const int MaxLineLength = 900;

    public static IReadOnlyList<TelegramMessage> Create(UnsentVacancies unsent)
    {
        var parts = Split(unsent.Vacancies);
        var heading = VacancySummary.Heading(unsent.Vacancies.Count);
        return parts
            .Select((part, index) => new TelegramMessage(
                $"<b>{heading}{(parts.Count == 1 ? "" : $", part {index + 1} of {parts.Count}")}</b>\n{part.Html}", part.Ids))
            .ToArray();
    }

    private static List<(StringBuilder Html, List<long> Ids)> Split(IReadOnlyList<SuitableVacancy> vacancies)
    {
        var parts = new List<(StringBuilder Html, List<long> Ids)>();
        var length = 0;
        foreach (var vacancy in vacancies)
        {
            var (html, visibleLength) = Format(vacancy);
            if (parts.Count == 0 || length + visibleLength > MaxLength || parts[^1].Ids.Count == MaxVacancies)
            {
                parts.Add((new StringBuilder(), []));
                length = HeadingLength;
            }

            parts[^1].Html.Append(html);
            parts[^1].Ids.Add(vacancy.Id);
            length += visibleLength;
        }

        return parts;
    }

    private static (string Html, int VisibleLength) Format(SuitableVacancy vacancy)
    {
        var summary = VacancySummary.Of(vacancy);
        var title = Shorten(vacancy.Title);
        var html = new StringBuilder($"\n<b><a href=\"{Encode(vacancy.Url.AbsoluteUri)}\">{Encode(title)}</a></b>\n");
        var length = title.Length + 2;

        foreach (var (line, tag) in new[] { (summary.Facts, ""), (summary.Points, ""), (summary.Note, "i") })
        {
            if (line.Length > 0)
            {
                var text = Shorten(line);
                html.Append(tag.Length == 0 ? $"{Encode(text)}\n" : $"<{tag}>{Encode(text)}</{tag}>\n");
                length += text.Length + 1;
            }
        }

        return (html.ToString(), length);
    }

    private static string Shorten(string value)
    {
        if (value.Length <= MaxLineLength)
        {
            return value;
        }

        // An emoji takes two chars and must not be cut in half.
        var end = MaxLineLength - 1;
        return value[..(char.IsHighSurrogate(value[end - 1]) ? end - 1 : end)] + "…";
    }

    // Titles and companies come from other sites, so every value is encoded: it must stay text, not become markup.
    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
