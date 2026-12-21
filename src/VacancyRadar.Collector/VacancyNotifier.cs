using Microsoft.Extensions.Options;
using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Collector;

/// <summary>The result of one notification run.</summary>
public sealed record NotificationSummary(int Emails, int Vacancies, int Failed);

/// <summary>
/// One notification run: sends each user one email with all suitable vacancies that were not sent yet.
/// It runs inside the collector for now and becomes a service of its own in stage 3.
/// </summary>
public sealed class VacancyNotifier(
    INotificationRepository notifications,
    IEmailSender sender,
    IOptionsSnapshot<MatchingOptions> options,
    TimeProvider clock,
    ILogger<VacancyNotifier> logger)
{
    public async Task<NotificationSummary> RunAsync(CancellationToken ct)
    {
        var publishedSince = clock.GetUtcNow().AddDays(-options.Value.MaxVacancyAgeDays);
        int emails = 0, vacancies = 0, failed = 0;

        foreach (var unsent in await notifications.GetUnsentAsync(publishedSince, ct))
        {
            try
            {
                await sender.SendAsync(VacancyEmail.Create(unsent), ct);

                // Marked only after sending: an error in between repeats the email, the other order would lose it.
                // The email is already out, so a shutdown must not interrupt this step.
                await notifications.MarkAsSentAsync(
                    unsent.TenantId, unsent.Vacancies.Select(v => v.Id).ToArray(), CancellationToken.None);

                emails++;
                vacancies += unsent.Vacancies.Count;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // The user is named by id: logs never contain email addresses.
                failed++;
                logger.LogError(
                    ex, "Email for user {TenantId} failed; its {Vacancies} vacancies are sent with the next run",
                    unsent.TenantId, unsent.Vacancies.Count);
            }
        }

        logger.LogInformation(
            "Notification run finished: {Emails} emails with {Vacancies} vacancies sent, {Failed} failed",
            emails, vacancies, failed);
        return new NotificationSummary(emails, vacancies, failed);
    }
}
