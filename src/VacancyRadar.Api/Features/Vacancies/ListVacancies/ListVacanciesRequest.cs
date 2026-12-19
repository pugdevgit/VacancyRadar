namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>Query parameters of <c>GET /vacancies</c>, for example <c>?source=djinni&amp;limit=50</c>.</summary>
public sealed class ListVacanciesRequest
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    /// <summary>How many of the newest vacancies to return, from 1 to <see cref="MaxLimit"/>.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Only vacancies from this source; all sources when not set.</summary>
    public string? Source { get; init; }
}
