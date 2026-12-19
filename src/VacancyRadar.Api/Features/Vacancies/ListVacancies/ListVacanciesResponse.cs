namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>
/// The list is wrapped in an object, not returned as a bare array: a cursor for keyset pagination
/// can be added in stage 5 without breaking clients.
/// </summary>
public sealed record ListVacanciesResponse(IReadOnlyList<VacancySummary> Items);

/// <summary>A short list item. The description is left out; it is returned by <c>GET /vacancies/{id}</c>.</summary>
public sealed record VacancySummary(
    long Id,
    string Source,
    string Title,
    string? Company,
    string? Location,
    string? Salary,
    string Url,
    DateTimeOffset PublishedAt);
