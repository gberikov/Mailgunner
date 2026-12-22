using System.Net;
using System.Text.Json;
using Mailgunner.Tests.Fakes;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.EventLogs;

public class MailgunLogsTests
{
    private const string Failed =
        "{\"id\":\"e1\",\"event\":\"failed\",\"@timestamp\":\"2024-07-08T16:30:18.530Z\",\"domain\":{\"name\":\"mg.example.com\"},"
        + "\"recipient\":\"bob@example.com\",\"recipient-provider\":\"Gmail\",\"severity\":\"temporary\",\"reason\":\"generic\","
        + "\"tags\":[\"news\"],\"user-variables\":\"{\\\"a\\\":1}\",\"template\":{\"name\":\"welcome\"},"
        + "\"delivery-status\":{\"message\":\"server connection failed\",\"attempt-no\":5,\"code\":680,\"session-seconds\":15.026,"
        + "\"retry-seconds\":145,\"enhanced-code\":\"4.4.1\",\"mx-host\":\"mx.example.com\"},"
        + "\"message\":{\"headers\":{\"message-id\":\"1@mg.example.com\",\"from\":\"a@mg.example.com\",\"to\":\"bob@example.com\",\"subject\":\"Hi\"},\"size\":10},"
        + "\"storage\":{\"key\":\"KEY\",\"url\":[\"https://storage-us-east4.api.mailgun.net/v3/domains/mg.example.com/messages/KEY\"]},"
        + "\"client-info\":{\"client-name\":\"Chrome\",\"bot\":\"apple\"},\"geolocation\":{\"country\":\"KZ\"},\"account\":null}";

    private static string Page(string items, string? next = null) =>
        "{\"start\":\"\",\"end\":\"\",\"items\":[" + items + "],\"pagination\":{" + (next is null ? "" : "\"next\":\"" + next + "\"") + "}}";

    private static JsonElement Body(CapturedRequest request) => JsonDocument.Parse(request.Body!).RootElement;

    [Fact]
    public async Task Without_a_query_only_the_clients_domain_is_read_newest_first()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Page(""));

        await client.Logs.ListPageAsync();

        Assert.Equal(HttpMethod.Post, stub.LastMethod);
        Assert.Equal("/v1/analytics/logs", stub.LastRequestUri!.AbsolutePath);
        Assert.Equal(
            "{\"filter\":{\"AND\":[{\"attribute\":\"domain\",\"comparator\":\"=\",\"values\":"
            + "[{\"label\":\"mg.example.com\",\"value\":\"mg.example.com\"}]}]},\"pagination\":{\"sort\":\"timestamp:desc\"}}",
            stub.LastBody);
    }

    [Fact]
    public async Task Every_condition_reaches_the_request()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Page(""));
        var query = new LogQuery
        {
            Start = new DateTimeOffset(2024, 7, 8, 0, 0, 0, TimeSpan.Zero),
            End = new DateTimeOffset(2024, 7, 12, 0, 0, 0, TimeSpan.FromHours(5)),
            MessageId = "<1@mg.example.com>",
            Recipient = "bob@example.com",
            AllDomains = true,
            OldestFirst = true,
            PageSize = 50,
        };
        query.Events.Add("failed");
        query.Filters.Add(new LogFilter("tag", "contains", "a", "b"));

        await client.Logs.ListPageAsync(query, "TOKEN");

        var body = Body(stub.Requests[0]);
        Assert.Equal("Mon, 08 Jul 2024 00:00:00 +0000", body.GetProperty("start").GetString());
        Assert.Equal("Fri, 12 Jul 2024 00:00:00 +0500", body.GetProperty("end").GetString());
        Assert.Equal("failed", body.GetProperty("events")[0].GetString());
        var filters = body.GetProperty("filter").GetProperty("AND").EnumerateArray()
            .Select(f => f.GetProperty("attribute").GetString() + f.GetProperty("comparator").GetString()
                + string.Join("|", f.GetProperty("values").EnumerateArray().Select(v => v.GetProperty("value").GetString())));
        Assert.Equal(new List<string> { "message_id=1@mg.example.com", "recipient=bob@example.com", "tagcontainsa|b" }, filters);
        var paging = body.GetProperty("pagination");
        Assert.Equal("timestamp:asc", paging.GetProperty("sort").GetString());
        Assert.Equal("TOKEN", paging.GetProperty("token").GetString());
        Assert.Equal(50, paging.GetProperty("limit").GetInt32());
    }

    [Fact]
    public async Task Event_is_parsed()
    {
        var (client, _) = WebhookHarness.BuildClient(body: Page(Failed));

        var e = Assert.Single((await client.Logs.ListPageAsync()).Items);

        Assert.Equal("failed", e.Event);
        Assert.Equal(new DateTimeOffset(2024, 7, 8, 16, 30, 18, 530, TimeSpan.Zero), e.Timestamp);
        Assert.Equal("mg.example.com", e.Domain);
        Assert.Equal("1@mg.example.com", e.MessageId);
        Assert.Equal("Hi", e.Subject);
        Assert.Equal("temporary", e.Severity);
        Assert.Equal("1", e.UserVariables["a"]);
        Assert.Equal(Failed, e.Json);

        // The same JSON goes through the webhook reader, so missed webhooks can be taken from the logs.
        Assert.True(MailgunWebhook.TryParse(e.Json, out var webhook));
        Assert.Equal(e.Timestamp, webhook.Event.Timestamp);
        Assert.Equal("1", webhook.Event.UserVariables["a"]);
        Assert.Equal("news", Assert.Single(e.Tags));
        Assert.Equal("welcome", e.TemplateName);
        Assert.Equal(680, e.DeliveryStatus!.Code);
        Assert.Equal(5, e.DeliveryStatus.AttemptNumber);
        Assert.Equal(145, e.DeliveryStatus.RetrySeconds);
        Assert.Equal("4.4.1", e.DeliveryStatus.EnhancedCode);
        Assert.Equal("KEY", e.StorageKey);
        Assert.Single(e.StorageUrls);
        Assert.Equal("KZ", e.Country);
        Assert.Equal("apple", e.Client!.Bot);
    }

    [Fact]
    public async Task List_follows_the_token_until_an_empty_page()
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK)
        {
            ResponseSelector = i => (HttpStatusCode.OK, i < 2 ? Page(Failed, "T" + (i + 1)) : Page("", "T9")),
        };
        var count = 0;

        await foreach (var _ in WebhookHarness.BuildClient(stub).Logs.ListAsync())
        {
            count++;
        }

        Assert.Equal(2, count);
        Assert.False(Body(stub.Requests[0]).GetProperty("pagination").TryGetProperty("token", out _));
        Assert.Equal("T1", Body(stub.Requests[1]).GetProperty("pagination").GetProperty("token").GetString());
        Assert.Equal("T2", Body(stub.Requests[2]).GetProperty("pagination").GetProperty("token").GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"items\":[null]}")]
    [InlineData("{\"items\":[{\"id\":\"e1\"}]}")]
    [InlineData("{\"items\":[{\"id\":\"e1\",\"event\":\"\\ud800\"}]}")]
    public async Task Malformed_response_is_a_protocol_error(string body)
    {
        var (client, _) = WebhookHarness.BuildClient(body: body);

        await Assert.ThrowsAsync<MailgunnerException>(() => client.Logs.ListPageAsync());
    }

    [Fact]
    public async Task A_page_that_points_to_itself_is_not_followed_forever()
    {
        var (client, _) = WebhookHarness.BuildClient(body: Page(Failed, "SAME"));

        await Assert.ThrowsAsync<MailgunnerException>(() => client.Logs.ListPageAsync(pageToken: "SAME"));
    }

    [Fact]
    public async Task Reading_logs_is_retried_although_it_is_a_post()
    {
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK)
        {
            ResponseSelector = i => i == 0 ? (HttpStatusCode.InternalServerError, "{}") : (HttpStatusCode.OK, Page("")),
            RetryAfterSelector = _ => "0",
        };

        await WebhookHarness.BuildClient(stub).Logs.ListPageAsync();

        Assert.Equal(2, stub.Requests.Count);
        Assert.Equal(stub.Requests[0].Body, stub.Requests[1].Body);
    }

    [Fact]
    public async Task Invalid_queries_issue_no_request()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Page(""));
        var now = DateTimeOffset.UnixEpoch;

        await Assert.ThrowsAsync<ArgumentException>(() => client.Logs.ListPageAsync(new LogQuery { PageSize = 101 }));
        await Assert.ThrowsAsync<ArgumentException>(
            () => client.Logs.ListPageAsync(new LogQuery { Start = now.AddDays(1), End = now }));
        Assert.Throws<ArgumentException>(() => new LogFilter("tag", "="));

        Assert.Empty(stub.Requests);
    }
}
