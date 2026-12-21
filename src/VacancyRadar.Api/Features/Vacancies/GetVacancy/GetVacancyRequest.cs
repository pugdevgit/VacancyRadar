namespace VacancyRadar.Api.Features.Vacancies.GetVacancy;

/// <summary>Route parameter of <c>GET /vacancies/{id}</c>. A non-numeric id is answered with 400.</summary>
public sealed class GetVacancyRequest
{
    /// <summary>Identifier from the vacancy list.</summary>
    public long Id { get; init; }
}
