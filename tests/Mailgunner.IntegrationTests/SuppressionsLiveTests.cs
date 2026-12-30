using Xunit;

namespace Mailgunner.IntegrationTests;

public class SuppressionsLiveTests
{
    [Fact]
    public async Task Bounce_add_get_list_remove_round_trip()
    {
        if (Live.Client is null)
        {
            Assert.Skip(Live.NotConfigured);
        }
        var ct = TestContext.Current.CancellationToken;
        var client = Live.Client!;
        var address = $"live-{Guid.NewGuid():N}@example.com";

        try
        {
            await client.Suppressions.Bounces.AddAsync(new Bounce { Address = address, Code = "550", Error = "live test" }, ct);

            var fetched = await client.Suppressions.Bounces.GetAsync(address, ct);
            Assert.Equal(address, fetched.Address);
            Assert.NotNull(fetched.CreatedAt); // "UTC" timestamps must parse

            var listed = new List<Bounce>();
            await foreach (var b in client.Suppressions.Bounces.ListAsync(pageSize: 1000, cancellationToken: ct)) { listed.Add(b); }
            Assert.Contains(listed, b => b.Address == address);
        }
        finally
        {
            // Best-effort: never lets a cleanup failure mask the assertions above.
            await Live.CleanupAsync(() => client.Suppressions.Bounces.RemoveAsync(address, CancellationToken.None));
        }

        var ex = await Assert.ThrowsAsync<MailgunnerException>(() => client.Suppressions.Bounces.GetAsync(address, ct));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Complaint_add_get_remove_round_trip()
    {
        if (Live.Client is null)
        {
            Assert.Skip(Live.NotConfigured);
        }
        var ct = TestContext.Current.CancellationToken;
        var client = Live.Client!;
        var address = $"live-{Guid.NewGuid():N}@example.com";

        try
        {
            await client.Suppressions.Complaints.AddAsync(new Complaint { Address = address }, ct);

            Assert.Equal(address, (await client.Suppressions.Complaints.GetAsync(address, ct)).Address);
        }
        finally
        {
            // Best-effort: never lets a cleanup failure mask the assertion above.
            await Live.CleanupAsync(() => client.Suppressions.Complaints.RemoveAsync(address, CancellationToken.None));
        }

        var ex = await Assert.ThrowsAsync<MailgunnerException>(() => client.Suppressions.Complaints.GetAsync(address, ct));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Unsubscribe_add_range_and_clear_entries()
    {
        if (Live.Client is null)
        {
            Assert.Skip(Live.NotConfigured);
        }
        var ct = TestContext.Current.CancellationToken;
        var client = Live.Client!;
        var a = $"live-{Guid.NewGuid():N}@example.com";
        var b = $"live-{Guid.NewGuid():N}@example.com";
        var untagged = $"live-{Guid.NewGuid():N}@example.com";
        var allTags = new[] { "*" };
        var newsletterTags = new[] { "newsletter" };

        try
        {
            await client.Suppressions.Unsubscribes.AddRangeAsync(new[]
            {
                new Unsubscribe { Address = a, Tags = allTags },
                new Unsubscribe { Address = b, Tags = newsletterTags },
                new Unsubscribe { Address = untagged },
            }, ct);

            Assert.Equal(a, (await client.Suppressions.Unsubscribes.GetAsync(a, ct)).Address);
            Assert.Equal(newsletterTags, (await client.Suppressions.Unsubscribes.GetAsync(b, ct)).Tags);
            Assert.Equal(untagged, (await client.Suppressions.Unsubscribes.GetAsync(untagged, ct)).Address);
        }
        finally
        {
            // Each removal is isolated: one throwing does not stop the others from being attempted,
            // and none can mask the assertions above.
            await Live.CleanupAsync(() => client.Suppressions.Unsubscribes.RemoveAsync(a, CancellationToken.None));
            await Live.CleanupAsync(() => client.Suppressions.Unsubscribes.RemoveAsync(b, CancellationToken.None));
            await Live.CleanupAsync(() => client.Suppressions.Unsubscribes.RemoveAsync(untagged, CancellationToken.None));
        }
    }
}
