using System.Net;
using System.Text;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Core.Notifications;

/// <summary>Builds the email with new vacancies (TZ §7).</summary>
public static class VacancyEmail
{
    public static EmailMessage Create(UnsentVacancies unsent)
    {
        var count = unsent.Vacancies.Count;
        var heading = count == 1 ? "1 new vacancy" : $"{count} new vacancies";

        var text = new StringBuilder($"{heading}\n");
        var html = new StringBuilder($"<h2>{heading}</h2>\n");
        foreach (var vacancy in unsent.Vacancies)
        {
            var facts = string.Join(" · ", new[] { vacancy.Company, vacancy.Location, vacancy.Salary }
                .Where(fact => !string.IsNullOrWhiteSpace(fact)));
            var points = $"{vacancy.Points} points: {string.Join(", ", vacancy.Reasons.Select(Describe))}";
            var flags = string.Join("; ", vacancy.Requirements.Select(Describe).OfType<string>());

            AppendText(text, vacancy, facts, points, flags);
            AppendHtml(html, vacancy, facts, points, flags);
        }

        return new EmailMessage(unsent.Email, $"VacancyRadar: {heading}", text.ToString(), html.ToString());
    }

    private static void AppendText(StringBuilder text, SuitableVacancy vacancy, string facts, string points, string flags)
    {
        text.Append($"\n{vacancy.Title}\n");
        if (facts.Length > 0)
        {
            text.Append($"{facts}\n");
        }

        text.Append($"{points}\n");
        if (flags.Length > 0)
        {
            text.Append($"Note: {flags}\n");
        }

        text.Append($"{vacancy.Url.AbsoluteUri}\n");
    }

    // Titles and companies come from other sites, so every value is encoded: it must stay text, not become markup.
    private static void AppendHtml(StringBuilder html, SuitableVacancy vacancy, string facts, string points, string flags)
    {
        html.Append($"<p><a href=\"{Encode(vacancy.Url.AbsoluteUri)}\"><b>{Encode(vacancy.Title)}</b></a>");
        if (facts.Length > 0)
        {
            html.Append($"<br>{Encode(facts)}");
        }

        html.Append($"<br>{Encode(points)}");
        if (flags.Length > 0)
        {
            html.Append($"<br><i>Note: {Encode(flags)}</i>");
        }

        html.Append("</p>\n");
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string Describe(ScoreReason reason) =>
        reason.Points > 0 ? $"{reason.Word} +{reason.Points}" : $"{reason.Word} {reason.Points}";

    /// <summary>Only what the user should check before applying; null when there is nothing to check.</summary>
    private static string? Describe(RequirementCheck check) => (check.Requirement, check.Result) switch
    {
        (Requirement.English, RequirementResult.AsksForMore) => $"asks for English {check.Found}",
        (Requirement.Experience, RequirementResult.AsksForMore) => $"asks for {check.Found}+ years of experience",
        (Requirement.WorkFormat, RequirementResult.Unknown) => "work format is not stated",
        (Requirement.City, RequirementResult.Unknown) => "city is not stated",
        (Requirement.English, RequirementResult.Unknown) => "English level is not stated",
        (Requirement.Experience, RequirementResult.Unknown) => "experience is not stated",
        _ => null,
    };
}
