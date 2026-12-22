using System.Net;
using System.Text;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.Sending;

public class MimeSendTests
{
    private const string Accepted = "{\"id\":\"<1@mg.example.com>\",\"message\":\"Queued. Thank you.\"}";
    private const string Mime = "From: a@example.com\r\nSubject: Hi\r\n\r\nBody";

    [Fact]
    public async Task Mime_is_sent_as_a_file_with_recipients_and_options()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Accepted);
        var message = new MailgunMimeMessage(Encoding.UTF8.GetBytes(Mime));
        message.To.Add(new EmailAddress("bob@example.com", "Bob"));
        message.To.Add("eve@example.com");
        message.Options.Tags.Add("mime");

        var result = await client.SendMimeAsync(message);

        Assert.Equal("<1@mg.example.com>", result.Id);
        var request = Assert.Single(stub.Requests);
        Assert.Equal("/v3/mg.example.com/messages.mime", request.RequestUri!.AbsolutePath);
        Assert.Equal(new List<string> { "Bob <bob@example.com>", "eve@example.com" }, request.Values("to").Select(v => v.Replace("\"", "")));
        Assert.Equal("mime", request.Value("o:tag"));
        var part = Assert.Single(request.Fields("message"));
        Assert.Equal(Mime, part.Value);
        Assert.Equal("message.mime", part.FileName);
    }

    [Fact]
    public async Task A_lost_mime_send_is_not_repeated_by_default()
    {
        var (client, stub) = WebhookHarness.BuildClient(HttpStatusCode.InternalServerError, "{}");
        var message = new MailgunMimeMessage(() => new MemoryStream(Encoding.UTF8.GetBytes(Mime)));
        message.To.Add("bob@example.com");

        await Assert.ThrowsAsync<MailgunnerException>(() => client.SendMimeAsync(message));

        Assert.Single(stub.Requests);
    }

    [Fact]
    public async Task Missing_recipient_or_content_is_rejected_before_any_request()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Accepted);

        await Assert.ThrowsAsync<ArgumentException>(() => client.SendMimeAsync(new MailgunMimeMessage(new byte[] { 1 })));
        Assert.Throws<ArgumentException>(() => new MailgunMimeMessage(Array.Empty<byte>()));

        Assert.Empty(stub.Requests);
    }
}
