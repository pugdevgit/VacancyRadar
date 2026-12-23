using System.Net;
using System.Text;

namespace VacancyRadar.Core.Notifications;

/// <summary>Builds the email with new vacancies (TZ §7).</summary>
public static class VacancyEmail
{
    public static EmailMessage Create(UnsentVacancies unsent)
    {
        var heading = VacancySummary.Heading(unsent.Vacancies.Count);

        var text = new StringBuilder($"{heading}\n");
        var html = new StringBuilder($"<h2>{heading}</h2>\n");
        foreach (var vacancy in unsent.Vacancies)
        {
            var summary = VacancySummary.Of(vacancy);
            AppendText(text, vacancy, summary);
            AppendHtml(html, vacancy, summary);
        }

        return new EmailMessage(unsent.Email, $"VacancyRadar: {heading}", text.ToString(), html.ToString());
    }

    private static void AppendText(StringBuilder text, SuitableVacancy vacancy, VacancySummary summary)
    {
        text.Append($"\n{vacancy.Title}\n");
        foreach (var line in new[] { summary.Facts, summary.Points, summary.Note }.Where(line => line.Length > 0))
        {
            text.Append($"{line}\n");
        }

        text.Append($"{vacancy.Url.AbsoluteUri}\n");
    }

    // Titles and companies come from other sites, so every value is encoded: it must stay text, not become markup.
    private static void AppendHtml(StringBuilder html, SuitableVacancy vacancy, VacancySummary summary)
    {
        html.Append($"<p><a href=\"{Encode(vacancy.Url.AbsoluteUri)}\"><b>{Encode(vacancy.Title)}</b></a>");
        if (summary.Facts.Length > 0)
        {
            html.Append($"<br>{Encode(summary.Facts)}");
        }

        html.Append($"<br>{Encode(summary.Points)}");
        if (summary.Note.Length > 0)
        {
            html.Append($"<br><i>{Encode(summary.Note)}</i>");
        }

        html.Append("</p>\n");
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
