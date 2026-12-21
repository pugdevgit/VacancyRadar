using System.ComponentModel;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

// The default is set twice on purpose: the constructor default makes the parameter optional in the
// OpenAPI description, and [DefaultValue] shows its value there. A test checks both.
/// <summary>Query parameters of <c>GET /vacancies</c>, for example <c>?source=djinni&amp;limit=50</c>.</summary>
/// <param name="Limit">How many of the newest vacancies to return.</param>
/// <param name="Source">Only vacancies from this source; all sources when not set.</param>
public sealed record ListVacanciesRequest(
    [property: DefaultValue(ListVacanciesRequest.DefaultLimit)] int Limit = ListVacanciesRequest.DefaultLimit,
    string? Source = null)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
}
