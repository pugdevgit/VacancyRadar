using System.Text.Json;

namespace VacancyRadar.Infrastructure.Messaging;

/// <summary>The JSON format of messages, the same for sending and receiving.</summary>
internal static class MessageJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        // Without this, a message without an id would be read as a message with the id 0.
        RespectRequiredConstructorParameters = true,
    };
}
