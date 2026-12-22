# Automatic retry & backoff
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

Resilience is **on by default**. Sends retry rate-limit rejections; every other operation
(suppressions, webhooks, logs, templates, and so on) also retries transient server and transport failures:

```csharp
services.AddMailgunner("mg.example.com", sendingKey, MailgunRegion.Us);
// Sends retry only rate limits (429/420) by default. Management requests also retry 408/5xx and
// transport failures. Retry-After and X-RateLimit-Reset are honored up to MaxSingleWait.
```

- **Sends are special** — `POST /messages` is not idempotent, so by default a send is retried **only on a
  rate limit**, `429` or `420` (`Retry.SendRetryMode = SendRetryMode.Safe`). Mailgun returns `420` when the
  recipients limit of `/messages` is reached. Set `SendRetryMode.Full` to retry sends on 408/5xx and transport
  faults too, accepting the risk of duplicate delivery. `SendMimeAsync` and `Messages.ResendAsync` are sends too. All other
  requests always use the full policy.
- **A retried management call can report its own success as an error.** If the first response is lost (a
  timeout or `504`) after Mailgun applied the change, the retry sees the new state: `RemoveAsync` and
  `Webhooks.DeleteAsync` then throw with `404`, and `Webhooks.CreateAsync` or `Templates.CreateAsync` can be
  rejected because the webhook or template already exists. If you only need the end state, treat a `404` from a delete as done.
- **Retried** — HTTP `429`, `420`, `408`, and any `5xx`, plus transport-level faults with no response
  (timeout, connection reset/refused, DNS failure).
- **Never retried** — a `4xx` other than `408`/`420`/`429` (for example `400`/`401`/`403`/`404`) surfaces immediately as
  a `MailgunnerException` after exactly one attempt, with no wait.
- **Backoff** — exponential growth with bounded additive jitter, capped by `MaxSingleWait`.
  Waits may be equal once capped; server-provided waits can differ from the exponential schedule.
- **`Retry-After`** — when a retryable response carries `Retry-After` (delta-seconds **or** an
  HTTP-date), that value takes precedence for the next wait.
- **`X-RateLimit-Reset`** — when a `429`/`420` has no `Retry-After`, the next attempt waits until the reset
  time Mailgun reports in this header (Unix milliseconds). It is compared with the local clock.
- **Mandatory cap** — *every* single wait is clamped to `MaxSingleWait`, so a hostile or far-future
  `Retry-After` or `X-RateLimit-Reset` cannot stall a send.
- **Bounded & observable** — the retry budget is finite; the final failure surfaces as a
  `MailgunnerException` for an HTTP response or the underlying transport exception when no response
  was obtained. Exhaustion logs a Warning (status/exception type and attempt count only).
- **Cancelable** — the caller's `CancellationToken` abandons a pending wait promptly.

A first-attempt success makes exactly one attempt with zero waiting, and an eventual success is
indistinguishable from one.

Tuning is optional (the defaults are production-ready):

```csharp
services.AddMailgunner(o =>
{
    o.Domain = "mg.example.com";
    o.SendingKey = sendingKey;
    o.Region = MailgunRegion.Us;
    o.Retry.MaxRetryAttempts = 3;                       // retries after the first attempt (>= 0; 0 disables)
    o.Retry.BaseDelay = TimeSpan.FromMilliseconds(500); // starting backoff (> 0)
    o.Retry.MaxSingleWait = TimeSpan.FromSeconds(30);   // mandatory cap on any single wait (>= BaseDelay)
    o.Retry.UseJitter = true;                           // bounded additive jitter
    o.Retry.SendRetryMode = SendRetryMode.Safe;         // Safe (429/420 only) or Full
    o.Retry.AttemptTimeout = TimeSpan.FromSeconds(100);  // cap on a single attempt, up to the response headers
});
```

For a [named client](https://github.com/gberikov/Mailgunner/blob/master/docs/named-clients.md) bound to a
reloadable configuration, the retry settings are read again for every request, so a changed
`SendRetryMode` applies at once. The unnamed client keeps the settings it started with.

The typed `HttpClient.Timeout` is set to the worst case over every attempt and wait,
`(MaxRetryAttempts + 1) × AttemptTimeout + MaxRetryAttempts × MaxSingleWait` (490 s with the defaults), so a
stalled response body, which `HttpClient` reads outside the per-attempt timeout, can never hang a caller
that passed no `CancellationToken`.

