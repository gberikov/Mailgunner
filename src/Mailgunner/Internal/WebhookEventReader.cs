using System.Text.Json;

namespace Mailgunner.Internal;

/// <summary>Reads incoming webhook bodies: the signature envelope around one event.</summary>
internal static class WebhookEventReader
{
    /// <summary>Reads a webhook body or a bare event.</summary>
    /// <param name="json">The JSON text (untrusted input).</param>
    /// <returns>The webhook, or <see langword="null"/> when the text is not one.</returns>
    public static MailgunWebhook? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json!);
            return Read(document.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            // Besides malformed JSON: a lone surrogate, raw (ArgumentException) or as a \u escape
            // (InvalidOperationException), which cannot become a string.
            return null;
        }
    }

    private static MailgunWebhook? Read(JsonElement root)
    {
        // With "event-data" it is a webhook, whatever the value; without it, a bare event, which has no signature.
        JsonElement? signature = null;
        var data = root;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("event-data", out var inner))
        {
            data = inner;
            signature = LogEventReader.Get(root, "signature");
        }

        if (LogEventReader.Read(data) is not { } logEvent)
        {
            return null;
        }

        return new MailgunWebhook(
            new MailgunWebhookSignatureFields
            {
                Timestamp = LogEventReader.Text(signature, "timestamp"),
                Token = LogEventReader.Text(signature, "token"),
                Signature = LogEventReader.Text(signature, "signature"),
                ParentSignature = LogEventReader.Text(signature, "parent-signature"),
            },
            logEvent);
    }
}
