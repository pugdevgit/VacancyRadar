namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// A row of the <c>matches</c> table as EF Core reads it, only with the columns that queries need.
/// Scores are written by <see cref="MatchRepository"/> with a single SQL statement.
/// </summary>
public sealed class MatchEntity
{
    public long TenantId { get; init; }
    public long VacancyId { get; init; }
    public int Score { get; init; }
    public bool Passed { get; init; }
    public required string Reasons { get; init; }
    public required string Requirements { get; init; }
    public DateTimeOffset FilterUpdatedAt { get; init; }
    public DateTimeOffset? NotifiedAt { get; init; }
    public DateTimeOffset? TelegramNotifiedAt { get; init; }
}
