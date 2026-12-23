using System.Globalization;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using VacancyRadar.Core.Notifications;

namespace VacancyRadar.Infrastructure.Telegram;

/// <summary>The Telegram channel: calls <c>sendMessage</c> of the Bot API.</summary>
public sealed class TelegramSender(HttpClient httpClient, IOptions<TelegramOptions> options) : INotificationSender
{
    /// <summary>Telegram asks for no more than one message per second in a chat.</summary>
    private static readonly TimeSpan PauseBetweenMessages = TimeSpan.FromSeconds(1);

    public NotificationChannel Channel => NotificationChannel.Telegram;

    /// <summary>There is one chat, and it belongs to one user. Case does not matter, like in the database.</summary>
    public bool CanReach(string email) => string.Equals(email, options.Value.UserEmail, StringComparison.OrdinalIgnoreCase);

    public async IAsyncEnumerable<IReadOnlyList<long>> SendAsync(
        UnsentVacancies unsent, [EnumeratorCancellation] CancellationToken ct)
    {
        var messages = VacancyTelegram.Create(unsent);
        for (var i = 0; i < messages.Count; i++)
        {
            if (i > 0)
            {
                await Task.Delay(PauseBetweenMessages, ct);
            }

            await SendMessageAsync(messages[i].Html, ct);
            yield return messages[i].VacancyIds;
        }
    }

    private async Task SendMessageAsync(string html, CancellationToken ct)
    {
        var settings = options.Value;
        var request = new Request(
            long.Parse(settings.ChatId!, CultureInfo.InvariantCulture), html, "HTML", new LinkPreview(IsDisabled: true));

        string problem;
        try
        {
            using var response = await httpClient.PostAsJsonAsync(
                new Uri(settings.ApiUrl, $"/bot{settings.BotToken}/sendMessage"), request, ct);
            var answer = await ReadAnswerAsync(response, ct);
            if (response.IsSuccessStatusCode && answer?.Ok == true)
            {
                return;
            }

            problem = $"status {(int)response.StatusCode}, {answer?.Description ?? "no description"}";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The token is part of the address, so the original error is not passed on.
            problem = ex is HttpRequestException { HttpRequestError: var reason } ? $"{nameof(HttpRequestException)}, {reason}" : ex.GetType().Name;
        }

        throw new TelegramSendingException($"Telegram message was not sent: {problem}.");
    }

    private static async Task<Answer?> ReadAnswerAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<Answer>(ct);
        }
        catch (JsonException)
        {
            // Not from Telegram itself, for example the error page of a proxy.
            return null;
        }
    }

    private sealed record Request(
        [property: JsonPropertyName("chat_id")] long ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("parse_mode")] string ParseMode,
        [property: JsonPropertyName("link_preview_options")] LinkPreview LinkPreview);

    private sealed record LinkPreview([property: JsonPropertyName("is_disabled")] bool IsDisabled);

    private sealed record Answer(bool Ok, string? Description);
}

/// <summary>The message was not sent. The text goes to the logs, so it must not contain the token.</summary>
public sealed class TelegramSendingException(string message) : Exception(message);
