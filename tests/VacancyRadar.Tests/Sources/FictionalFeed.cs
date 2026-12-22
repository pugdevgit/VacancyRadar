using System.Text;
using System.Xml.Linq;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Tests.Sources;

/// <summary>Test feeds: a fictional feed file for each source and small feeds built in code.</summary>
internal static class FictionalFeed
{
    /// <param name="source">Source name, one of <see cref="VacancySources"/>.</param>
    public static Stream Open(string source)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Sources", char.ToUpperInvariant(source[0]) + source[1..], "Feeds");
        return File.OpenRead(Path.Combine(folder, $"{source}-fictional.xml"));
    }

    /// <summary>Builds an RSS 2.0 document with the given items.</summary>
    public static Stream With(params XElement[] items)
    {
        var document = new XDocument(
            new XElement("rss",
                new XAttribute("version", "2.0"),
                new XElement("channel", new XElement("title", "Fictional"), items)));
        return FromText(document.ToString());
    }

    /// <summary>Builds one item; pass null to leave an element out.</summary>
    public static XElement Item(
        string? link = "https://djinni.co/jobs/123456-net-developer/",
        string? title = "Net Developer at Contoso",
        string? pubDate = "Fri, 18 Dec 2026 16:10:26 +0200",
        string? description = "<p>Text</p>")
    {
        var item = new XElement("item");
        AddIfNotNull(item, "title", title);
        AddIfNotNull(item, "link", link);
        AddIfNotNull(item, "description", description);
        AddIfNotNull(item, "pubDate", pubDate);
        return item;
    }

    public static Stream FromText(string xml) => new MemoryStream(Encoding.UTF8.GetBytes(xml));

    private static void AddIfNotNull(XElement item, string name, string? value)
    {
        if (value is not null)
        {
            item.Add(new XElement(name, value));
        }
    }
}
