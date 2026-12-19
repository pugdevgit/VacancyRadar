namespace VacancyRadar.Api.Features.Vacancies.GetVacancy;

/// <summary>
/// The full vacancy. It repeats the fields of the list item on purpose: each slice owns its response,
/// so one endpoint can change without affecting the other.
/// </summary>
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
