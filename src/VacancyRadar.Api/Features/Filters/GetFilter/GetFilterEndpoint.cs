using FastEndpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Filters.GetFilter;

/// <summary><c>GET /filters</c>: the filter of the current user, or 404 Problem Details if it is not saved yet.</summary>
public sealed class GetFilterEndpoint(VacancyRadarDbContext db, ICurrentTenant tenant)
    : EndpointWithoutRequest<Results<Ok<FilterDetails>, NotFound>>
{
    public override void Configure()
    {
        Get("/filters");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Your filter";
            s.Description = "Returns what you look for, or 404 if you have not saved a filter yet.";
        });
        // The result type documents 404 without its Problem Details body.
        Description(b => b.ProducesProblem(StatusCodes.Status404NotFound));
    }

    public override async Task<Results<Ok<FilterDetails>, NotFound>> ExecuteAsync(CancellationToken ct)
    {
        var tenantId = await tenant.GetIdAsync(ct);
        var filter = await db.Filters
            .AsNoTracking()
            .Where(f => f.TenantId == tenantId)
            .Select(f => new FilterDetails(
                f.Keywords, f.StopWords, f.Threshold, f.WorkFormat, f.City,
                f.EnglishLevel, f.ExperienceYears, f.UpdatedAt))
            .SingleOrDefaultAsync(ct);

        // The empty 404 gets its Problem Details body from UseStatusCodePages.
        return filter is null ? TypedResults.NotFound() : TypedResults.Ok(filter);
    }
}
