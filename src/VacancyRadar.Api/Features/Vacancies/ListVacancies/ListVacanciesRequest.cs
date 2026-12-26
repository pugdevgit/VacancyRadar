using System.ComponentModel;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

// The default is set twice on purpose: the constructor default makes the parameter optional in the
// OpenAPI description, and [DefaultValue] shows its value there. A test checks both.
/// <summary>Query parameters of <c>GET /vacancies</c>, for example <c>?source=djinni&amp;limit=50</c>.</summary>
/// <param name="Limit">How many of the newest vacancies to return.</param>
/// <param name="Source">Only vacancies from this source; all sources when not set.</param>
/// <param name="Search">Words that must all occur in the title or the description; case does not matter.</param>
/// <param name="After">For the next page: the value of <c>next</c> from the previous one. The other parameters stay the same.</param>
public sealed record ListVacanciesRequest(
    [property: DefaultValue(ListVacanciesRequest.DefaultLimit)] int Limit = ListVacanciesRequest.DefaultLimit,
    string? Source = null,
    string? Search = null,
    long? After = null)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
    public const int MinSearchLength = 2;
    public const int MaxSearchLength = 100;
}
