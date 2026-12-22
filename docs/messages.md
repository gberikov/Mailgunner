# MIME, stored and scheduled messages
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

## Sending a ready-made MIME message

When another library has already built the message, for example MimeKit with an S/MIME signature, send its
bytes unchanged:

```csharp
var message = new MailgunMimeMessage(mimeBytes);
message.To.Add("user@example.com");
message.Options.Tags.Add("signed");
SendResult result = await client.SendMimeAsync(message, ct);
```

- `To` alone decides who receives the message, whatever its headers say. Add `Cc` and `Bcc` recipients there too.
- For a large message pass a stream factory: `new MailgunMimeMessage(() => File.OpenRead(path))`. It is
  called once per attempt and must return a fresh stream.
- A Domain Sending Key is enough.

## Reading and resending a stored message

Mailgun stores messages for the domain's retention period. The key of a message is in its
[log events](https://github.com/gberikov/Mailgunner/blob/master/docs/logs.md):

```csharp
StoredMessage stored = await client.Messages.GetStoredAsync(logEvent.StorageKey!, ct);
await client.Messages.ResendAsync(logEvent.StorageKey!, new EmailAddress[] { "user@example.com" }, ct);
```

A resend is a new send: every call delivers another copy, and it is retried only on rate limits by default,
like any [send](https://github.com/gberikov/Mailgunner/blob/master/docs/retry.md).

## Sending queues

`GetQueuesAsync` tells whether Mailgun has disabled the domain's regular or scheduled queue, why, and until when.

## Deleting scheduled mail

> **`DeleteQueuedAsync` deletes all scheduled and undelivered mail of the domain** on one storage host. It
> cannot be undone. Mailgun has no call that cancels a single message.

```csharp
await client.Messages.DeleteQueuedAsync(MailgunStorageHost.UsEast4, ct);
```

The host is in the storage URL of the messages' `accepted` events (`LogEvent.StorageUrls`). Mail of one domain
can be on more than one host; each needs its own call. If you must be able to cancel single messages, keep the
schedule in your application and send when the time comes.
