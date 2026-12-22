using System.Diagnostics.CodeAnalysis;
using Mailgunner.Internal;

namespace Mailgunner;

/// <summary>
/// An event webhook that Mailgun posted to your endpoint. Parsing proves nothing about the sender: pass
/// <see cref="Signature"/> to <see cref="MailgunWebhookSignature"/> before acting on <see cref="Event"/>.
/// </summary>
public sealed class MailgunWebhook
{
    internal MailgunWebhook(MailgunWebhookSignatureFields signature, LogEvent logEvent)
    {
        Signature = signature;
        Event = logEvent;
    }

    /// <summary>
    /// Gets the signature fields. Never null: when the body had none, its members are, and
    /// <see cref="MailgunWebhookSignature"/> then reports the webhook as not authentic. The signature does not
    /// cover the event: see the replay notes of <see cref="MailgunWebhookSignature"/>.
    /// </summary>
    public MailgunWebhookSignatureFields Signature { get; }

    /// <summary>Gets the event. It has the same shape as an event read from <see cref="IMailgunLogs"/>.</summary>
    public LogEvent Event { get; }

    /// <summary>
    /// Reads a webhook request body, or a single event kept from earlier (<see cref="LogEvent.Json"/>).
    /// An unexpected value in an optional field leaves that member null instead of failing the event.
    /// </summary>
    /// <param name="json">The JSON text (untrusted input).</param>
    /// <param name="webhook">The webhook, when the method returns <see langword="true"/>.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not valid JSON or holds no event with a name and an id.
    /// </returns>
    public static bool TryParse(string? json, [NotNullWhen(true)] out MailgunWebhook? webhook)
    {
        webhook = WebhookEventReader.Read(json);
        return webhook is not null;
    }
}

/// <summary>The signature fields of a webhook, for <see cref="MailgunWebhookSignature"/>.</summary>
public sealed class MailgunWebhookSignatureFields
{
    /// <summary>Gets the signed timestamp, Unix seconds.</summary>
    public string? Timestamp { get; init; }

    /// <summary>Gets the signed token.</summary>
    public string? Token { get; init; }

    /// <summary>Gets the signature.</summary>
    public string? Signature { get; init; }

    /// <summary>Gets the signature made with the primary account's key; only for a subaccount's events.</summary>
    public string? ParentSignature { get; init; }
}
