using System.Net;
using System.Text.RegularExpressions;

namespace VacancyRadar.Infrastructure.Sources.Dou;

/// <summary>
/// A DOU title split into fields. DOU puts everything in one line (TZ §5):
/// <c>Position в Company, salary, cities, віддалено</c>, where "в" means "at" and "віддалено" means "remote".
/// </summary>
internal sealed partial record DouTitle(string Position, string? Company, string? Location, string? Salary)
{
    private const string At = " в ";

    public static DouTitle Parse(string title)
    {
        // The title is HTML inside XML, so entities like &nbsp; are still there after the XML is read.
        var text = Spaces().Replace(WebUtility.HtmlDecode(title), " ").Trim();

        // The last one: a position may contain "в" too ("Розробник в команду в Contoso").
        var at = text.LastIndexOf(At, StringComparison.Ordinal);
        if (at < 0)
        {
            return new DouTitle(text, Company: null, Location: null, Salary: null);
        }

        var parts = text[(at + At.Length)..].Split(", ");
        var details = parts.Skip(1).ToLookup(part => part.Contains('$'));
        return new DouTitle(text[..at], parts[0], Location: Join(details[false]), Salary: Join(details[true]));
    }

    private static string? Join(IEnumerable<string> parts)
    {
        var text = string.Join(", ", parts);
        return text.Length > 0 ? text : null;
    }

    // \s includes the non-breaking space.
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
