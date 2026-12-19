using FastEndpoints;
using FluentValidation;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>Invalid parameters are answered with 400 Problem Details before the database is queried.</summary>
public sealed class ListVacanciesValidator : Validator<ListVacanciesRequest>
{
    public ListVacanciesValidator()
    {
        RuleFor(r => r.Limit).InclusiveBetween(1, ListVacanciesRequest.MaxLimit);

        RuleFor(r => r.Source)
            .Must(source => VacancySources.All.Contains(source))
            .When(r => r.Source is not null)
            .WithMessage($"Source must be one of: {string.Join(", ", VacancySources.All)}.");
    }
}
