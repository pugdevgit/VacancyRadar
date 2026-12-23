using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Notifier;

/// <summary>The result of one notification run, all channels together.</summary>
public sealed record NotificationSummary(int Messages, int Vacancies, int Failed);

/// <summary>
/// One notification run: sends each user all suitable vacancies that were not sent yet, through every channel that is on.
/// The channels do not depend on each other: each has its own mark in the database.
/// </summary>
public sealed class VacancyNotifier(
    INotificationRepository notifications,
    IEnumerable<INotificationSender> senders,
    ILogger<VacancyNotifier> logger)
{
    private readonly INotificationSender[] _senders = senders.ToArray();

    private bool HasTelegram(string email) =>
        _senders.Any(sender => sender.Channel == NotificationChannel.Telegram && sender.CanReach(email));

    public async Task<NotificationSummary> RunAsync(CancellationToken ct)
    {
        var total = new NotificationSummary(0, 0, 0);
        foreach (var sender in _senders)
        {
            var result = await RunChannelAsync(sender, ct);
            total = new NotificationSummary(
                total.Messages + result.Messages, total.Vacancies + result.Vacancies, total.Failed + result.Failed);
        }

        return total;
    }

    private async Task<NotificationSummary> RunChannelAsync(INotificationSender sender, CancellationToken ct)
    {
        int messages = 0, vacancies = 0, failed = 0;

        foreach (var unsent in await notifications.GetUnsentAsync(sender.Channel, ct))
        {
            if (!sender.CanReach(unsent.Email))
            {
                continue;
            }

            try
            {
                await foreach (var sentIds in sender.SendAsync(unsent, ct))
                {
                    // Marked only after sending: an error in between repeats the message, the other order would lose it.
                    // The message is already out, so a shutdown must not interrupt these steps.
                    await notifications.MarkAsSentAsync(sender.Channel, unsent.TenantId, sentIds, CancellationToken.None);
                    if (!HasTelegram(unsent.Email))
                    {
                        await notifications.SkipTelegramForSentByEmailAsync(unsent.TenantId, CancellationToken.None);
                    }

                    messages++;
                    vacancies += sentIds.Count;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // The user is named by id: logs never contain email addresses.
                failed++;
                logger.LogError(
                    ex, "{Channel} for user {TenantId} failed; what was not sent is sent with the next run",
                    sender.Channel, unsent.TenantId);
            }
        }

        logger.LogInformation(
            "{Channel} run finished: {Messages} messages with {Vacancies} vacancies sent, {Failed} failed",
            sender.Channel, messages, vacancies, failed);
        return new NotificationSummary(messages, vacancies, failed);
    }
}
