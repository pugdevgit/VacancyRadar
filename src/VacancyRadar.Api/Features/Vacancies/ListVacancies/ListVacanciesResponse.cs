namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>One page of vacancies, the newest first.</summary>
/// <param name="Items">The vacancies of this page.</param>
/// <param name="Next">Send it as <c>after</c> to get the next page; null when there are no more vacancies.</param>
public sealed record ListVacanciesResponse(IReadOnlyList<VacancySummary> Items, long? Next);

/// <summary>A short list item without the description; <c>GET /vacancies/{id}</c> returns the full vacancy.</summary>
/// <param name="Id">Identifier for <c>GET /vacancies/{id}</c>.</param>
/// <param name="Source">The site the vacancy was collected from.</param>
/// <param name="Title">Title as published.</param>
/// <param name="Company">Null when the source does not provide it.</param>
/// <param name="Location">Null when the source does not provide it.</param>
/// <param name="Salary">Text as published; null when the source does not provide it.</param>
/// <param name="Url">The vacancy page on the source site.</param>
/// <param name="PublishedAt">When the source published the vacancy (UTC).</param>
public sealed record VacancySummary(
    long Id,
    string Source,
    string Title,
    string? Company,
    string? Location,
    string? Salary,
    string Url,
    DateTimeOffset PublishedAt);
