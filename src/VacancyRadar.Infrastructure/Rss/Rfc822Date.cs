using System.Globalization;
using System.Text.RegularExpressions;

namespace VacancyRadar.Infrastructure.Rss;

/// <summary>
/// Parses RSS dates in the RFC 822 format, for example <c>Fri, 18 Dec 2026 16:10:26 +0200</c>.
/// Parsing uses fixed formats and the invariant culture, so it does not depend on the OS language.
/// </summary>
public static partial class Rfc822Date
{
    private static readonly string[] Formats =
    [
        "ddd, d MMM yyyy HH:mm:ss zzz",
        "d MMM yyyy HH:mm:ss zzz",
        "ddd, d MMM yyyy HH:mm zzz",
        "d MMM yyyy HH:mm zzz",
    ];

    // Checked in this order, so that "UTC" is not taken for "UT".
    private static readonly string[] UtcZoneNames = ["GMT", "UTC", "UT", "Z"];

    public static bool TryParse(string? value, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = NormalizeZone(value.Trim());
        return DateTimeOffset.TryParseExact(
            normalized, Formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out result);
    }

    /// <summary>.NET expects <c>+02:00</c>; RFC 822 uses <c>+0200</c> or a zone name such as <c>GMT</c>.</summary>
    private static string NormalizeZone(string value)
    {
        var match = NumericZone().Match(value);
        if (match.Success)
        {
            return $"{value[..match.Index]}{match.Groups["sign"].Value}{match.Groups["hh"].Value}:{match.Groups["mm"].Value}";
        }

        foreach (var zone in UtcZoneNames)
        {
            if (value.EndsWith(" " + zone, StringComparison.OrdinalIgnoreCase))
            {
                return value[..^zone.Length] + "+00:00";
            }
        }

        return value;
    }

    [GeneratedRegex(@"(?<sign>[+-])(?<hh>\d{2})(?<mm>\d{2})$")]
    private static partial Regex NumericZone();
}
