using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>
/// <c>GET /vacancies</c>: the newest vacancies, optionally from one source (TZ §8, stage 1).
/// Full-text search and keyset pagination come in stage 5.
/// </summary>
public sealed class ListVacanciesEndpoint(VacancyRadarDbContext db)
    : Endpoint<ListVacanciesRequest, ListVacanciesResponse>
{
    public override void Configure()
    {
        Get("/vacancies");
        // Login appears in stage 4; until then the Api listens on localhost only (TZ §9).
        AllowAnonymous();
        // The text for the OpenAPI description; the class comment is for developers and is not published.
        Summary(s =>
        {
            s.Summary = "Newest vacancies";
            s.Description =
                $"Returns the newest vacancies first, optionally from one source: {string.Join(", ", VacancySources.All)}.";
        });
    }

    public override async Task<ListVacanciesResponse> ExecuteAsync(ListVacanciesRequest req, CancellationToken ct)
    {
        var vacancies = db.Vacancies.AsNoTracking();
        if (req.Source is not null)
        {
            vacancies = vacancies.Where(v => v.Source == req.Source);
        }

        // The projection reads only the listed columns; the id makes the order stable for equal dates.
        var items = await vacancies
            .OrderByDescending(v => v.PublishedAt)
            .ThenByDescending(v => v.Id)
            .Take(req.Limit)
            .Select(v => new VacancySummary(
                v.Id, v.Source, v.Title, v.Company, v.Location, v.Salary, v.Url, v.PublishedAt))
            .ToListAsync(ct);

        return new ListVacanciesResponse(items);
    }
}
