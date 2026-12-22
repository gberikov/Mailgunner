using System.Globalization;
using System.Text.Json;

namespace Mailgunner.Internal;

/// <summary>
/// Reads one Mailgun event, from the logs or a webhook. Field by field rather than through a DTO: with a DTO
/// one optional field of an unexpected type would lose the whole event, and the sender will not send it
/// differently.
/// </summary>
internal static class LogEventReader
{
    private const long UnixEpochTicks = 621_355_968_000_000_000;

    /// <summary>Reads one event.</summary>
    /// <param name="data">The event object.</param>
    /// <returns>The event, or <see langword="null"/> when it has no name or id.</returns>
    /// <exception cref="InvalidOperationException">A text contains an escaped lone surrogate.</exception>
    public static LogEvent? Read(JsonElement data)
    {
        var id = Get(data, "id") is { ValueKind: JsonValueKind.String } idText ? idText.GetString() : null;
        var name = Get(data, "event") is { ValueKind: JsonValueKind.String } nameText ? nameText.GetString() : null;
        return string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name) ? null : Project(data, id!, name!);
    }

    private static LogEvent Project(JsonElement data, string id, string name)
    {
        var headers = Get(Get(data, "message"), "headers");
        var storage = Get(data, "storage");
        var geolocation = Get(data, "geolocation");
        return new LogEvent
        {
            Id = id,
            Event = name,
            Timestamp = Time(data),
            Domain = Text(Get(data, "domain"), "name"),
            Recipient = Text(data, "recipient"),
            RecipientProvider = Text(data, "recipient-provider"),
            MessageId = Text(headers, "message-id"),
            From = Text(headers, "from"),
            To = Text(headers, "to"),
            Subject = Text(headers, "subject"),
            Tags = Texts(data, "tags"),
            UserVariables = Variables(Get(data, "user-variables")),
            TemplateName = Text(Get(data, "template"), "name"),
            Severity = Text(data, "severity"),
            Reason = Text(data, "reason") ?? Text(Get(data, "reject"), "reason"),
            DeliveryStatus = Get(data, "delivery-status") is { ValueKind: JsonValueKind.Object } delivery
                ? ReadDelivery(delivery)
                : null,
            StorageKey = Text(storage, "key"),
            StorageUrls = Texts(storage, "url"),
            Url = Text(data, "url"),
            Ip = Text(data, "ip"),
            Country = Text(geolocation, "country"),
            Region = Text(geolocation, "region"),
            City = Text(geolocation, "city"),
            Client = Get(data, "client-info") is { ValueKind: JsonValueKind.Object } client
                ? ReadClient(client)
                : null,
            Json = data.GetRawText(),
        };
    }

    private static LogDeliveryStatus ReadDelivery(JsonElement delivery) => new()
    {
        Code = Number(delivery, "code"),
        EnhancedCode = Text(delivery, "enhanced-code"),
        Message = Text(delivery, "message"),
        Description = Text(delivery, "description"),
        BounceType = Text(delivery, "bounce-type"),
        AttemptNumber = Number(delivery, "attempt-no"),
        RetrySeconds = Number(delivery, "retry-seconds"),
        MxHost = Text(delivery, "mx-host"),
    };

    private static LogClient ReadClient(JsonElement client) => new()
    {
        Name = Text(client, "client-name"),
        Type = Text(client, "client-type"),
        OperatingSystem = Text(client, "client-os"),
        DeviceType = Text(client, "device-type"),
        UserAgent = Text(client, "user-agent"),
        Bot = Text(client, "bot"),
    };

    /// <summary>The variables: an object in a webhook, the text of that object in the logs.</summary>
    private static Dictionary<string, string> Variables(JsonElement? variables)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (variables is { ValueKind: JsonValueKind.String } text)
        {
            try
            {
                using var document = JsonDocument.Parse(text.GetString()!);
                return Variables(document.RootElement.ValueKind == JsonValueKind.Object ? document.RootElement : null);
            }
            catch (JsonException)
            {
                return result;
            }
        }

        if (variables is { ValueKind: JsonValueKind.Object } map)
        {
            foreach (var property in map.EnumerateObject())
            {
                result[property.Name] = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString()!
                    : property.Value.GetRawText();
            }
        }

        return result;
    }
    /// <summary>The event time: Unix seconds with a fraction in a webhook, a date text in the logs.</summary>
    private static DateTimeOffset? Time(JsonElement data)
    {
        if (Text(data, "timestamp") is not { } unix)
        {
            return SuppressionTime.Parse(Text(data, "@timestamp"));
        }

        if (!decimal.TryParse(unix, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            || seconds < 0
            || seconds > (DateTimeOffset.MaxValue.Ticks - UnixEpochTicks) / TimeSpan.TicksPerSecond)
        {
            return null;
        }

        return new DateTimeOffset(UnixEpochTicks + (long)(seconds * TimeSpan.TicksPerSecond), TimeSpan.Zero);
    }
    private static int? Number(JsonElement parent, string name) =>
        int.TryParse(Text(parent, name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;

    /// <summary>A string or a number as text; null for anything else.</summary>
    internal static string? Text(JsonElement? parent, string name) => Get(parent, name) is { } value ? Text(value) : null;

    private static string? Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        _ => null,
    };

    /// <summary>The texts of an array, or the one text given in its place.</summary>
    private static string[] Texts(JsonElement? parent, string name)
    {
        if (Get(parent, name) is not { } value)
        {
            return Array.Empty<string>();
        }

        var items = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Select(Text) : new[] { Text(value) };
        return items.OfType<string>().ToArray();
    }

    internal static JsonElement? Get(JsonElement? parent, string name) =>
        parent is { ValueKind: JsonValueKind.Object } value
        && value.TryGetProperty(name, out var property)
        && property.ValueKind != JsonValueKind.Null
            ? property
            : null;
}
