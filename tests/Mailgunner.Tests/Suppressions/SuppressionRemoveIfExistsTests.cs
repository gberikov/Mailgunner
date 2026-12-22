using System.Net;
using Mailgunner.Tests.Fakes;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.Suppressions;

public class SuppressionRemoveIfExistsTests
{
    private const string NotFound = "{\"message\":\"not found\"}";

    private static (IMailgunnerClient Client, StubHttpMessageHandler Stub) Build(
        params (HttpStatusCode Status, string Body)[] responses)
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK) { ResponseSelector = i => responses[i] };
        return (WebhookHarness.BuildClient(stub), stub);
    }

    [Fact]
    public async Task Existing_address_is_removed_with_one_request()
    {
        var (client, stub) = Build((HttpStatusCode.OK, "{}"));

        Assert.True(await client.Suppressions.Unsubscribes.RemoveIfExistsAsync("a@example.com"));

        Assert.Equal(HttpMethod.Delete, Assert.Single(stub.Requests).Method);
    }

    [Fact]
    public async Task Missing_address_is_not_an_error()
    {
        var (client, stub) = Build((HttpStatusCode.NotFound, NotFound), (HttpStatusCode.OK, "{\"items\":[]}"));

        Assert.False(await client.Suppressions.Unsubscribes.RemoveIfExistsAsync("a@example.com"));

        Assert.Equal(2, stub.Requests.Count);
    }

    [Fact]
    public async Task Wrong_domain_or_region_still_throws()
    {
        var (client, _) = Build((HttpStatusCode.NotFound, NotFound), (HttpStatusCode.NotFound, NotFound));

        var ex = await Assert.ThrowsAsync<MailgunnerException>(
            () => client.Suppressions.Bounces.RemoveIfExistsAsync("a@example.com"));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Other_errors_are_not_hidden()
    {
        var (client, stub) = Build((HttpStatusCode.Unauthorized, "{}"));

        var ex = await Assert.ThrowsAsync<MailgunnerException>(
            () => client.Suppressions.Complaints.RemoveIfExistsAsync("a@example.com"));

        Assert.Equal(401, ex.StatusCode);
        Assert.Single(stub.Requests);
    }
}
