using System.Text.Json;
using System.Text.Json.Serialization;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>The format of the <c>jsonb</c> columns of the <c>matches</c> table, the same for writing and reading.</summary>
internal static class MatchJson
{
    // Names instead of numbers for enums, so the stored JSON is readable and survives reordering.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Write<T>(IReadOnlyList<T> items) => JsonSerializer.Serialize(items, Options);

    public static IReadOnlyList<T> Read<T>(string json) => JsonSerializer.Deserialize<List<T>>(json, Options)!;
}
