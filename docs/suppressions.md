# Suppression lists
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

Mailgun maintains three suppression lists per domain — **bounces**, **unsubscribes**, and
**complaints** — and Mailgunner exposes them through `client.Suppressions`. Unlike sending, these are
JSON endpoints, and they are completely independent of the send pipeline. Each list
(`Suppressions.Bounces`, `Suppressions.Unsubscribes`, `Suppressions.Complaints`) offers the same set of
operations over its own typed entry (`Bounce`, `Unsubscribe`, `Complaint`):

```csharp
// List every entry — pagination is followed transparently (streams large lists).
await foreach (Bounce b in client.Suppressions.Bounces.ListAsync(cancellationToken: ct))
{
    Console.WriteLine($"{b.Address} {b.Code} {b.CreatedAt:u}");
}

// Optional page size cuts round-trips on big lists (applied to the first request only).
await foreach (Unsubscribe u in client.Suppressions.Unsubscribes.ListAsync(pageSize: 1000, cancellationToken: ct)) { }

// Caller-driven paging via the single-page primitive and its opaque cursor.
SuppressionPage<Complaint> page = await client.Suppressions.Complaints.ListPageAsync(cancellationToken: ct);
while (page.HasMore)
{
    page = await client.Suppressions.Complaints.ListPageAsync(page.NextCursor!, ct);
}

await client.Suppressions.Unsubscribes.AddAsync(
    new Unsubscribe { Address = "user@example.com", Tags = new[] { "newsletter" } }, ct);
Bounce one = await client.Suppressions.Bounces.GetAsync("user@example.com", ct); // 404 → MailgunnerException
await client.Suppressions.Bounces.RemoveAsync("user@example.com", ct);            // remove one address
await client.Suppressions.Complaints.ClearAsync(ct);                              // clear the whole list
```

- **`ListAsync`** is the ergonomic default: it returns an `IAsyncEnumerable<T>` and follows the service's
  next pointer across pages until the list is exhausted. **`ListPageAsync`** returns one
  `SuppressionPage<T>` (its `Items` plus an opaque `NextCursor`) for callers that drive paging themselves.
- An optional **page size** is applied only to the first request; subsequent pages follow the service's
  next pointer verbatim.
- **`AddAsync`** sends the address plus that list's optional fields (a bounce's `Code`/`Error`, an
  unsubscribe's `Tags`) as JSON. **`AddRangeAsync`** sends many entries as a JSON array (chunked by 1000
  per request). **`RemoveAsync`** deletes a single address; **`ClearAsync`** deletes every entry on the
  list.
- **`RemoveIfExistsAsync`** is for synchronizing: it returns `false` instead of throwing when the address is
  not on the list. Mailgun answers `404` for a wrong domain or region too, so after a `404` the method reads
  one entry of the list; a wrong configuration still throws.
- Any non-success response — including a not-found `GetAsync`/`RemoveAsync` — surfaces a
  `MailgunnerException` carrying the HTTP status code and raw response body.
- Malformed success responses also throw `MailgunnerException`: a missing `items` array, an entry
  without an address, or a page whose next pointer leads back to itself is a protocol error, not an
  empty list. A valid `items: []` is an empty page.
- **Addresses in HTTP logs.** `GetAsync` and `RemoveAsync` put the address in the request path, and .NET's
  standard `HttpClient` logging writes that path at `Information` level. If your logs must not contain
  email addresses, raise the `System.Net.Http.HttpClient` category to `Warning`, or remove those loggers
  for this client:

```csharp
services.AddMailgunner(configuration.GetSection("Mailgun")).RemoveAllLoggers();
```

## Allowlist

`Suppressions.Allowlist` is the opposite list: addresses and domains that Mailgun never adds to *bounces*,
even after a permanent failure. It does not affect unsubscribes and complaints. The operations are the same:

```csharp
await client.Suppressions.Allowlist.AddAsync(new AllowlistEntry { Value = "user@example.com" }, ct);
await client.Suppressions.Allowlist.AddAsync(new AllowlistEntry { Value = "example.org" }, ct); // a whole domain
await client.Suppressions.Allowlist.RemoveAsync("example.org", ct);
```

- A `Value` with an `@` is an address; without one it is a domain.
- Mailgun accepts one entry per request here, so `AddRangeAsync` sends one request per entry. If it fails
  midway, the earlier entries are already added.
- `Reason`, `Type` and `CreatedAt` come from Mailgun and are ignored when adding.

