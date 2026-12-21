using Npgsql;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>
/// Rules that the database itself enforces for user data (TZ §6): migrations V2–V5 on a real PostgreSQL.
/// Each rejected statement is checked by the name of its constraint, so it cannot fail for another reason.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class UserTablesTests(PostgresFixture database) : IAsyncLifetime
{
    // The tables are empty before each test, so the first user and the first vacancy get id 1.
    private const string AddUser = "INSERT INTO tenants (email) VALUES ('user@example.test');";

    private const string AddVacancy =
        """
        INSERT INTO vacancies (source, external_id, url, title, description, published_at)
        VALUES ('djinni', '1', 'https://example.test/jobs/1/', 'Title', 'Text', now());
        """;

    private const string AddMatch =
        "INSERT INTO matches (tenant_id, vacancy_id, score, passed, reasons, requirements, filter_updated_at) VALUES (1, 1, 10, true, '[]', '[]', now());";

    private const string AddApplication =
        "INSERT INTO applications (tenant_id, vacancy_id, status) VALUES (1, 1, 'saved');";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Email_is_unique_regardless_of_case()
    {
        await ExecuteAsync(AddUser);

        await AssertRejectedAsync("uq_tenants_email_lower", "INSERT INTO tenants (email) VALUES ('USER@example.test')");
    }

    [Fact]
    public async Task Valid_filter_is_accepted_and_optional_fields_may_be_empty()
    {
        await ExecuteAsync(AddUser + "INSERT INTO tenants (email) VALUES ('second@example.test');");

        await ExecuteAsync(
            """
            INSERT INTO filters (tenant_id, keywords, stop_words, work_format, city, english_level, experience_years, threshold)
            VALUES (1, '{"C#": 10, "PostgreSQL": 2.5}', '{"PHP": 20}', 'remote', 'Kyiv', 'B2', 3, 15);
            INSERT INTO filters (tenant_id, threshold) VALUES (2, 0);
            """);

        Assert.Equal(2, await CountAsync("filters"));
    }

    [Fact]
    public async Task User_has_only_one_filter()
    {
        await ExecuteAsync(AddUser + "INSERT INTO filters (tenant_id, threshold) VALUES (1, 0);");

        await AssertRejectedAsync("pk_filters", "INSERT INTO filters (tenant_id, threshold) VALUES (1, 5)");
    }

    [Theory]
    [InlineData("keywords", "'[\"C#\"]'", "ck_filters_keywords")]
    [InlineData("keywords", "'{\"C#\": \"ten\"}'", "ck_filters_keywords")]
    [InlineData("keywords", "'{\"C#\": [10]}'", "ck_filters_keywords")]
    [InlineData("keywords", "'{\".NET\": 5, \"C#\": 0}'", "ck_filters_keywords")]
    [InlineData("stop_words", "'[]'", "ck_filters_stop_words")]
    [InlineData("stop_words", "'{\"PHP\": -20}'", "ck_filters_stop_words")]
    [InlineData("work_format", "'moon'", "ck_filters_work_format")]
    [InlineData("english_level", "'D1'", "ck_filters_english_level")]
    [InlineData("experience_years", "-1", "ck_filters_experience_years")]
    public async Task Invalid_filter_value_is_rejected(string column, string value, string constraint)
    {
        await ExecuteAsync(AddUser);

        await AssertRejectedAsync(constraint, $"INSERT INTO filters (tenant_id, threshold, {column}) VALUES (1, 0, {value})");
    }

    [Fact]
    public async Task Vacancy_is_scored_once_per_user()
    {
        await ExecuteAsync(AddUser + AddVacancy + AddMatch);

        await AssertRejectedAsync("pk_matches", AddMatch);
    }

    [Fact]
    public async Task Vacancy_has_one_application_per_user()
    {
        await ExecuteAsync(AddUser + AddVacancy + AddApplication);

        await AssertRejectedAsync("pk_applications", AddApplication);
    }

    [Fact]
    public async Task Unknown_application_status_is_rejected()
    {
        await ExecuteAsync(AddUser + AddVacancy);

        await AssertRejectedAsync(
            "ck_applications_status",
            "INSERT INTO applications (tenant_id, vacancy_id, status) VALUES (1, 1, 'unknown')");
    }

    [Fact]
    public async Task Deleting_a_user_deletes_their_data_but_not_vacancies()
    {
        await ExecuteAsync(
            AddUser + AddVacancy + AddMatch + AddApplication + "INSERT INTO filters (tenant_id, threshold) VALUES (1, 0);");

        await ExecuteAsync("DELETE FROM tenants WHERE id = 1");

        Assert.Equal(0, await CountAsync("filters"));
        Assert.Equal(0, await CountAsync("matches"));
        Assert.Equal(0, await CountAsync("applications"));
        Assert.Equal(1, await CountAsync("vacancies"));
    }

    [Fact]
    public async Task Deleting_a_vacancy_deletes_its_scores()
    {
        await ExecuteAsync(AddUser + AddVacancy + AddMatch);

        await ExecuteAsync("DELETE FROM vacancies WHERE id = 1");

        Assert.Equal(0, await CountAsync("matches"));
    }

    [Fact]
    public async Task Vacancy_with_an_application_cannot_be_deleted()
    {
        await ExecuteAsync(AddUser + AddVacancy + AddApplication);

        await AssertRejectedAsync("fk_applications_vacancy", "DELETE FROM vacancies WHERE id = 1");
    }

    private async Task AssertRejectedAsync(string constraint, string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(sql));
        Assert.Equal(constraint, error.ConstraintName);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<long> CountAsync(string table)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }
}
