using System.Text.RegularExpressions;

namespace VacancyRadar.Core.Scoring;

/// <summary>
/// Finds the English level a vacancy asks for. A level counts only next to the word "English"
/// (also in Ukrainian and Russian): "SAP B1" is a product, not a level.
/// </summary>
public static partial class EnglishLevelDetector
{
    private const int MaxDistance = 40;

    private const RegexOptions Options =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace;

    /// <summary>The level at the first mention of English that names one; the lowest if it names several.</summary>
    public static EnglishLevel? Detect(string text)
    {
        foreach (Match english in English().Matches(text))
        {
            var levels = Level().Matches(PhraseAround(text, english)).Select(ToLevel).ToArray();
            if (levels.Length > 0)
            {
                return levels.Min();
            }
        }

        return null;
    }

    /// <summary>The text around the word, up to the end of the sentence or the line on both sides.</summary>
    private static string PhraseAround(string text, Match word)
    {
        var end = word.Index + word.Length;
        var before = text[Math.Max(0, word.Index - MaxDistance)..word.Index];
        var after = text[end..Math.Min(text.Length, end + MaxDistance)];

        return PhraseEnd().Split(before)[^1] + word.Value + PhraseEnd().Split(after)[0];
    }

    private static EnglishLevel ToLevel(Match match)
    {
        if (match.Groups["code"].Success)
        {
            // Cyrillic letters look the same and are often typed by mistake.
            var code = match.Value.ToUpperInvariant().Replace('А', 'A').Replace('В', 'B').Replace('С', 'C');
            return Enum.Parse<EnglishLevel>(code);
        }

        return match.Groups["a2"].Success ? EnglishLevel.A2
            : match.Groups["b2"].Success ? EnglishLevel.B2
            : match.Groups["c1"].Success ? EnglishLevel.C1
            : EnglishLevel.B1;
    }

    // Lessons and courses are a benefit, not a requirement.
    [GeneratedRegex(
        """
        \benglish\b(?!\s+(academy|class(es)?|clubs?|courses?|lessons?)\b)
        |(?<!\b(курс|урок)\w*\s+)\bангл(ійськ|ийск)\w*
        """,
        Options)]
    private static partial Regex English();

    // "Advanced" describes many things ("advanced SQL"), so it must stand alone or before a word about the language.
    [GeneratedRegex(
        """
        (?<!\bSAP\s+)\b(?<code>[ABCАВС][12])\b
        |\b(?<a2>pre-?\s?intermediate)\b
        |\b(?<b2>upper[-\s]+intermediate|вище\s+середнього|выше\s+среднего)\b
        |\b(?<b1>intermediate)\b
        |\b(?<c1>fluent(ly)?|advanced(?=\s+(level|english|spoken|written|or)\b|\s*([-).,;:+/–—]+(\s|$)|$)))
        """,
        Options)]
    private static partial Regex Level();

    [GeneratedRegex(@"[;\r\n]|[.!?]\s", RegexOptions.CultureInvariant)]
    private static partial Regex PhraseEnd();
}
