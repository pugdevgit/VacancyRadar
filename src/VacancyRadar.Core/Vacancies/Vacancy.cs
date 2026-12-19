namespace VacancyRadar.Core.Vacancies;

/// <summary>
/// A vacancy as a source gives it, mapped to the common model (TZ §5).
/// It has no id: the id is assigned by the database when the vacancy is saved.
/// </summary>
/// <param name="Source">Source name, one of <see cref="VacancySources"/>.</param>
/// <param name="ExternalId">Stable id within the source, for example the number from the vacancy URL.</param>
/// <param name="Url">Link to the vacancy page.</param>
/// <param name="Title">Vacancy title as plain text.</param>
/// <param name="Company">Company name, if the source provides it.</param>
/// <param name="Location">City or work format, if the source provides it.</param>
/// <param name="Salary">Salary as raw text, if the source provides it.</param>
/// <param name="Description">Description as plain text; HTML is already removed.</param>
/// <param name="PublishedAt">When the source published the vacancy.</param>
public sealed record Vacancy(
    string Source,
    string ExternalId,
    Uri Url,
    string Title,
    string? Company,
    string? Location,
    string? Salary,
    string Description,
    DateTimeOffset PublishedAt);
