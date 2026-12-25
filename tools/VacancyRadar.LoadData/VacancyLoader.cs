using Npgsql;
using NpgsqlTypes;
using VacancyRadar.Core.Vacancies;

namespace VacancyRadar.LoadData;

/// <summary>Writes vacancies to an empty database, as fast as PostgreSQL can (COPY) or row by row for a comparison.</summary>
public sealed class VacancyLoader(NpgsqlDataSource database)
{
    private const string Columns =
        "source, external_id, url, title, company, location, salary, description, published_at, collected_at";

    /// <summary>The working database is never empty, so a wrong address cannot fill it with fictional vacancies.</summary>
    public async Task ThrowIfNotEmptyAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT EXISTS (SELECT 1 FROM vacancies) OR EXISTS (SELECT 1 FROM tenants)");
        if (await command.ExecuteScalarAsync(ct) is true)
        {
            throw new InvalidOperationException("The database already has data. Only an empty one is filled.");
        }
    }

    /// <summary>One command and one stream of rows in the binary format of PostgreSQL.</summary>
    public async Task CopyAsync(IEnumerable<Vacancy> vacancies, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var writer = await connection.BeginBinaryImportAsync($"COPY vacancies ({Columns}) FROM STDIN (FORMAT binary)", ct);
        // The limit is for the whole load, not for one row, and a million rows take longer than usual commands.
        writer.Timeout = TimeSpan.Zero;
        foreach (var vacancy in vacancies)
        {
            await writer.StartRowAsync(ct);
            foreach (var text in Texts(vacancy))
            {
                await writer.WriteAsync(text, NpgsqlDbType.Text, ct);
            }

            foreach (var time in Times(vacancy))
            {
                await writer.WriteAsync(time, NpgsqlDbType.TimestampTz, ct);
            }
        }

        // Without this line everything is rolled back.
        await writer.CompleteAsync(ct);
    }

    /// <summary>A prepared command for every row, in one transaction: a fair opponent, not the slowest one.</summary>
    public async Task InsertAsync(IEnumerable<Vacancy> vacancies, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand(
            $"INSERT INTO vacancies ({Columns}) VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)", connection, transaction);
        for (var i = 1; i <= 10; i++)
        {
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = i <= 8 ? NpgsqlDbType.Text : NpgsqlDbType.TimestampTz });
        }

        await command.PrepareAsync(ct);
        foreach (var vacancy in vacancies)
        {
            object?[] values = [.. Texts(vacancy), .. Times(vacancy)];
            for (var i = 0; i < values.Length; i++)
            {
                command.Parameters[i].Value = values[i] ?? DBNull.Value;
            }

            await command.ExecuteNonQueryAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }

    /// <summary>Without fresh statistics PostgreSQL would plan the first queries as if the table were empty.</summary>
    public async Task AnalyzeAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand("VACUUM ANALYZE vacancies");
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync(ct);
    }

    private static string?[] Texts(Vacancy v) =>
        [v.Source, v.ExternalId, v.Url.AbsoluteUri, v.Title, v.Company, v.Location, v.Salary, v.Description];

    /// <summary>When it was published and when Collector would have found it.</summary>
    private static DateTime[] Times(Vacancy v) => [v.PublishedAt.UtcDateTime, v.PublishedAt.UtcDateTime.AddMinutes(15)];
}
