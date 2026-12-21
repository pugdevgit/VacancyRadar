namespace VacancyRadar.Api.Features.Applications.ListApplications;

// Wrapped in an object, like the vacancy list, so that pagination can be added without breaking clients.
/// <summary>Your applications, the last changed first.</summary>
public sealed record ListApplicationsResponse(IReadOnlyList<ApplicationSummary> Items);

/// <summary>Your status and note together with the vacancy they belong to.</summary>
/// <param name="VacancyId">Identifier for <c>GET /vacancies/{id}</c>.</param>
/// <param name="Title">Title of the vacancy as published.</param>
/// <param name="Company">Null when the source does not provide it.</param>
/// <param name="Url">The vacancy page on the source site.</param>
/// <param name="Status">saved, applied, interview, offer or rejected.</param>
/// <param name="Note">Null when there is no note.</param>
/// <param name="CreatedAt">When you first saved the application (UTC).</param>
/// <param name="UpdatedAt">When the status or the note last changed (UTC).</param>
public sealed record ApplicationSummary(
    long VacancyId,
    string Title,
    string? Company,
    string Url,
    string Status,
    string? Note,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
