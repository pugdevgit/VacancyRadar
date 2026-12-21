using System.Globalization;
using System.Text.RegularExpressions;

namespace VacancyRadar.Core.Scoring;

/// <summary>
/// Finds how many years of experience a vacancy asks for, in English, Ukrainian and Russian.
/// A number of years alone is not enough: "for over 20 years" is about the company.
/// </summary>
public static partial class ExperienceDetector
{
    // Nobody asks for more; "20 years of experience" is about the company.
    private const int MaxYears = 15;

    private const RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace;

    /// <summary>
    /// The largest of the named requirements: in "5+ years, including 2 years as a lead" the total is 5.
    /// From a range the lower number is taken. Null if no requirement is named.
    /// </summary>
    public static int? Detect(string text) =>
        YearsBeforeExperience().Matches(text)
            .Concat(ExperienceBeforeYears().Matches(text))
            .Select(match => int.Parse(match.Groups["years"].ValueSpan, CultureInfo.InvariantCulture))
            .Where(years => years <= MaxYears)
            .Select(years => (int?)years)
            .Max();

    // "5+ years of...", "7 to 10 years of...", "від 3 років комерційного досвіду" ("from 3 years of commercial experience").
    [GeneratedRegex(
        """
        \b(?<years>\d{1,2})\s*\+?\s*((-|–|—|to)\s*\d{1,2}\s*\+?\s*)?
        (
            (years?|yrs)\b['’]?\s+(of\s+(?!age\b|growth\b|history\b|success\b)|as\b|([\w-]+\s+){0,3}experience\b)
            |(-?(х|ти)\s+)?(рік|рок(и|ів|у)|лет|года?)\s+([\w-]+\s+){0,3}(досвід|розробк|опыт|разработк)
        )
        """,
        Options)]
    private static partial Regex YearsBeforeExperience();

    // "Experience with .NET: 3+ years", "Досвід роботи від 1 року" ("experience from 1 year"), within one sentence.
    [GeneratedRegex(
        """
        \b(experience|досвід|опыт)\b([^.;\r\n\d]|\.(?=\w)){0,40}
        \b(?<years>\d{1,2})\s*\+?\s*((-|–|—|to)\s*\d{1,2}\s*\+?\s*)?(-?(х|ти)\s+)?
        (years?|yrs|рік|рок(и|ів|у)|лет|года?)\b
        """,
        Options)]
    private static partial Regex ExperienceBeforeYears();
}
