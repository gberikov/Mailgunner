using System.Net;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.Messages;

public class MailgunMessagesTests
{
    private const string Stored =
        "{\"From\":\"Foo <foo@mg.example.com>\",\"To\":\"bar@example.com\",\"Subject\":\"Hi\",\"Message-Id\":\"<1@mg.example.com>\","
        + "\"sender\":\"foo@mg.example.com\",\"recipients\":\"bar@example.com\",\"body-plain\":\"text\",\"body-html\":\"<p>text</p>\","
        + "\"stripped-text\":\"t\",\"stripped-html\":\"<p>t</p>\",\"stripped-signature\":\"sig\","
        + "\"message-headers\":[[\"Received\",\"a\"],[\"Received\",\"b\"]],"
        + "\"X-Mailgun-Template-Name\":\"welcome\",\"X-Mailgun-Template-Variables\":\"{}\"}";

    [Fact]
    public async Task Stored_message_is_read_by_its_escaped_key()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Stored);

        var message = await client.Messages.GetStoredAsync("AB/C==");

        Assert.Equal(HttpMethod.Get, stub.LastMethod);
        Assert.Equal("/v3/domains/mg.example.com/messages/AB%2FC%3D%3D", stub.LastRequestUri!.AbsolutePath);
        Assert.Equal("Foo <foo@mg.example.com>", message.From);
        Assert.Equal("<1@mg.example.com>", message.MessageId);
        Assert.Equal("text", message.BodyPlain);
        Assert.Equal("sig", message.StrippedSignature);
        Assert.Equal("welcome", message.TemplateName);
        Assert.Equal(new List<string> { "a", "b" }, message.Headers.Select(h => h.Value));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"message-headers\":[[\"only-a-name\"]]}")]
    public async Task Malformed_stored_message_is_a_protocol_error(string body)
    {
        var (client, _) = WebhookHarness.BuildClient(body: body);

        await Assert.ThrowsAsync<MailgunnerException>(() => client.Messages.GetStoredAsync("key"));
    }

    [Fact]
    public async Task Resend_posts_the_recipients_and_is_not_repeated_after_a_server_error()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: "{\"id\":\"<2@mg>\",\"message\":\"Queued.\"}");
        var result = await client.Messages.ResendAsync("key", new EmailAddress[] { "a@example.com", "b@example.com" });

        Assert.Equal("<2@mg>", result.Id);
        Assert.Equal(HttpMethod.Post, stub.LastMethod);
        Assert.Equal(new List<string> { "a@example.com", "b@example.com" }, stub.Requests[0].Values("to"));

        var (failing, failingStub) = WebhookHarness.BuildClient(HttpStatusCode.InternalServerError);
        await Assert.ThrowsAsync<MailgunnerException>(
            () => failing.Messages.ResendAsync("key", new EmailAddress[] { "a@example.com" }));
        Assert.Single(failingStub.Requests);
    }

    [Fact]
    public async Task Queues_report_why_and_until_when_they_are_disabled()
    {
        var (client, stub) = WebhookHarness.BuildClient(
            body: "{\"regular\":{\"is_disabled\":false},\"scheduled\":{\"is_disabled\":true,\"disabled\":"
                + "{\"until\":\"Thu, 11 Dec 2025 01:49:40 UTC\",\"reason\":\"too many\"}}}");

        var queues = await client.Messages.GetQueuesAsync();

        Assert.Equal("/v3/domains/mg.example.com/sending_queues", stub.LastRequestUri!.AbsolutePath);
        Assert.False(queues.Regular.IsDisabled);
        Assert.Null(queues.Regular.DisabledUntil);
        Assert.True(queues.Scheduled.IsDisabled);
        Assert.Equal("too many", queues.Scheduled.DisabledReason);
        Assert.Equal(new DateTimeOffset(2025, 12, 11, 1, 49, 40, TimeSpan.Zero), queues.Scheduled.DisabledUntil);
    }

    [Theory]
    [InlineData(MailgunStorageHost.UsEast4, "storage-us-east4.api.mailgun.net")]
    [InlineData(MailgunStorageHost.UsWest1, "storage-us-west1.api.mailgun.net")]
    [InlineData(MailgunStorageHost.EuropeWest1, "storage-europe-west1.api.mailgun.net")]
    public async Task Queued_mail_is_deleted_on_the_storage_host_with_authentication(MailgunStorageHost host, string expected)
    {
        var (client, stub) = WebhookHarness.BuildClient(body: "{\"message\":\"done\"}");

        await client.Messages.DeleteQueuedAsync(host);

        Assert.Equal(HttpMethod.Delete, stub.LastMethod);
        Assert.Equal($"https://{expected}/v3/mg.example.com/envelopes", stub.LastRequestUri!.AbsoluteUri);
        Assert.Equal("Basic", stub.LastRequest!.Headers.Authorization!.Scheme);
    }

    [Fact]
    public async Task Invalid_arguments_issue_no_request()
    {
        var (client, stub) = WebhookHarness.BuildClient();

        await Assert.ThrowsAsync<ArgumentException>(() => client.Messages.GetStoredAsync(" "));
        await Assert.ThrowsAsync<ArgumentException>(() => client.Messages.GetStoredAsync(".."));
        await Assert.ThrowsAsync<ArgumentException>(() => client.Messages.ResendAsync("key", Array.Empty<EmailAddress>()));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.Messages.DeleteQueuedAsync(default));

        Assert.Empty(stub.Requests);
    }
}
