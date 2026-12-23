using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VacancyRadar.Core.Messaging;
using VacancyRadar.Infrastructure.Persistence;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>
/// The <c>outbox</c> table. The database and RabbitMQ have no common transaction, so a message is first saved
/// with the data, which one transaction can do, and sent afterwards.
/// </summary>
public sealed class Outbox(VacancyRadarDbContext db, IMessagePublisher publisher, ILogger<Outbox> logger) : IOutbox
{
    /// <summary>Small enough to be confirmed well within the timeout of the publisher.</summary>
    public const int BatchSize = 100;

    /// <summary>Saves messages; the caller must have an open transaction with the data they are about.</summary>
    public static async Task AddAsync<T>(VacancyRadarDbContext db, IReadOnlyCollection<T> messages, CancellationToken ct)
        where T : notnull
    {
        if (messages.Count == 0)
        {
            return;
        }

        var payloads = messages.Select(m => JsonSerializer.Serialize(m, MessageJson.Options)).ToArray();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO outbox (type, payload)
            SELECT {TypeOf<T>()}, payload::jsonb FROM unnest({payloads}::text[]) AS m (payload)
            """,
            ct);
    }

    public async Task<int> SendAsync<T>(CancellationToken ct) where T : notnull
    {
        int sent = 0, batchCount;
        do
        {
            batchCount = await SendBatchAsync<T>(ct);
            sent += batchCount;
        }
        while (batchCount == BatchSize);

        if (sent > 0)
        {
            logger.LogInformation("Sent {Count} messages {Type} from the outbox", sent, TypeOf<T>());
        }

        return sent;
    }

    private async Task<int> SendBatchAsync<T>(CancellationToken ct) where T : notnull
    {
        // The rows stay locked until they are deleted. Another sender skips them instead of waiting or sending them too.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.Database.SqlQuery<Row>(
            $"""
            SELECT id AS "Id", payload::text AS "Payload"
            FROM outbox
            WHERE type = {TypeOf<T>()}
            ORDER BY id
            LIMIT {BatchSize}
            FOR UPDATE SKIP LOCKED
            """)
            .ToListAsync(ct);
        if (rows.Count == 0)
        {
            return 0;
        }

        await publisher.PublishAsync(
            rows.Select(row => JsonSerializer.Deserialize<T>(row.Payload, MessageJson.Options)!).ToArray(), ct);

        // RabbitMQ has the messages, so a shutdown must not interrupt this step: they would be sent again.
        var ids = rows.Select(row => row.Id).ToArray();
        await db.Database.ExecuteSqlAsync($"DELETE FROM outbox WHERE id = ANY ({ids})", CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return rows.Count;
    }

    private static string TypeOf<T>() => RabbitMqTopology.RouteOf<T>().RoutingKey;

    private sealed record Row(long Id, string Payload);
}
