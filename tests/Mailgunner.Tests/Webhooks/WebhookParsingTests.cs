using Xunit;

namespace Mailgunner.Tests.Webhooks;

/// <summary>Bodies follow Mailgun's documented payloads; none was captured from a live account.</summary>
public class WebhookParsingTests
{
    private const string FailedEvent = """
        {
          "event": "failed", "id": "G9Bn5sl1TC6nu79C8C0bwg", "timestamp": 1521233195.375624,
          "log-level": "error", "severity": "permanent", "reason": "bounce",
          "recipient": "alice@example.com", "recipient-domain": "example.com", "recipient-provider": "Other",
          "domain": { "name": "mg.example.com" },
          "tags": ["conf-invite", "conf"], "campaigns": [],
          "user-variables": { "tx": "a1b2", "attempt": 2, "nested": { "x": 1 } },
          "delivery-status": {
            "attempt-no": 1, "code": 550, "enhanced-code": "5.1.1", "bounce-type": "hard",
            "message": "5.1.1 No such user", "description": "", "mx-host": "mx.example.com",
            "retry-seconds": null, "session-seconds": 0.43
          },
          "message": {
            "headers": { "to": "Алиса <alice@example.com>", "message-id": "1@mg.example.com", "from": "noreply@mg.example.com", "subject": "Итоги" },
            "attachments": [], "size": 111
          },
          "storage": { "url": "https://storage-europe-west1.api.mailgun.net/v3/x", "key": "KEY" }
        }
        """;

    private static MailgunWebhook Parse(string json)
    {
        Assert.True(MailgunWebhook.TryParse(json, out var webhook));
        return webhook;
    }

    private static string Signed(string eventJson) => $$"""
        {
          "signature": {
            "timestamp": "{{WebhookTestVectors.Timestamp}}", "token": "{{WebhookTestVectors.Token}}",
            "signature": "{{WebhookTestVectors.Sign(WebhookTestVectors.SigningKey, WebhookTestVectors.Timestamp, WebhookTestVectors.Token)}}"
          },
          "event-data": {{eventJson}}
        }
        """;

    private static bool Verify(MailgunWebhook webhook) => MailgunWebhookSignature.Verify(
        WebhookTestVectors.SigningKey, webhook.Signature.Timestamp, webhook.Signature.Token, webhook.Signature.Signature);

    [Fact]
    public void Failed_event_is_read_and_its_signature_verifies()
    {
        var webhook = Parse(Signed(FailedEvent));

        Assert.True(Verify(webhook));
        Assert.Null(webhook.Signature.ParentSignature);

        var e = webhook.Event;
        Assert.Equal("failed", e.Event);
        Assert.Equal("G9Bn5sl1TC6nu79C8C0bwg", e.Id);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1521233195).AddTicks(3756240), e.Timestamp);
        Assert.Equal("permanent", e.Severity);
        Assert.Equal("bounce", e.Reason);
        Assert.Equal("alice@example.com", e.Recipient);
        Assert.Equal("Other", e.RecipientProvider);
        Assert.Equal("mg.example.com", e.Domain);
        Assert.Equal("conf-invite,conf", string.Join(",", e.Tags));
        Assert.Equal("1@mg.example.com", e.MessageId);
        Assert.Equal("noreply@mg.example.com", e.From);
        Assert.Equal("Алиса <alice@example.com>", e.To);
        Assert.Equal("Итоги", e.Subject);
        Assert.Equal("KEY", e.StorageKey);
        Assert.Equal("https://storage-europe-west1.api.mailgun.net/v3/x", Assert.Single(e.StorageUrls));
        Assert.Null(e.Client);

        var delivery = e.DeliveryStatus!;
        Assert.Equal(550, delivery.Code);
        Assert.Equal("5.1.1", delivery.EnhancedCode);
        Assert.Equal("5.1.1 No such user", delivery.Message);
        Assert.Equal("hard", delivery.BounceType);
        Assert.Equal(1, delivery.AttemptNumber);
        Assert.Null(delivery.RetrySeconds);
        Assert.Equal("mx.example.com", delivery.MxHost);
    }

    [Fact]
    public void User_variables_are_a_dictionary()
    {
        var variables = Parse(Signed(FailedEvent)).Event.UserVariables;

        Assert.Equal(3, variables.Count);
        Assert.Equal("a1b2", variables["tx"]);
        Assert.Equal("2", variables["attempt"]);
        Assert.Equal("""{ "x": 1 }""", variables["nested"]);
    }

    [Fact]
    public void Clicked_event_has_the_link_the_client_and_the_place()
    {
        var e = Parse(Signed("""
            {
              "event": "clicked", "id": "c1", "timestamp": 1529006854.329574, "recipient": "alice@example.com",
              "url": "https://example.com/a?b=1", "ip": "192.0.2.1", "tags": null,
              "geolocation": { "country": "KZ", "region": "ALA", "city": "Almaty" },
              "client-info": { "client-type": "browser", "client-os": "Linux", "device-type": "desktop", "client-name": "Chrome", "user-agent": "Mozilla/5.0", "bot": "" }
            }
            """)).Event;

        Assert.Equal("https://example.com/a?b=1", e.Url);
        Assert.Equal("192.0.2.1", e.Ip);
        Assert.Equal(("KZ", "ALA", "Almaty"), (e.Country, e.Region, e.City));
        Assert.Equal("Chrome", e.Client!.Name);
        Assert.Equal("browser", e.Client.Type);
        Assert.Equal("Linux", e.Client.OperatingSystem);
        Assert.Equal("desktop", e.Client.DeviceType);
        Assert.Equal("Mozilla/5.0", e.Client.UserAgent);
        Assert.Empty(e.Tags);
        Assert.Null(e.DeliveryStatus);
    }

    [Fact]
    public void Stored_event_json_parses_again_but_is_never_authentic()
    {
        var first = Parse(Signed(FailedEvent));

        var again = Parse(first.Event.Json);

        Assert.Equal(FailedEvent, first.Event.Json);
        Assert.Equal(first.Event.Id, again.Event.Id);
        Assert.Equal(first.Event.UserVariables, again.Event.UserVariables);
        Assert.Null(again.Signature.Signature);
        Assert.False(Verify(again));
    }

    [Fact]
    public void Signature_next_to_a_bare_event_is_not_a_signature()
    {
        var webhook = Parse(Signed(FailedEvent).Replace("\"event-data\":", "\"event\":\"failed\",\"id\":\"1\",\"x\":", StringComparison.Ordinal));

        Assert.Null(webhook.Signature.Token);
        Assert.False(Verify(webhook));
    }

    [Fact]
    public void Unknown_event_keeps_its_name()
    {
        Assert.Equal("teleported", Parse(Signed("""{"event":"teleported","id":"1"}""")).Event.Event);
    }

    [Fact]
    public void Rejected_event_takes_the_reason_from_its_reject_object()
    {
        Assert.Equal("Sandbox", Parse("""{"event":"rejected","id":"1","reject":{"reason":"Sandbox"}}""").Event.Reason);
    }

    [Fact]
    public void Parent_signature_and_a_numeric_timestamp_are_read()
    {
        var signature = Parse("""
            {"signature":{"timestamp":1529006854,"token":"t","signature":"s","parent-signature":"p"},"event-data":{"event":"opened","id":"1"}}
            """).Signature;

        Assert.Equal("1529006854", signature.Timestamp);
        Assert.Equal("p", signature.ParentSignature);
    }

    [Theory]
    [InlineData("\"recipient\":{}")]
    [InlineData("\"tags\":[null,5,{}]")]
    [InlineData("\"tags\":\"one\"")]
    [InlineData("\"timestamp\":\"soon\"")]
    [InlineData("\"timestamp\":1e27")]
    [InlineData("\"timestamp\":-1")]
    [InlineData("\"timestamp\":1e400")]
    [InlineData("\"timestamp\":253402300800")]
    [InlineData("\"delivery-status\":[]")]
    [InlineData("\"delivery-status\":{\"code\":\"abc\",\"attempt-no\":99999999999}")]
    [InlineData("\"user-variables\":[]")]
    [InlineData("\"user-variables\":\"not json\"")]
    [InlineData("\"user-variables\":\"[1]\"")]
    [InlineData("\"message\":\"x\",\"geolocation\":1,\"client-info\":\"y\",\"storage\":[],\"domain\":\"z\"")]
    public void Unexpected_optional_values_do_not_lose_the_event(string field)
    {
        var webhook = Parse($$"""{"event":"failed","id":"1",{{field}}}""");

        Assert.Equal("failed", webhook.Event.Event);
        Assert.Null(webhook.Event.Timestamp);
        Assert.Empty(webhook.Event.UserVariables);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("{\"event\":\"failed\"}")]
    [InlineData("{\"id\":\"1\"}")]
    [InlineData("{\"event\":\" \",\"id\":\"1\"}")]
    [InlineData("{\"event-data\":[],\"signature\":{}}")]
    [InlineData("{\"event-data\":null,\"event\":\"delivered\",\"id\":\"1\"}")]
    [InlineData("{\"event\":123,\"id\":\"1\"}")]
    [InlineData("{\"event\":\"delivered\",\"id\":1}")]
    [InlineData("{\"event\":\"failed\",\"id\":\"1\"")]
    [InlineData("{\"event\":\"failed\",\"id\":\"\\ud800\"}")]
    [InlineData("{\"event\":\"failed\",\"id\":\"1\",\"user-variables\":{\"\\ud800\":\"x\"}}")]
    public void Malformed_body_returns_false_without_throwing(string? json)
    {
        Assert.False(MailgunWebhook.TryParse(json, out var webhook));
        Assert.Null(webhook);
    }

    [Fact]
    public void Raw_lone_surrogate_and_deep_nesting_return_false()
    {
        // Not InlineData: a lone surrogate does not survive test case serialization.
        Assert.False(MailgunWebhook.TryParse("{\"event\":\"failed\",\"id\":\"" + '\ud800' + "\"}", out _));
        Assert.False(MailgunWebhook.TryParse(new string('[', 10_000), out _));
    }

    [Fact]
    public void Event_from_an_event_data_wrapper_does_not_mix_with_root_fields()
    {
        // Only the wrapped event counts: a root-level "id"/"event" must not stand in for a missing one.
        Assert.False(MailgunWebhook.TryParse("""{"event":"failed","id":"1","event-data":{"event":"opened"}}""", out _));
    }
}
