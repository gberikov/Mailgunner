# Logs
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

A successful send means that Mailgun accepted the message, not that it arrived. What happened next is in
Mailgun's logs, which `client.Logs` reads. They need an API key that may read logs; a Domain Sending Key
is not enough.

What happened to one message:

```csharp
var query = new LogQuery { MessageId = result.Id }; // the SendResult.Id, as it is
await foreach (LogEvent e in client.Logs.ListAsync(query, ct))
{
    Console.WriteLine($"{e.Timestamp:u} {e.Event} {e.Recipient} {e.DeliveryStatus?.Message}");
}
```

Permanent failures of a campaign in the last week:

```csharp
var query = new LogQuery
{
    Start = DateTimeOffset.UtcNow.AddDays(-7),
    PageSize = 100,
};
query.Events.Add(MailgunEventNames.Failed);
query.Filters.Add(new LogFilter("severity", "=", "permanent"));
query.Filters.Add(new LogFilter("tag", "=", "spring-sale"));
```

- **The last day by default.** Without `Start` and `End` Mailgun returns the last day only. Set `Start`
  when you look for an older message.
- **Logs lag behind.** A message sent a moment ago may not be there yet. To react to events as they happen,
  use [webhooks](https://github.com/gberikov/Mailgunner/blob/master/docs/webhooks.md) instead of polling.
- **One domain by default.** The endpoint covers the whole account; the library adds a filter on the
  client's own domain. `AllDomains = true` drops it.
- **Conditions add up.** An event must match every condition; several values within one `LogFilter` are
  passed to Mailgun as one list. Attributes and comparators are listed in the
  [Mailgun reference](https://documentation.mailgun.com/docs/mailgun/api-reference/send/mailgun).
- **Paging.** `ListAsync` follows every page. `ListPageAsync` returns one `LogPage`; pass its `NextToken`
  with the same query for the next one while `HasMore` is true.
- **`StorageKey`** of an event is what [reading or resending a stored message](https://github.com/gberikov/Mailgunner/blob/master/docs/messages.md) takes.
- **`Json`** is the event as Mailgun sent it. `MailgunWebhook.TryParse` reads it back into a `LogEvent`, so
  stored events from the logs and from webhooks go through the same code.
- Opens and clicks can come from programs that scan mail: check `Client.Bot` before counting people.
