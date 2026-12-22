using System.Text.Json.Serialization;

namespace Mailgunner.Internal;

/// <summary>The wire shape of a template.</summary>
internal sealed class TemplateDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("createdBy")]
    public string? CreatedBy { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("version")]
    public TemplateVersionDto? Version { get; set; }

    [JsonPropertyName("versions")]
    public List<TemplateVersionDto>? Versions { get; set; }
}

/// <summary>The wire shape of a template version.</summary>
internal sealed class TemplateVersionDto
{
    [JsonPropertyName("tag")]
    public string? Tag { get; set; }

    [JsonPropertyName("template")]
    public string? Template { get; set; }

    [JsonPropertyName("comment")]
    public string? Comment { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("headers")]
    public Dictionary<string, string>? Headers { get; set; }
}

/// <summary>A response that wraps one template; a list of versions adds <c>paging</c>.</summary>
internal sealed class TemplateEnvelopeDto
{
    [JsonPropertyName("template")]
    public TemplateDto? Template { get; set; }

    [JsonPropertyName("paging")]
    public PagingDto? Paging { get; set; }
}

/// <summary>The response to copying a version.</summary>
internal sealed class TemplateVersionEnvelopeDto
{
    [JsonPropertyName("version")]
    public TemplateVersionDto? Version { get; set; }
}

/// <summary>The JSON body of a template copy.</summary>
internal sealed class TemplateCopyRequestDto
{
    [JsonPropertyName("requests")]
    public List<TemplateCopyTargetDto>? Requests { get; set; }

    [JsonPropertyName("source_versions")]
    public List<string>? SourceVersions { get; set; }
}

/// <summary>The response to a template copy.</summary>
internal sealed class TemplateCopyResponseDto
{
    [JsonPropertyName("failed_copies")]
    public List<TemplateCopyTargetDto>? FailedCopies { get; set; }
}

/// <summary>The wire shape of a copy target.</summary>
internal sealed class TemplateCopyTargetDto
{
    [JsonPropertyName("account_id")]
    public string? AccountId { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("domain")]
    public string? Domain { get; set; }
}

/// <summary>Source-generated JSON metadata for template management (trim/AOT-safe).</summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PageDto<TemplateDto>))]
[JsonSerializable(typeof(TemplateEnvelopeDto))]
[JsonSerializable(typeof(TemplateVersionEnvelopeDto))]
[JsonSerializable(typeof(TemplateCopyRequestDto))]
[JsonSerializable(typeof(TemplateCopyResponseDto))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class TemplateJsonContext : JsonSerializerContext
{
}
