using System.Globalization;

namespace VacancyRadar.Infrastructure.Rss;

/// <summary>
/// Parses RSS dates in the RFC 822 format, for example <c>Fri, 18 Dec 2026 16:10:26 +0200</c>.
/// Parsing uses fixed formats and the invariant culture, so it does not depend on the OS language.
/// </summary>
public static class Rfc822Date
{
    // "zzz" accepts both +02:00 and +0200, so numeric offsets need no extra handling.
    private static readonly string[] Formats =
    [
        "ddd, d MMM yyyy HH:mm:ss zzz",
        "d MMM yyyy HH:mm:ss zzz",
        "ddd, d MMM yyyy HH:mm zzz",
        "d MMM yyyy HH:mm zzz",
    ];

    // RFC 822 also allows zone names, which .NET does not parse. Checked in this order, so that "UTC" is not taken for "UT".
    private static readonly string[] UtcZoneNames = ["GMT", "UTC", "UT", "Z"];

    public static bool TryParse(string? value, out DateTimeOffset result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = ReplaceUtcZoneName(value.Trim());
        return DateTimeOffset.TryParseExact(
            normalized, Formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out result);
    }

    private static string ReplaceUtcZoneName(string value)
    {
        foreach (var zone in UtcZoneNames)
        {
            if (value.EndsWith(" " + zone, StringComparison.OrdinalIgnoreCase))
            {
                return value[..^zone.Length] + "+00:00";
            }
        }

        return value;
    }
}
