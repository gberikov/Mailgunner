using System.Net;
using Mailgunner.Tests.Fakes;
using Xunit;

namespace Mailgunner.Tests.WebhookManagement;

public class WebhookEnsureTests
{
    private const string Url = "https://app.example.com/hooks/mailgun";

    private static readonly WebhookEventType[] Wanted =
    {
        WebhookEventType.Delivered, WebhookEventType.PermanentFail, WebhookEventType.Opened, WebhookEventType.Delivered,
    };

    private static (IMailgunnerClient Client, StubHttpMessageHandler Stub) Build(string list)
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK, WebhookHarness.Envelope(Url))
        {
            ResponseSelector = i => i == 0 ? (HttpStatusCode.OK, list) : null,
        };
        return (WebhookHarness.BuildClient(stub), stub);
    }

    [Fact]
    public async Task Adds_only_what_is_missing_and_keeps_other_urls()
    {
        var (client, stub) = Build(
            "{\"webhooks\":{\"delivered\":{\"urls\":[\"" + Url + "\"]},\"permanent_fail\":{\"urls\":[\"https://other.example.com/\"]},"
            + "\"clicked\":{\"urls\":[\"https://other.example.com/\"]}}}");

        var added = await client.Webhooks.EnsureAsync(Url, Wanted);

        Assert.Equal(new List<WebhookEventType> { WebhookEventType.PermanentFail, WebhookEventType.Opened }, added);
        Assert.Equal(3, stub.Requests.Count);
        Assert.Equal(HttpMethod.Put, stub.Requests[1].Method);
        Assert.EndsWith("/webhooks/permanent_fail", stub.Requests[1].RequestUri!.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("https://other.example.com/," + Url, string.Join(",", stub.Requests[1].Values("url")));
        Assert.Equal(HttpMethod.Post, stub.Requests[2].Method);
        Assert.Equal("opened", stub.Requests[2].Value("id"));
    }

    [Fact]
    public async Task Changes_nothing_when_all_is_in_place()
    {
        // The host is case-insensitive and 443 is the default port: the same address, spelled differently.
        var (client, stub) = Build("{\"webhooks\":{\"delivered\":{\"urls\":[\"https://APP.example.com:443/hooks/mailgun\"]}}}");

        Assert.Empty(await client.Webhooks.EnsureAsync(Url, new[] { WebhookEventType.Delivered }));

        Assert.Single(stub.Requests);
    }

    [Fact]
    public async Task Full_event_type_fails_before_any_change()
    {
        var (client, stub) = Build(
            "{\"webhooks\":{\"opened\":{\"urls\":[\"https://a.example.com\",\"https://b.example.com\",\"https://c.example.com\"]}}}");

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Webhooks.EnsureAsync(Url, Wanted));

        Assert.Single(stub.Requests);
    }

    [Fact]
    public async Task Invalid_arguments_issue_no_request()
    {
        var (client, stub) = Build(WebhookHarness.EmptyList);

        await Assert.ThrowsAsync<ArgumentException>(() => client.Webhooks.EnsureAsync("/hooks", Wanted));
        await Assert.ThrowsAsync<ArgumentException>(() => client.Webhooks.EnsureAsync(Url, Array.Empty<WebhookEventType>()));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => client.Webhooks.EnsureAsync(Url, new[] { WebhookEventType.Unknown }));

        Assert.Empty(stub.Requests);
    }
}
