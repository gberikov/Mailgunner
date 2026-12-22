using System.Text.Json.Serialization;

namespace Mailgunner.Internal;

/// <summary>The wire shape of a stored message.</summary>
internal sealed class StoredMessageDto
{
    [JsonPropertyName("From")]
    public string? From { get; set; }

    [JsonPropertyName("To")]
    public string? To { get; set; }

    [JsonPropertyName("Subject")]
    public string? Subject { get; set; }

    [JsonPropertyName("Message-Id")]
    public string? MessageId { get; set; }

    [JsonPropertyName("sender")]
    public string? Sender { get; set; }

    [JsonPropertyName("recipients")]
    public string? Recipients { get; set; }

    [JsonPropertyName("body-plain")]
    public string? BodyPlain { get; set; }

    [JsonPropertyName("body-html")]
    public string? BodyHtml { get; set; }

    [JsonPropertyName("stripped-text")]
    public string? StrippedText { get; set; }

    [JsonPropertyName("stripped-html")]
    public string? StrippedHtml { get; set; }

    [JsonPropertyName("stripped-signature")]
    public string? StrippedSignature { get; set; }

    [JsonPropertyName("X-Mailgun-Template-Name")]
    public string? TemplateName { get; set; }

    [JsonPropertyName("X-Mailgun-Template-Variables")]
    public string? TemplateVariables { get; set; }

    /// <summary>Gets or sets the headers as name/value pairs, each a two-element array.</summary>
    [JsonPropertyName("message-headers")]
    public List<List<string>>? Headers { get; set; }
}

/// <summary>The wire shape of the sending-queues response.</summary>
internal sealed class SendingQueuesDto
{
    [JsonPropertyName("regular")]
    public SendingQueueDto? Regular { get; set; }

    [JsonPropertyName("scheduled")]
    public SendingQueueDto? Scheduled { get; set; }
}

/// <summary>The wire shape of one sending queue.</summary>
internal sealed class SendingQueueDto
{
    [JsonPropertyName("is_disabled")]
    public bool IsDisabled { get; set; }

    [JsonPropertyName("disabled")]
    public SendingQueueDisabledDto? Disabled { get; set; }
}

/// <summary>The wire shape of the reason a queue is disabled.</summary>
internal sealed class SendingQueueDisabledDto
{
    [JsonPropertyName("until")]
    public string? Until { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}

/// <summary>Source-generated JSON metadata for the message responses (trim/AOT-safe).</summary>
[JsonSerializable(typeof(StoredMessageDto))]
[JsonSerializable(typeof(SendingQueuesDto))]
internal sealed partial class MessageJsonContext : JsonSerializerContext
{
}
