namespace VacancyRadar.Api.Features.Applications.PutApplication;

/// <summary>The whole application: a note that is left out is removed, not kept.</summary>
public sealed class PutApplicationRequest
{
    public const int MaxNoteLength = 2000;

    /// <summary>Identifier from the vacancy list.</summary>
    public long VacancyId { get; init; }

    // Nullable, so that a missing status is an error that names the field.
    /// <summary>saved, applied, interview, offer or rejected. Required.</summary>
    public string? Status { get; init; }

    /// <summary>Any text for yourself, for example who you talked to.</summary>
    public string? Note { get; init; }
}
