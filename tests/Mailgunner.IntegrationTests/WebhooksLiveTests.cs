using Xunit;

namespace Mailgunner.IntegrationTests;

public class WebhooksLiveTests
{
    [Fact]
    public async Task Create_get_update_list_delete_round_trip()
    {
        if (Live.Client is null)
        {
            Assert.Skip(Live.NotConfigured);
        }
        var ct = TestContext.Current.CancellationToken;
        var client = Live.Client!;
        const WebhookEventType type = WebhookEventType.TemporaryFail;
        var url = $"https://example.com/hooks/{Guid.NewGuid():N}";

        // A webhook is one whole-domain registration per event type, so it cannot be namespaced the way
        // a random suppression address is. Never touch one this test did not create.
        var inUse = true;
        try
        {
            await client.Webhooks.GetAsync(type, ct);
        }
        catch (MailgunnerException getEx) when (getEx.StatusCode == 404)
        {
            inUse = false;
        }

        if (inUse)
        {
            Assert.Skip($"The domain already has a {type} webhook; use a domain without one.");
        }

        try
        {
            var created = await client.Webhooks.CreateAsync(type, new[] { url }, ct);
            Assert.Contains(url, created.Urls);

            var updated = await client.Webhooks.UpdateAsync(type, new[] { url + "/v2" }, ct);
            Assert.Contains(url + "/v2", updated.Urls);

            var listed = await client.Webhooks.ListAsync(ct);
            Assert.Contains(listed, r => r.EventType == type);

            await client.Webhooks.DeleteAsync(type, ct);
            var ex = await Assert.ThrowsAsync<MailgunnerException>(() => client.Webhooks.GetAsync(type, ct));
            Assert.Equal(404, ex.StatusCode);
        }
        finally
        {
            // Not ct: the cleanup must also run after the test was canceled.
            await Live.CleanupAsync(() => client.Webhooks.DeleteAsync(type, CancellationToken.None));
        }
    }
}
