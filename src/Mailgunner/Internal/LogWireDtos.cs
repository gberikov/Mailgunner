using System.Text.Json.Serialization;

namespace Mailgunner.Internal;

/// <summary>The JSON body of a logs request. Null members are omitted.</summary>
internal sealed class LogsRequestDto
{
    [JsonPropertyName("start")]
    public string? Start { get; set; }

    [JsonPropertyName("end")]
    public string? End { get; set; }

    [JsonPropertyName("events")]
    public List<string>? Events { get; set; }

    [JsonPropertyName("filter")]
    public LogFilterGroupDto? Filter { get; set; }

    [JsonPropertyName("pagination")]
    public LogsRequestPaginationDto Pagination { get; set; } = new();
}

/// <summary>The wire filter: every condition must hold.</summary>
internal sealed class LogFilterGroupDto
{
    [JsonPropertyName("AND")]
    public List<LogFilterDto> And { get; set; } = new();
}

/// <summary>One wire filter condition.</summary>
internal sealed class LogFilterDto
{
    [JsonPropertyName("attribute")]
    public string? Attribute { get; set; }

    [JsonPropertyName("comparator")]
    public string? Comparator { get; set; }

    [JsonPropertyName("values")]
    public List<LogFilterValueDto>? Values { get; set; }
}

/// <summary>One wire filter value; Mailgun requires a label too.</summary>
internal sealed class LogFilterValueDto
{
    [JsonPropertyName("label")]
    public string? Label { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }
}

/// <summary>The paging part of a logs request.</summary>
internal sealed class LogsRequestPaginationDto
{
    [JsonPropertyName("sort")]
    public string? Sort { get; set; }

    [JsonPropertyName("token")]
    public string? Token { get; set; }

    [JsonPropertyName("limit")]
    public int? Limit { get; set; }
}

/// <summary>The wire shape of a logs response.</summary>
internal sealed class LogsResponseDto
{
    [JsonPropertyName("items")]
    public List<LogEventDto>? Items { get; set; }

    [JsonPropertyName("pagination")]
    public LogsResponsePaginationDto? Pagination { get; set; }
}

/// <summary>The paging part of a logs response.</summary>
internal sealed class LogsResponsePaginationDto
{
    [JsonPropertyName("next")]
    public string? Next { get; set; }
}

/// <summary>The wire shape of one log event.</summary>
internal sealed class LogEventDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("event")]
    public string? Event { get; set; }

    [JsonPropertyName("@timestamp")]
    public string? Timestamp { get; set; }

    [JsonPropertyName("domain")]
    public LogNameDto? Domain { get; set; }

    [JsonPropertyName("recipient")]
    public string? Recipient { get; set; }

    [JsonPropertyName("recipient-provider")]
    public string? RecipientProvider { get; set; }

    [JsonPropertyName("message")]
    public LogMessageDto? Message { get; set; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }

    [JsonPropertyName("user-variables")]
    public string? UserVariables { get; set; }

    [JsonPropertyName("template")]
    public LogNameDto? Template { get; set; }

    [JsonPropertyName("severity")]
    public string? Severity { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("delivery-status")]
    public LogDeliveryStatusDto? DeliveryStatus { get; set; }

    [JsonPropertyName("storage")]
    public LogStorageDto? Storage { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("ip")]
    public string? Ip { get; set; }

    [JsonPropertyName("geolocation")]
    public LogGeolocationDto? Geolocation { get; set; }

    [JsonPropertyName("client-info")]
    public LogClientDto? Client { get; set; }
}

/// <summary>A wire object of which only the name is used.</summary>
internal sealed class LogNameDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

/// <summary>The message part of a log event.</summary>
internal sealed class LogMessageDto
{
    [JsonPropertyName("headers")]
    public LogMessageHeadersDto? Headers { get; set; }
}

/// <summary>The message headers of a log event.</summary>
internal sealed class LogMessageHeadersDto
{
    [JsonPropertyName("message-id")]
    public string? MessageId { get; set; }

    [JsonPropertyName("from")]
    public string? From { get; set; }

    [JsonPropertyName("to")]
    public string? To { get; set; }

    [JsonPropertyName("subject")]
    public string? Subject { get; set; }
}

/// <summary>The delivery status of a log event.</summary>
internal sealed class LogDeliveryStatusDto
{
    [JsonPropertyName("code")]
    public int? Code { get; set; }

    [JsonPropertyName("enhanced-code")]
    public string? EnhancedCode { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("bounce-type")]
    public string? BounceType { get; set; }

    [JsonPropertyName("attempt-no")]
    public int? AttemptNumber { get; set; }

    [JsonPropertyName("retry-seconds")]
    public int? RetrySeconds { get; set; }

    [JsonPropertyName("mx-host")]
    public string? MxHost { get; set; }
}

/// <summary>The storage part of a log event.</summary>
internal sealed class LogStorageDto
{
    [JsonPropertyName("key")]
    public string? Key { get; set; }

    [JsonPropertyName("url")]
    public List<string>? Url { get; set; }
}

/// <summary>The location of an open or a click.</summary>
internal sealed class LogGeolocationDto
{
    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("region")]
    public string? Region { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }
}

/// <summary>The program behind an open or a click.</summary>
internal sealed class LogClientDto
{
    [JsonPropertyName("client-name")]
    public string? Name { get; set; }

    [JsonPropertyName("client-type")]
    public string? Type { get; set; }

    [JsonPropertyName("client-os")]
    public string? OperatingSystem { get; set; }

    [JsonPropertyName("device-type")]
    public string? DeviceType { get; set; }

    [JsonPropertyName("user-agent")]
    public string? UserAgent { get; set; }

    [JsonPropertyName("bot")]
    public string? Bot { get; set; }
}

/// <summary>Source-generated JSON metadata for the logs request and response (trim/AOT-safe).</summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LogsRequestDto))]
[JsonSerializable(typeof(LogsResponseDto))]
internal sealed partial class LogJsonContext : JsonSerializerContext
{
}
