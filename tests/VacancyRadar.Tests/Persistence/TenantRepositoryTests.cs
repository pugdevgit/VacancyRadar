using Microsoft.EntityFrameworkCore;
using Npgsql;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

[Collection(DatabaseCollection.Name)]
public sealed class TenantRepositoryTests(PostgresFixture database) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Same_email_in_any_case_is_the_same_user()
    {
        var first = await GetOrAddAsync("User@example.com");
        var second = await GetOrAddAsync("user@EXAMPLE.com");

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Repeated_requests_do_not_use_up_ids()
    {
        await GetOrAddAsync("first@example.com");
        await GetOrAddAsync("first@example.com");

        Assert.Equal(2, await GetOrAddAsync("second@example.com"));
    }

    /// <summary>
    /// Another request adds the same user after our lookup but before our INSERT. An open transaction makes
    /// this happen every time; simply starting several requests at once would collide only by chance.
    /// </summary>
    [Fact]
    public async Task User_added_by_a_simultaneous_request_is_found()
    {
        await using var other = new NpgsqlConnection(database.ConnectionString);
        await other.OpenAsync(Ct);
        await using var transaction = await other.BeginTransactionAsync(Ct);
        await using var insert = new NpgsqlCommand(
            "INSERT INTO tenants (email) VALUES ('user@example.com') RETURNING id", other, transaction);
        var otherId = (long)(await insert.ExecuteScalarAsync(Ct))!;

        // The row is not committed yet, so our lookup finds nothing and our INSERT waits for the transaction.
        var request = GetOrAddAsync("user@example.com");
        await WaitUntilBlockedAsync();
        await transaction.CommitAsync(Ct);

        Assert.Equal(otherId, await request);
    }

    private async Task WaitUntilBlockedAsync()
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock')",
            connection);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!(bool)(await command.ExecuteScalarAsync(timeout.Token))!)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    private async Task<long> GetOrAddAsync(string email)
    {
        var options = new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options;
        await using var db = new VacancyRadarDbContext(options);
        return await new TenantRepository(db).GetOrAddAsync(email, Ct);
    }
}
