using Microsoft.EntityFrameworkCore;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>The rule "one reading in 30 minutes" (TZ §5) is decided by SQL and the clock of the database.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class CollectionLimiterTests(PostgresFixture database) : IAsyncLifetime
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task First_reading_is_allowed_and_the_next_one_has_to_wait()
    {
        Assert.Null(await TryStartAsync());

        AssertClose(Interval, await TryStartAsync());
    }

    [Fact]
    public async Task Asking_too_early_does_not_make_the_wait_longer()
    {
        await TryStartAsync();
        await MoveLastReadingAsync(minutesAgo: 20);

        AssertClose(TimeSpan.FromMinutes(10), await TryStartAsync());
        AssertClose(TimeSpan.FromMinutes(10), await TryStartAsync());
    }

    [Fact]
    public async Task Reading_is_allowed_once_when_the_interval_is_over()
    {
        await TryStartAsync();
        await MoveLastReadingAsync(minutesAgo: 30);

        Assert.Null(await TryStartAsync());

        AssertClose(Interval, await TryStartAsync());
    }

    [Theory]
    [InlineData(true)] // nobody has read the sites yet
    [InlineData(false)]
    public async Task Of_many_collectors_that_ask_at_once_only_one_is_allowed(bool first)
    {
        if (!first)
        {
            await TryStartAsync();
            await MoveLastReadingAsync(minutesAgo: 60);
        }

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(TryStartAsync, Ct)));

        Assert.Single(answers, wait => wait is null);
    }

    /// <summary>Every call has its own connection, like a program that was started again.</summary>
    private async Task<TimeSpan?> TryStartAsync()
    {
        await using var db = CreateContext();
        return await new CollectionLimiter(db).TryStartAsync(Interval, Ct);
    }

    private async Task MoveLastReadingAsync(int minutesAgo)
    {
        await using var db = CreateContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE last_collection SET started_at = now() - make_interval(mins => {minutesAgo})", Ct);
    }

    private static void AssertClose(TimeSpan expected, TimeSpan? actual)
    {
        Assert.NotNull(actual);
        Assert.InRange(actual.Value, expected - TimeSpan.FromSeconds(30), expected);
    }

    private VacancyRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);
}
