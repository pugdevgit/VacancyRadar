using System.Text.RegularExpressions;

namespace VacancyRadar.Core.Scoring;

/// <summary>
/// Finds the work formats a vacancy offers, in English, Ukrainian and Russian.
/// A wrong format can hide a suitable vacancy, so only clear phrases count:
/// "free lunches at the office" or "hybrid cloud" say nothing about the format.
/// </summary>
public static partial class WorkFormatDetector
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>All formats named in the text, in the order of the enum; empty if none is named.</summary>
    public static IReadOnlyList<WorkFormat> Detect(string text)
    {
        var remote = Remote().IsMatch(text);
        var office = Office().IsMatch(text);

        // "Office with some work at home" is a hybrid format, even if the word itself is missing.
        var hybrid = Hybrid().IsMatch(text) || (remote && office);

        var formats = new List<WorkFormat>();
        if (remote)
        {
            formats.Add(WorkFormat.Remote);
        }

        if (hybrid)
        {
            formats.Add(WorkFormat.Hybrid);
        }

        if (office)
        {
            formats.Add(WorkFormat.Office);
        }

        return formats;
    }

    [GeneratedRegex(
        """
        \bremote(ly)?\b(?!\s+(access|control|debugging|desktop|learning|online|procedure|servers?)\b)
        |\bwork(ing)?\s+(from|at)\s+home\b
        |\bвіддален(?!\w*\s+(доступ|сервер))
        |\bудал[её]нн?(?!\w*\s+(доступ|сервер))
        |\bдистанц(ійн|ионн)
        """,
        Options | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Remote();

    [GeneratedRegex(
        """
        \bhybrid\b(?!\s+(apps?|applications?|clouds?|environments?|infrastructure|mobile|search)\b)
        |\bгібридн(?!\w*\s+(хмар|інфраструктур))
        |\bгибридн(?!\w*\s+(облак|инфраструктур))
        """,
        Options | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Hybrid();

    [GeneratedRegex(
        """
        \boffice[-\s](based|format|work)\b
        |\bon-?site\s+(format|job|position|role|work)\b
        |\bwork(ing)?\s+(in|from|at)\s+(\w+\s+){0,5}office\b
        |\bоф[іи]сн\w+\s+(формат|робот|работ)
        |\b(робот|працю|работ)\w*\s+(в|у|з|из|с)\s+оф[іи]с
        """,
        Options | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Office();
}
