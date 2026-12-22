using System.Text.Json;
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
    public List<JsonElement>? Items { get; set; }

    [JsonPropertyName("pagination")]
    public LogsResponsePaginationDto? Pagination { get; set; }
}

/// <summary>The paging part of a logs response.</summary>
internal sealed class LogsResponsePaginationDto
{
    [JsonPropertyName("next")]
    public string? Next { get; set; }
}

/// <summary>Source-generated JSON metadata for the logs request and response (trim/AOT-safe).</summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(LogsRequestDto))]
[JsonSerializable(typeof(LogsResponseDto))]
internal sealed partial class LogJsonContext : JsonSerializerContext
{
}
