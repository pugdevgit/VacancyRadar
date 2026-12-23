using System.Runtime.CompilerServices;
using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Infrastructure.Email;

/// <summary>The email channel: all vacancies of a user in one email.</summary>
public sealed class EmailNotificationSender(IEmailSender sender) : INotificationSender
{
    public NotificationChannel Channel => NotificationChannel.Email;

    public bool CanReach(string email) => true;

    public async IAsyncEnumerable<IReadOnlyList<long>> SendAsync(
        UnsentVacancies unsent, [EnumeratorCancellation] CancellationToken ct)
    {
        await sender.SendAsync(VacancyEmail.Create(unsent), ct);
        yield return unsent.Vacancies.Select(v => v.Id).ToArray();
    }
}
