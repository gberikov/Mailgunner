# Webhooks
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

## Domain webhooks

`client.Webhooks` manages the callback URLs Mailgun invokes for each delivery event of the domain
(Mailgun's v3 domain-webhook endpoints). A registration is keyed by one `WebhookEventType` (`Accepted`,
`Delivered`, `Opened`, `Clicked`, `Unsubscribed`, `Complained`, `PermanentFail`, `TemporaryFail`) and
carries up to three absolute `http(s)` URLs:

```csharp
await client.Webhooks.CreateAsync(WebhookEventType.Delivered, new[] { "https://app.example.com/hooks/mailgun" }, ct);
await client.Webhooks.CreateAsync(new[] { WebhookEventType.Complained, WebhookEventType.Unsubscribed }, "https://app.example.com/hooks/mailgun", ct);
IReadOnlyList<WebhookRegistration> all = await client.Webhooks.ListAsync(ct);
WebhookRegistration one = await client.Webhooks.GetAsync(WebhookEventType.Delivered, ct); // 404 → MailgunnerException
await client.Webhooks.UpdateAsync(WebhookEventType.Delivered, new[] { "https://app.example.com/hooks/v2" }, ct);
await client.Webhooks.DeleteAsync(WebhookEventType.Delivered, ct);
```

The multi-event overload issues one create per distinct event type, in order, and is fail-fast with no
rollback. A URL that is not an absolute `http`/`https` URL is rejected with `ArgumentException` before any
request.

List results preserve future event types as `WebhookEventType.Unknown`, with the exact wire name
in `WebhookRegistration.EventToken` and the same typed `Urls` collection. Known types retain their
enum values. The `Unknown` sentinel is response-only and cannot be passed to management methods.
Event types that Mailgun reports as `null` have no webhook and are left out of the list.
Missing response envelopes or invalid URL lists throw `MailgunnerException`; create/update also
accept a non-blank message-only acknowledgement, using the submitted URLs in the result.

## Webhook signature verification

Mailgun signs each event webhook (bounces, complaints, unsubscribes) so consumers can confirm it
genuinely came from Mailgun before acting on it. Acting on a forged event would corrupt your
suppression state and reputation handling, so verify first. `MailgunWebhookSignature.Verify` is a
pure, network-free primitive — no client, no dependency injection, no state:

```csharp
using Mailgunner;

// Supply YOUR webhook signing key from configuration — the webhook signing key, not the
// sending key, and never hard-coded.
bool authentic = MailgunWebhookSignature.Verify(
    signingKey: configuration["Mailgun:WebhookSigningKey"]!,
    timestamp:  timestamp,
    token:      token,
    signature:  signature,
    maxAge:     TimeSpan.FromMinutes(5)); // reject stale and future timestamps
```

A complete ASP.NET Core endpoint. Mailgun posts JSON with the signed fields under `signature` and the
event under `event-data`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using Mailgunner;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapPost("/hooks/mailgun", (MailgunWebhook hook, IConfiguration configuration) =>
{
    // Missing fields are null here; Verify returns false for them.
    if (!MailgunWebhookSignature.Verify(
            configuration["Mailgun:WebhookSigningKey"]!,
            hook.Signature?.Timestamp, hook.Signature?.Token, hook.Signature?.Signature,
            TimeSpan.FromMinutes(5)))
    {
        return Results.Unauthorized(); // forged, tampered or stale — do not touch suppression state
    }

    string? eventName = hook.EventData.GetProperty("event").GetString(); // "delivered", "complained", …
    string? recipient = hook.EventData.GetProperty("recipient").GetString();
    // Update your own records for the recipient here. Do not log the address: it is personal data.
    app.Logger.LogInformation("Mailgun event {Event}", eventName);
    return Results.Ok();
});

app.Run();

record MailgunWebhook(
    [property: JsonPropertyName("signature")] SignatureFields? Signature,
    [property: JsonPropertyName("event-data")] JsonElement EventData);

record SignatureFields(string? Timestamp, string? Token, string? Signature);
```

- The signature is validated as the **HMAC-SHA256** of `timestamp + token`, keyed by your signing
  key and rendered as lowercase hexadecimal. The comparison is **constant-time** — it never
  short-circuits on the first differing character, so timing reveals nothing about how many leading
  characters matched.
- Only the **signing key** is a precondition: a `null`, empty, or whitespace `signingKey` throws
  `ArgumentException` (a configuration error). Every malformed or missing webhook-supplied field — a
  `null` timestamp/token, or a `null`, empty, wrong-length, or non-hexadecimal signature — returns
  `false` rather than throwing.
- **Replay protection needs `maxAge`.** The overload without it answers only "was this signed with the
  signing key?". Rejecting tokens you have already seen is a useful second layer, and remains yours, but
  it does **not** work alone: Mailgun signs `timestamp + token` with no separator, so an attacker can
  move a digit from one field to the other and get a "new" token under the same valid signature. The
  altered timestamp is then far from the current time, which is what `maxAge` catches. Remember tokens
  for at least twice `maxAge`.
- Mailgun warns that webhook delivery can be delayed; raise `maxAge` if genuine events are rejected.
- **Subaccounts.** For a subaccount's domain the `signature` object also carries `parent-signature`,
  computed with the primary account's signing key. To verify every subaccount with that one key, pass
  `parent-signature` as `signature`.

