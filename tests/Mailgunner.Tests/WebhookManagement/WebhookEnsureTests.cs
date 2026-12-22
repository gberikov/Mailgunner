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

    private static (IMailgunnerClient Client, StubHttpMessageHandler Stub) Build(string list, string added = "{}")
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK, added)
        {
            ResponseSelector = i => i == 0 ? (HttpStatusCode.OK, list) : null,
        };
        return (WebhookHarness.BuildClient(stub), stub);
    }

    private static string Webhooks(params (string Token, string Urls)[] items) =>
        "{\"webhooks\":{" + string.Join(",", items.Select(i => "\"" + i.Token + "\":{\"urls\":[\"" + i.Urls.Replace(" ", "\",\"", StringComparison.Ordinal) + "\"]}")) + "}}";

    [Fact]
    public async Task Adds_only_what_is_missing_and_never_sends_other_urls()
    {
        const string other = "https://other.example.com/";
        var (client, stub) = Build(
            Webhooks(("delivered", Url), ("permanent_fail", other), ("clicked", other)),
            Webhooks(("delivered", Url), ("permanent_fail", other + " " + Url), ("clicked", other), ("opened", Url)));

        var added = await client.Webhooks.EnsureAsync(Url, Wanted);

        Assert.Equal(new List<WebhookEventType> { WebhookEventType.PermanentFail, WebhookEventType.Opened }, added);
        Assert.Equal(2, stub.Requests.Count);
        var request = stub.Requests[1];
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/v4/domains/mg.example.com/webhooks", request.RequestUri!.AbsolutePath);
        Assert.Equal("application/x-www-form-urlencoded", request.ContentMediaType);

        // A list of URLs in the request would overwrite one that another application adds at the same time.
        Assert.Equal(
            "url=https%3A%2F%2Fapp.example.com%2Fhooks%2Fmailgun&event_types=permanent_fail&event_types=opened", request.Body);
    }

    [Fact]
    public async Task Response_without_the_added_url_is_an_error()
    {
        var (client, _) = Build(WebhookHarness.EmptyList, Webhooks(("delivered", Url), ("opened", Url)));

        await Assert.ThrowsAsync<MailgunnerException>(() => client.Webhooks.EnsureAsync(Url, Wanted));
    }

    [Fact]
    public async Task Changed_credentials_are_another_url()
    {
        const string changed = "https://user:new@app.example.com/hooks/mailgun";
        const string old = "https://user:old@app.example.com/hooks/mailgun";
        var (client, stub) = Build(Webhooks(("opened", old)), Webhooks(("opened", old + " " + changed)));

        Assert.Single(await client.Webhooks.EnsureAsync(changed, new[] { WebhookEventType.Opened }));

        Assert.Equal(2, stub.Requests.Count);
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
