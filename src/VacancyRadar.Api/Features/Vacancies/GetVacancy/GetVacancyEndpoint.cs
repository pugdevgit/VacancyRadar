using FastEndpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Vacancies.GetVacancy;

/// <summary><c>GET /vacancies/{id}</c>: one vacancy with its description, or 404 Problem Details.</summary>
public sealed class GetVacancyEndpoint(VacancyRadarDbContext db)
    : Endpoint<GetVacancyRequest, Results<Ok<VacancyDetails>, NotFound>>
{
    public override void Configure()
    {
        Get("/vacancies/{id}");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
    }

    public override async Task<Results<Ok<VacancyDetails>, NotFound>> ExecuteAsync(
        GetVacancyRequest req, CancellationToken ct)
    {
        var vacancy = await db.Vacancies
            .AsNoTracking()
            .Where(v => v.Id == req.Id)
            .Select(v => new VacancyDetails(
                v.Id, v.Source, v.Title, v.Company, v.Location, v.Salary, v.Url,
                v.Description, v.PublishedAt, v.CollectedAt))
            .SingleOrDefaultAsync(ct);

        // The empty 404 gets its Problem Details body from UseStatusCodePages.
        return vacancy is null ? TypedResults.NotFound() : TypedResults.Ok(vacancy);
    }
}
