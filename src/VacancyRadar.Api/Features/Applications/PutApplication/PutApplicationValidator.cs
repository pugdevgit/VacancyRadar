using FastEndpoints;
using FluentValidation;
using VacancyRadar.Core.Applications;

namespace VacancyRadar.Api.Features.Applications.PutApplication;

/// <summary>Invalid applications are answered with 400 Problem Details before the database is reached.</summary>
public sealed class PutApplicationValidator : Validator<PutApplicationRequest>
{
    public PutApplicationValidator()
    {
        RuleFor(r => r.Status)
            .NotNull()
            .Must(status => status is null || ApplicationStatuses.All.Contains(status))
            .WithMessage($"Status must be one of: {string.Join(", ", ApplicationStatuses.All)}.");

        RuleFor(r => r.Note)
            .MaximumLength(PutApplicationRequest.MaxNoteLength)
            // PostgreSQL cannot store the zero character; line breaks are fine in a note.
            .Must(note => note is null || !note.Contains('\0'))
            .WithMessage("Note contains a character that cannot be stored.");
    }
}
