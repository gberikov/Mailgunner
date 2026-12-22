namespace Mailgunner;

/// <summary>A message Mailgun stored, returned by <see cref="IMailgunMessages.GetStoredAsync"/>.</summary>
public sealed class StoredMessage
{
    /// <summary>Gets the full <c>From</c> header.</summary>
    public string? From { get; init; }

    /// <summary>Gets the full <c>To</c> header.</summary>
    public string? To { get; init; }

    /// <summary>Gets the subject.</summary>
    public string? Subject { get; init; }

    /// <summary>Gets the <c>Message-Id</c> header, angle brackets included.</summary>
    public string? MessageId { get; init; }

    /// <summary>Gets the sender's bare address.</summary>
    public string? Sender { get; init; }

    /// <summary>Gets the recipients' bare addresses, comma-separated as Mailgun returns them.</summary>
    public string? Recipients { get; init; }

    /// <summary>Gets the plain-text body.</summary>
    public string? BodyPlain { get; init; }

    /// <summary>Gets the HTML body.</summary>
    public string? BodyHtml { get; init; }

    /// <summary>Gets the plain-text body without quoted parts and signature.</summary>
    public string? StrippedText { get; init; }

    /// <summary>Gets the HTML body without quoted parts.</summary>
    public string? StrippedHtml { get; init; }

    /// <summary>Gets the signature block stripped from the plain-text body.</summary>
    public string? StrippedSignature { get; init; }

    /// <summary>Gets the name of the stored template the message was rendered from, if any.</summary>
    public string? TemplateName { get; init; }

    /// <summary>Gets the template variables as a JSON object, if any.</summary>
    public string? TemplateVariables { get; init; }

    /// <summary>Gets every MIME header in order. A name can occur more than once.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; }
        = Array.Empty<KeyValuePair<string, string>>();
}
