using System.Xml;
using System.Xml.Linq;

namespace VacancyRadar.Infrastructure.Rss;

/// <summary>
/// Loads XML from untrusted sources (TZ §9). DTD processing is prohibited and external resources
/// are never resolved: this blocks XXE (reading local files or internal URLs through entities)
/// and entity expansion attacks ("billion laughs").
/// </summary>
public static class SafeXml
{
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
        Async = true,
    };

    public static async Task<XDocument> LoadAsync(Stream stream, CancellationToken ct)
    {
        using var reader = XmlReader.Create(stream, Settings);
        return await XDocument.LoadAsync(reader, LoadOptions.None, ct);
    }
}
