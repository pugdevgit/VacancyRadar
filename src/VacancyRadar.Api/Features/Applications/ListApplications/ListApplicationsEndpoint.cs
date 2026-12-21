using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Core.Applications;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Applications.ListApplications;

/// <summary>
/// <c>GET /applications</c>: applications of the current user, optionally with one status.
/// All of them are returned: the user adds them by hand, so there are few.
/// </summary>
public sealed class ListApplicationsEndpoint(VacancyRadarDbContext db, ICurrentTenant tenant)
    : Endpoint<ListApplicationsRequest, ListApplicationsResponse>
{
    public override void Configure()
    {
        Get("/applications");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Your applications";
            s.Description =
                "Returns the vacancies you track, the last changed first, optionally with one status: " +
                $"{string.Join(", ", ApplicationStatuses.All)}.";
        });
    }

    public override async Task<ListApplicationsResponse> ExecuteAsync(
        ListApplicationsRequest req, CancellationToken ct)
    {
        var tenantId = await tenant.GetIdAsync(ct);
        var applications = db.Applications.AsNoTracking().Where(a => a.TenantId == tenantId);
        if (req.Status is not null)
        {
            applications = applications.Where(a => a.Status == req.Status);
        }

        // The vacancy id makes the order stable for equal times.
        var items = await applications
            .OrderByDescending(a => a.UpdatedAt)
            .ThenByDescending(a => a.VacancyId)
            .Select(a => new ApplicationSummary(
                a.VacancyId, a.Vacancy.Title, a.Vacancy.Company, a.Vacancy.Url,
                a.Status, a.Note, a.CreatedAt, a.UpdatedAt))
            .ToListAsync(ct);

        return new ListApplicationsResponse(items);
    }
}
