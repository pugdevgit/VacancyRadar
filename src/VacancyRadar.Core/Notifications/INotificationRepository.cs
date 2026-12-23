using VacancyRadar.Core.Scoring;

namespace VacancyRadar.Core.Notifications;

/// <summary>A port for what has to be sent to users. Implementations live in Infrastructure.</summary>
public interface INotificationRepository
{
    /// <summary>
    /// Returns suitable vacancies that were not sent to the channel yet, grouped by user, the highest score first.
    /// Scores calculated with an older version of the filter are left out. The age does not matter here:
    /// old vacancies are not scored in the first place.
    /// </summary>
    Task<IReadOnlyList<UnsentVacancies>> GetUnsentAsync(NotificationChannel channel, CancellationToken ct);

    Task MarkAsSentAsync(
        NotificationChannel channel, long tenantId, IReadOnlyList<long> vacancyIds, CancellationToken ct);

    /// <summary>
    /// For a user without Telegram: what was sent by email will not be sent to Telegram when it is turned on.
    /// </summary>
    Task SkipTelegramForSentByEmailAsync(long tenantId, CancellationToken ct);
}

/// <summary>Vacancies to send to one user; never empty.</summary>
public sealed record UnsentVacancies(long TenantId, string Email, IReadOnlyList<SuitableVacancy> Vacancies);

/// <summary>A vacancy that suits the user, with everything the messages show about it.</summary>
public sealed record SuitableVacancy(
    long Id,
    string Title,
    string? Company,
    string? Location,
    string? Salary,
    Uri Url,
    int Points,
    IReadOnlyList<ScoreReason> Reasons,
    IReadOnlyList<RequirementCheck> Requirements);
