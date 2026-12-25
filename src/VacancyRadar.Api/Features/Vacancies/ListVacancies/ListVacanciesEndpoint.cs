using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>
/// <c>GET /vacancies</c>: the newest vacancies, optionally from one source or with some words (TZ §8).
/// Full-text search and keyset pagination come after the first measurement (stage 5).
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
                "With several words in the search all of them must occur in the title or the description.";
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

    /// <summary>In a search "100%" means a percent sign, not "anything".</summary>
    private static string EscapeWildcards(string word) =>
        word.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
