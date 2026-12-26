using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>
/// <c>GET /vacancies</c>: the newest vacancies page by page, optionally from one source or with some words (TZ §8).
/// Full-text search comes in the next part of stage 5.
/// </summary>
public sealed class ListVacanciesEndpoint(VacancyRadarDbContext db)
    : Endpoint<ListVacanciesRequest, ListVacanciesResponse>
{
    public override void Configure()
    {
        Get("/vacancies");
        // The text for the OpenAPI description; the class comment is for developers and is not published.
        Summary(s =>
        {
            s.Summary = "Newest vacancies";
            s.Description =
                $"Returns the newest vacancies first, optionally from one source: {string.Join(", ", VacancySources.All)}. " +
                "With several words in the search all of them must occur in the title or the description. " +
                "For the next page send the value of next as after.";
        });
    }

    public override async Task<ListVacanciesResponse> ExecuteAsync(ListVacanciesRequest req, CancellationToken ct)
    {
        var vacancies = db.Vacancies.AsNoTracking();
        if (req.Source is not null)
        {
            vacancies = vacancies.Where(v => v.Source == req.Source);
        }

        // Simple and slow on purpose: every text is read. The measurement shows what an index changes.
        foreach (var word in req.Search?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [])
        {
            var pattern = $"%{EscapeWildcards(word)}%";
            vacancies = vacancies.Where(v =>
                EF.Functions.ILike(v.Title, pattern, @"\") || EF.Functions.ILike(v.Description, pattern, @"\"));
        }

        if (req.After is not null)
        {
            var last = await db.Vacancies.AsNoTracking()
                .Where(v => v.Id == req.After)
                .Select(v => new { v.PublishedAt, v.Id })
                .SingleOrDefaultAsync(ct);
            if (last is null)
            {
                ThrowError(r => r.After!, "There is no such vacancy.");
            }

            // Compared as a pair, (published_at, id) < (..., ...): PostgreSQL goes to this place in the index at once.
            // A page number would make it read all the pages before.
            vacancies = vacancies.Where(v => EF.Functions.LessThan(
                ValueTuple.Create(v.PublishedAt, v.Id), ValueTuple.Create(last.PublishedAt, last.Id)));
        }

        // The projection reads only the listed columns; the id makes the order stable for equal dates.
        // One vacancy more than asked shows whether there is a next page.
        var items = await vacancies
            .OrderByDescending(v => v.PublishedAt)
            .ThenByDescending(v => v.Id)
            .Take(req.Limit + 1)
            .Select(v => new VacancySummary(
                v.Id, v.Source, v.Title, v.Company, v.Location, v.Salary, v.Url, v.PublishedAt))
            .ToListAsync(ct);

        if (items.Count <= req.Limit)
        {
            return new ListVacanciesResponse(items, Next: null);
        }

        items.RemoveAt(req.Limit);
        return new ListVacanciesResponse(items, Next: items[^1].Id);
    }

    /// <summary>In a search "100%" means a percent sign, not "anything".</summary>
    private static string EscapeWildcards(string word) =>
        word.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
