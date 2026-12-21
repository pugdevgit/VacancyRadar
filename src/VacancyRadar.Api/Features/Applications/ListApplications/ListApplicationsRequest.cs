namespace VacancyRadar.Api.Features.Applications.ListApplications;

/// <summary>Query parameters of <c>GET /applications</c>, for example <c>?status=applied</c>.</summary>
/// <param name="Status">Only applications with this status; all statuses when not set.</param>
public sealed record ListApplicationsRequest(string? Status = null);
