using FastEndpoints;
using FluentValidation;
using VacancyRadar.Core.Applications;

namespace VacancyRadar.Api.Features.Applications.ListApplications;

/// <summary>An unknown status is answered with 400 Problem Details, not with an empty list.</summary>
public sealed class ListApplicationsValidator : Validator<ListApplicationsRequest>
{
    public ListApplicationsValidator()
    {
        RuleFor(r => r.Status)
            .Must(status => ApplicationStatuses.All.Contains(status))
            .When(r => r.Status is not null)
            .WithMessage($"Status must be one of: {string.Join(", ", ApplicationStatuses.All)}.");
    }
}
