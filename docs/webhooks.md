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

### Registering at application start

`EnsureAsync` registers what is missing and changes nothing when all is in place, so it can run at every
start. It adds the URL without sending the others back, so several applications or instances can register at
the same time. It returns the event types it had to add:

```csharp
IReadOnlyList<WebhookEventType> added = await client.Webhooks.EnsureAsync(
    "https://app.example.com/hooks/mailgun",
    new[] { WebhookEventType.Delivered, WebhookEventType.PermanentFail, WebhookEventType.Complained }, ct);
```

A URL with other credentials or another query is another URL: after a change remove the old one yourself, or
Mailgun calls both. An event type that already has three other URLs, Mailgun's limit, throws `InvalidOperationException` before
any change. Webhooks belong to a domain: with several domains, call it on each
[named client](https://github.com/gberikov/Mailgunner/blob/master/docs/named-clients.md). It needs an API key
that may manage webhooks; a Domain Sending Key is not enough.

## Receiving webhooks in ASP.NET Core

The separate `Mailgunner.AspNetCore` package has a ready endpoint. It reads the body, verifies the signature,
and calls your code only for a genuine event:

```bash
dotnet add package Mailgunner.AspNetCore
```

```csharp
using Mailgunner;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapMailgunWebhook("/hooks/mailgun", builder.Configuration["Mailgun:WebhookSigningKey"]!, async (hook, context, ct) =>
{
    // Services: context.RequestServices. Do not log hook.Event.Recipient: it is personal data.
    app.Logger.LogInformation("Mailgun event {Event}", hook.Event.Event);
    await Task.CompletedTask;
});

app.Run();
```

| Answer | When | What Mailgun does |
|---|---|---|
| `200` | Your handler finished. | Nothing more. |
| `401` | The signature is wrong, missing, or older than `maxAge`. | Repeats, except `delivered`. |
| `406` | The body is not an event. | Does not repeat. |
| `500` | Your handler threw an exception. | Repeats, except `delivered`. |

- **Repeats** go on for about 8 hours, but Mailgun does not repeat
  [delivery notifications](https://documentation.mailgun.com/docs/mailgun/user-manual/webhooks/webhook-retries).
  A `delivered` event your application missed, or any event after those 8 hours, is only in
  [the logs](https://github.com/gberikov/Mailgunner/blob/master/docs/logs.md); read the period of the outage
  there and pass the events to the same code.
- **The same event can arrive twice.** Mailgun's event ids are
  [unique only within a day](https://documentation.mailgun.com/docs/mailgun/user-manual/events/event-structure):
  recognize a repeat by `Event.Id` together with `Event.Timestamp`, not by the id alone.
- **Replay.** The signature covers the timestamp and the token, not the event. Whoever captures one request can
  send another event under its signature until `maxAge` passes, and a check of the event id does not stop that.
  If it matters to you, store `hook.Signature.Token` together with your changes, and return at once for a token
  you already have. Store it only after the work succeeded, or a repeat after a failure would be ignored. Keep
  tokens for twice `maxAge`, in storage shared by all instances.
- **`maxAge`** is 12 hours by default, longer than the repeats; the last parameter changes it.
- **Applications that require sign-in by default** need `.AllowAnonymous()` on the result.
- A missing signing key throws when the endpoint is mapped, that is, at start. A body over 1 MB is
  answered with `413`.
- For subaccounts the key of the primary account works too.

## Webhook signature verification

Without ASP.NET Core, or for an endpoint of your own, use the two steps separately. Mailgun signs each event
webhook so you can confirm that it came from Mailgun before acting on it. Acting on a forged event would
corrupt your suppression state, so verify first. Both steps are pure and network-free: no client, no
dependency injection, no state.

```csharp
using Mailgunner;

if (!MailgunWebhook.TryParse(body, out var hook))
{
    return; // not an event; answer 406
}

// The webhook signing key, not the sending key, and never hard-coded.
bool authentic = MailgunWebhookSignature.Verify(
    signingKey: signingKey,
    timestamp:  hook.Signature.Timestamp, // null when the body had none; Verify is then false
    token:      hook.Signature.Token,
    signature:  hook.Signature.Signature,
    maxAge:     TimeSpan.FromHours(12)); // rejects stale and future timestamps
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
- **Do not make `maxAge` too short.** Mailgun repeats an unanswered webhook for about 8 hours and does not
  document whether it signs the repeats anew. With a few minutes you may reject the events you missed while
  your application was down.
- **Subaccounts.** For a subaccount's domain the `signature` object also carries `parent-signature`,
  computed with the primary account's signing key. To verify every subaccount with that one key, pass
  `parent-signature` as `signature`.

## Reading the event

The event is a `LogEvent`, the same type
[`client.Logs`](https://github.com/gberikov/Mailgunner/blob/master/docs/logs.md) returns. Which members are
set depends on `Event`:

```csharp
LogEvent e = hook.Event;
if (e.Event == MailgunEventNames.Failed && e.Severity == "permanent")
{
    // Both permanent, but only the first says that the mailbox does not exist.
    bool noSuchMailbox = e.DeliveryStatus?.EnhancedCode is "5.1.1" or "5.1.10";
}

e.UserVariables.TryGetValue("order-id", out string? orderId); // Options.CustomVariables of the message
```

- **`Event` is a string**, so an event type Mailgun adds later is still read. It is the event name, not the
  registration name: `permanent_fail` and `temporary_fail` webhooks both carry `failed`, with `Severity`
  telling them apart. `MailgunEventNames` has the known names.
- **`e.Json` is the event as Mailgun sent it**, for fields `LogEvent` does not have. You can store it and
  pass it to `MailgunWebhook.TryParse` later; an event read this way has no signature, so verify before storing.
- `TryParse` returns `false` for invalid JSON and for a body without an event name and id. An unexpected
  value in an optional field only leaves that member `null`.
- In a webhook only the signature next to `event-data` counts. An event without `event-data` around it is read
  as a stored one, and its `Signature` is empty.
