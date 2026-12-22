# Testing your code
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

None of this needs a Mailgun account or the network.

## Code that calls the client

Everything is behind interfaces (`IMailgunnerClient`, `IMailgunnerClientFactory`, `ISuppressionList<T>`, …),
and the result types have public constructors, so a mocking library or a hand-written double works:

```csharp
SendResult accepted = new("<1@mg.example.com>", "Queued. Thank you.");
MailgunnerException rejected = new(400, "{\"message\":\"to parameter is not a valid address\"}");
```

## The request that would be sent

To check the request itself, keep the real client and replace the transport:

```csharp
sealed class FakeMailgun(HttpStatusCode status, string body) : HttpMessageHandler
{
    public List<(HttpMethod Method, Uri Uri, string Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // Read here: the client disposes the request afterwards.
        Requests.Add((request.Method, request.RequestUri!, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }
}

static IMailgunnerClient CreateClient(HttpMessageHandler transport)
{
    var services = new ServiceCollection();
    services.AddMailgunner(options =>
    {
        options.Domain = "mg.example.com";
        options.SendingKey = "test";
        options.Region = MailgunRegion.Us;
        options.Retry.MaxRetryAttempts = 0; // otherwise a 5xx test waits for the retries
    }).ConfigurePrimaryHttpMessageHandler(() => transport);
    return services.BuildServiceProvider().GetRequiredService<IMailgunnerClient>();
}
```

```csharp
var mailgun = new FakeMailgun(HttpStatusCode.OK, "{\"id\":\"<1@mg.example.com>\",\"message\":\"Queued.\"}");
var message = new MailgunMessage { From = "noreply@mg.example.com", Subject = "Hi", Text = "Hello" };
message.To.Add("a@example.com");

await CreateClient(mailgun).SendAsync(message);

var request = mailgun.Requests.Single();
Debug.Assert(request.Uri.AbsolutePath == "/v3/mg.example.com/messages");
Debug.Assert(request.Body.Contains("a@example.com"));
```

`AddMailgunner(name, …)` returns the same builder, so a named client is replaced the same way. In a test of
the whole application, repeat the registration of the unnamed client in `ConfigureTestServices`: the last
settings win.

## Webhook handling

An event needs no signature to be read, so code that takes a `LogEvent` is tested with a piece of JSON:

```csharp
MailgunWebhook.TryParse(
    "{\"event\":\"failed\",\"id\":\"1\",\"severity\":\"permanent\",\"delivery-status\":{\"enhanced-code\":\"5.1.1\"}}",
    out var hook);
LogEvent e = hook!.Event;
```

To test the endpoint too, sign the body with the key the test configured:

```csharp
static string SignedBody(string signingKey, string eventJson)
{
    var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
    var token = Guid.NewGuid().ToString("N");
    var signature = Convert.ToHexStringLower(
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), Encoding.UTF8.GetBytes(timestamp + token)));
    return "{\"signature\":{\"timestamp\":\"" + timestamp + "\",\"token\":\"" + token + "\",\"signature\":\"" + signature
        + "\"},\"event-data\":" + eventJson + "}";
}
```

## Against real Mailgun

`Options.TestMode = true` sends the request for real, and Mailgun accepts it without delivering the message.
Mailgun may bill such messages.
