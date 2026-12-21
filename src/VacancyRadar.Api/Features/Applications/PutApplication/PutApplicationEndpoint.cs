using FastEndpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using VacancyRadar.Api.Tenants;
using VacancyRadar.Core.Applications;

namespace VacancyRadar.Api.Features.Applications.PutApplication;

/// <summary>
/// <c>PUT /applications/{vacancyId}</c>: creates or replaces the application of the current user for a vacancy,
/// or answers 404 Problem Details if there is no such vacancy.
/// </summary>
public sealed class PutApplicationEndpoint(IApplicationRepository applications, ICurrentTenant tenant)
    : Endpoint<PutApplicationRequest, Results<NoContent, NotFound>>
{
    public override void Configure()
    {
        Put("/applications/{vacancyId}");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "Track a vacancy";
            s.Description =
                "Saves your status and note for a vacancy, replacing both if they were saved before. " +
                $"Statuses, in any order: {string.Join(", ", ApplicationStatuses.All)}.";
            s.ExampleRequest = new PutApplicationRequest
            {
                Status = ApplicationStatuses.Applied,
                Note = "Sent my CV through the site.",
            };
        });
        // The result type documents 404 without its Problem Details body.
        Description(b => b.ProducesProblem(StatusCodes.Status404NotFound));
    }

    public override async Task<Results<NoContent, NotFound>> ExecuteAsync(
        PutApplicationRequest req, CancellationToken ct)
    {
        var note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        var saved = await applications.SaveAsync(
            await tenant.GetIdAsync(ct), req.VacancyId, req.Status!, note, ct);

        // The empty 404 gets its Problem Details body from UseStatusCodePages.
        return saved ? TypedResults.NoContent() : TypedResults.NotFound();
    }
}
