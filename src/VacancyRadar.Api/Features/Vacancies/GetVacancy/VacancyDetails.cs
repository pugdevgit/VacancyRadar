namespace VacancyRadar.Api.Features.Vacancies.GetVacancy;

// It repeats the fields of the list item on purpose: each slice owns its response,
// so one endpoint can change without affecting the other.
/// <summary>The full vacancy.</summary>
/// <param name="Id">Identifier of the vacancy.</param>
/// <param name="Source">The site the vacancy was collected from.</param>
/// <param name="Title">Title as published.</param>
/// <param name="Company">Null when the source does not provide it.</param>
/// <param name="Location">Null when the source does not provide it.</param>
/// <param name="Salary">Text as published; null when the source does not provide it.</param>
/// <param name="Url">The vacancy page on the source site.</param>
/// <param name="Description">Plain text without HTML.</param>
/// <param name="PublishedAt">When the source published the vacancy (UTC).</param>
/// <param name="CollectedAt">When VacancyRadar saved the vacancy (UTC).</param>
public sealed record VacancyDetails(
    long Id,
    string Source,
    string Title,
    string? Company,
    string? Location,
    string? Salary,
    string Url,
    string Description,
    DateTimeOffset PublishedAt,
    DateTimeOffset CollectedAt);
