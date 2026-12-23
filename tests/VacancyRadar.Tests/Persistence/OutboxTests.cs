using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Messaging;
using VacancyRadar.Infrastructure.Persistence;
using VacancyRadar.Tests.Support;
using VacancyRadar.Tests.Support.Database;

namespace VacancyRadar.Tests.Persistence;

/// <summary>What happens to messages between saving a vacancy and the confirmation of RabbitMQ, which is a fake here.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class OutboxTests(PostgresFixture database) : IAsyncLifetime
{
    private readonly FakePublisher _publisher = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await database.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Every_new_vacancy_has_one_message()
    {
        await SaveVacanciesAsync(2);
        await SaveVacanciesAsync(3); // the first two are known already

        Assert.Equal(3, await SendAsync(Ct));

        var ids = await QueryAsync<long>("SELECT id AS \"Value\" FROM vacancies ORDER BY id");
        Assert.Equal(ids.Select(id => new VacancyCollected(id)), _publisher.Sent);
        Assert.Equal(0, await CountAsync("outbox"));
        Assert.Equal(0, await SendAsync(Ct));
    }

    /// <summary>Otherwise there could be a vacancy that nobody is told about.</summary>
    [Fact]
    public async Task Vacancy_is_not_saved_without_its_message()
    {
        await ExecuteAsync("ALTER TABLE outbox ADD CONSTRAINT ck_test_broken CHECK (false)");
        try
        {
            await Assert.ThrowsAnyAsync<Exception>(() => SaveVacanciesAsync(1));
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE outbox DROP CONSTRAINT ck_test_broken");
        }

        Assert.Equal(0, await CountAsync("vacancies"));
    }

    [Fact]
    public async Task Messages_stay_until_rabbitmq_works()
    {
        await SaveVacanciesAsync(2);
        _publisher.BeforeConfirming = () => throw new TimeoutException("RabbitMQ is down.");

        await Assert.ThrowsAsync<TimeoutException>(() => SendAsync(Ct));
        Assert.Equal(2, await CountAsync("outbox"));

        _publisher.BeforeConfirming = null;
        Assert.Equal(2, await SendAsync(Ct));
        Assert.Equal(0, await CountAsync("outbox"));
    }

    /// <summary>RabbitMQ has confirmed the message, so stopping the program now must not cause a second one.</summary>
    [Fact]
    public async Task Shutdown_right_after_sending_does_not_repeat_the_message()
    {
        await SaveVacanciesAsync(1);
        using var shutdown = new CancellationTokenSource();
        _publisher.BeforeConfirming = shutdown.Cancel;

        Assert.Equal(1, await SendAsync(shutdown.Token));

        Assert.Equal(0, await CountAsync("outbox"));
    }

    /// <summary>The run and the regular check may send at the same moment, and somebody may start two collectors.</summary>
    [Fact]
    public async Task Two_senders_at_once_do_not_send_the_same_message()
    {
        await SaveVacanciesAsync(1);
        var secondSender = -1;
        _publisher.BeforeConfirming = () =>
        {
            _publisher.BeforeConfirming = null;
            // It must not wait for the first one either.
            secondSender = Task.Run(() => SendAsync(Ct), Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct).GetAwaiter().GetResult();
        };

        Assert.Equal(1, await SendAsync(Ct));

        Assert.Equal(0, secondSender);
        Assert.Single(_publisher.Sent);
    }

    [Fact]
    public async Task Many_messages_are_sent_in_batches()
    {
        await SaveVacanciesAsync(Outbox.BatchSize * 2 + 1);

        Assert.Equal(Outbox.BatchSize * 2 + 1, await SendAsync(Ct));

        Assert.Equal(3, _publisher.Calls);
        Assert.Equal(_publisher.Sent.Count, _publisher.Sent.Distinct().Count());
    }

    [Fact]
    public async Task Messages_of_another_type_are_left_alone()
    {
        await SaveVacanciesAsync(1);
        await using var db = CreateContext();

        Assert.Equal(0, await new Outbox(db, _publisher, NullLogger<Outbox>.Instance).SendAsync<VacancyMatched>(Ct));

        Assert.Equal(1, await CountAsync("outbox"));
    }

    /// <summary>Every call has its own connection, like a program that was started again.</summary>
    private async Task<int> SendAsync(CancellationToken ct)
    {
        await using var db = CreateContext();
        return await new Outbox(db, _publisher, NullLogger<Outbox>.Instance).SendAsync<VacancyCollected>(ct);
    }

    private async Task SaveVacanciesAsync(int count)
    {
        await using var db = CreateContext();
        await new VacancyRepository(db).AddNewAsync(TestVacancies.Many(count), Ct);
    }

    private async Task<int> CountAsync(string table) =>
        (await QueryAsync<int>($"SELECT count(*)::int AS \"Value\" FROM {table}"))[0];

    private async Task<List<T>> QueryAsync<T>(string sql)
    {
        await using var db = CreateContext();
        return await db.Database.SqlQueryRaw<T>(sql).ToListAsync(Ct);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var db = CreateContext();
        await db.Database.ExecuteSqlRawAsync(sql, Ct);
    }

    private VacancyRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<VacancyRadarDbContext>().UseNpgsql(database.ConnectionString).Options);

    private sealed class FakePublisher : IMessagePublisher
    {
        public List<object> Sent { get; } = [];

        public int Calls { get; private set; }

        /// <summary>Runs while the messages are on their way; an exception means they were not confirmed.</summary>
        public Action? BeforeConfirming { get; set; }

        public Task PublishAsync<T>(IReadOnlyCollection<T> messages, CancellationToken ct) where T : notnull
        {
            BeforeConfirming?.Invoke();
            Calls++;
            Sent.AddRange(messages.Cast<object>());
            return Task.CompletedTask;
        }
    }
}
