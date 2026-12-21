using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Tests.Support;

/// <summary>Fictional vacancies for tests; only the fields a test cares about are set by the caller.</summary>
internal static class TestVacancies
{
    public static readonly DateTimeOffset BaseTime = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    public static Vacancy Create(string externalId, DateTimeOffset? publishedAt = null) => new(
        Source: VacancySources.Djinni,
        ExternalId: externalId,
        Url: new Uri($"https://example.test/jobs/{externalId}/"),
        Title: $"Fictional .NET Developer {externalId}",
        Company: "Example Company",
        Location: "Remote",
        Salary: "$1000-2000",
        Description: $"Fictional description {externalId}.",
        PublishedAt: publishedAt ?? BaseTime);

    /// <summary>Vacancies published one hour apart: the last one is the newest.</summary>
    public static Vacancy[] Many(int count) =>
        Enumerable.Range(1, count).Select(i => Create(i.ToString(), BaseTime.AddHours(i))).ToArray();
}
