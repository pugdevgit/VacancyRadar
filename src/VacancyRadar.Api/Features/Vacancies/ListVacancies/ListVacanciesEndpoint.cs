using Dapper;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using VacancyRadar.Core.Vacancies;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Api.Features.Vacancies.ListVacancies;

/// <summary>
/// <c>GET /vacancies</c>: the newest vacancies page by page, optionally from one source or with some words (TZ §8).
/// The query is written in SQL and run with Dapper, because the search uses what only PostgreSQL has.
/// </summary>
public sealed class ListVacanciesEndpoint(VacancyRadarDbContext db)
    : Endpoint<ListVacanciesRequest, ListVacanciesResponse>
{
    /// <summary>How many of the newest vacancies are looked through before the index of words is used.</summary>
    public const int NewestToTry = 2000;

    private const string Columns = "id, source, title, company, location, salary, url, published_at AS PublishedAt";

    // search_words prepares the search in the same way as the saved texts (V12).
    private const string HasWords = "search_vector @@ plainto_tsquery('simple', search_words(@search))";

    // The id makes the order stable for equal dates.
    private const string NewestFirst = "ORDER BY PublishedAt DESC, id DESC LIMIT @take";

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
                "Only whole words are found: Java does not find JavaScript. " +
                "For the next page send the value of next as after.";
        });
    }

    public override async Task<ListVacanciesResponse> ExecuteAsync(ListVacanciesRequest req, CancellationToken ct)
    {
        // Only fixed parts are put together here; what the user sent goes to the database as parameters.
        var conditions = new List<string> { "TRUE" };
        var parameters = new DynamicParameters();
        // One vacancy more than asked shows whether there is a next page.
        parameters.Add("take", req.Limit + 1);

        if (req.Source is not null)
        {
            conditions.Add("source = @source");
            parameters.Add("source", req.Source);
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

            // Compared as a pair: PostgreSQL goes to this place in the index at once.
            // A page number would make it read all the pages before.
            conditions.Add("(published_at, id) < (@publishedAt, @id)");
            parameters.Add("publishedAt", last.PublishedAt);
            parameters.Add("id", last.Id);
        }

        var where = string.Join(" AND ", conditions);
        List<VacancySummary> items;
        if (req.Search is null)
        {
            items = await QueryAsync($"SELECT {Columns} FROM vacancies WHERE {where} {NewestFirst}", parameters, ct);
        }
        else
        {
            parameters.Add("search", req.Search);
            items = await SearchAsync(where, parameters, req.Limit, ct);
        }

        if (items.Count <= req.Limit)
        {
            return new ListVacanciesResponse(items, Next: null);
        }

        items.RemoveAt(req.Limit);
        return new ListVacanciesResponse(items, Next: items[^1].Id);
    }

    /// <summary>
    /// A common word is quickly found among the newest vacancies, a rare one with the index of words. PostgreSQL cannot
    /// choose between them itself: it does not know how rare a rare word is (docs/performance.md), so both are tried in turn.
    /// </summary>
    private async Task<List<VacancySummary>> SearchAsync(
        string where, DynamicParameters parameters, int limit, CancellationToken ct)
    {
        var items = await QueryAsync(
            $"""
            SELECT {Columns}
            FROM (SELECT * FROM vacancies WHERE {where} ORDER BY published_at DESC, id DESC LIMIT {NewestToTry}) AS newest
            WHERE {HasWords} {NewestFirst}
            """,
            parameters, ct);
        if (items.Count > limit)
        {
            return items;
        }

        // MATERIALIZED: first all vacancies with the words, then the order. Otherwise PostgreSQL may go through the dates again.
        // It may also prefer to read the whole table, so that is forbidden until the end of the transaction.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL enable_seqscan = off", ct);
        return await QueryAsync(
            $"""
            WITH found AS MATERIALIZED (SELECT {Columns} FROM vacancies WHERE {where} AND {HasWords})
            SELECT * FROM found {NewestFirst}
            """,
            parameters, ct);
    }

    /// <summary>Dapper opens the connection of the context when it is closed, and then closes it.</summary>
    private async Task<List<VacancySummary>> QueryAsync(string sql, DynamicParameters parameters, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        var rows = await db.Database.GetDbConnection()
            .QueryAsync<Row>(new CommandDefinition(sql, parameters, transaction, cancellationToken: ct));
        return rows
            .Select(r => new VacancySummary(
                r.Id, r.Source, r.Title, r.Company, r.Location, r.Salary, r.Url, r.PublishedAt))
            .ToList();
    }

    /// <summary>Dapper needs exactly the types of Npgsql, and there a date is a <see cref="DateTime"/> in UTC.</summary>
    private sealed record Row(
        long Id,
        string Source,
        string Title,
        string? Company,
        string? Location,
        string? Salary,
        string Url,
        DateTime PublishedAt);
}
