using FastEndpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Api.Features.Filters.PutFilter;

/// <summary><c>PUT /filters</c>: creates or replaces the filter of the current user.</summary>
public sealed class PutFilterEndpoint(IFilterRepository filters, ICurrentTenant tenant)
    : Endpoint<PutFilterRequest, NoContent>
{
    public override void Configure()
    {
        Put("/filters");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Save your filter";
            s.Description = "Creates your filter or replaces it as a whole: fields that are left out are reset.";
            s.ExampleRequest = new PutFilterRequest(
                Threshold: 20,
                Keywords: new Dictionary<string, int> { ["C#"] = 10, [".NET"] = 10, ["PostgreSQL"] = 5 },
                StopWords: new Dictionary<string, int> { ["PHP"] = 20 },
                WorkFormat: "remote",
                City: "Kyiv",
                EnglishLevel: "B1",
                ExperienceYears: 3);
        });
    }

    public override async Task<NoContent> ExecuteAsync(PutFilterRequest req, CancellationToken ct)
    {
        await filters.SaveAsync(await tenant.GetIdAsync(ct), req.ToFilter(), ct);
        return TypedResults.NoContent();
    }
}
