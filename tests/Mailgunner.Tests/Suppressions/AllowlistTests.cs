using Mailgunner.Tests.Fakes;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.Suppressions;

public class AllowlistTests
{
    [Fact]
    public async Task Add_sends_an_address_or_a_domain_as_its_own_form_request()
    {
        var (client, stub) = WebhookHarness.BuildClient();

        await client.Suppressions.Allowlist.AddRangeAsync(new[]
        {
            new AllowlistEntry { Value = "alice@example.com" },
            new AllowlistEntry { Value = "example.org" },
        });

        Assert.Equal(2, stub.Requests.Count);
        Assert.All(stub.Requests, r => Assert.Equal("/v3/mg.example.com/whitelists", r.RequestUri!.AbsolutePath));
        Assert.All(stub.Requests, r => Assert.Equal("multipart/form-data", r.ContentMediaType));
        Assert.Equal(new List<string> { "address=alice@example.com", "domain=example.org" },
            stub.Requests.Select(r => $"{Assert.Single(r.FormData).Name}={r.FormData[0].Value}"));
    }

    [Fact]
    public async Task Add_rejects_every_entry_up_front_when_one_is_blank()
    {
        var (client, stub) = WebhookHarness.BuildClient();

        await Assert.ThrowsAsync<ArgumentException>(() => client.Suppressions.Allowlist.AddRangeAsync(
            new[] { new AllowlistEntry { Value = "example.org" }, new AllowlistEntry() }));

        Assert.Empty(stub.Requests);
    }

    [Fact]
    public async Task List_parses_entries_and_follows_pages()
    {
        var stub = new StubHttpMessageHandler(System.Net.HttpStatusCode.OK)
        {
            ResponseSelector = i => (System.Net.HttpStatusCode.OK, i == 0
                ? "{\"items\":[{\"type\":\"domain\",\"value\":\"example.org\",\"createdAt\":\"Thu, 11 Dec 2025 01:49:40 UTC\",\"reason\":\"partner\"}],"
                    + "\"paging\":{\"next\":\"https://api.mailgun.net/v3/mg.example.com/whitelists?page=next\"}}"
                : "{\"items\":[],\"paging\":{}}"),
        };
        var entries = new List<AllowlistEntry>();

        await foreach (var entry in WebhookHarness.BuildClient(stub).Suppressions.Allowlist.ListAsync())
        {
            entries.Add(entry);
        }

        var one = Assert.Single(entries);
        Assert.Equal("example.org", one.Value);
        Assert.Equal("domain", one.Type);
        Assert.Equal("partner", one.Reason);
        Assert.Equal(new DateTimeOffset(2025, 12, 11, 1, 49, 40, TimeSpan.Zero), one.CreatedAt);
        Assert.Equal(2, stub.Requests.Count);
    }
}
