using Xunit;

namespace Mailgunner.Tests.WebhookManagement;

/// <summary>
/// A consumer hand-writing a test double for <see cref="IMailgunWebhooks"/> must be able to build the
/// registrations it returns, so the constructor is part of the public surface.
/// </summary>
public class WebhookRegistrationConstructionTests
{
    [Fact]
    public void Registration_is_publicly_constructible()
    {
        Assert.Contains(typeof(WebhookRegistration).GetConstructors(), c => c.IsPublic);
    }

    [Fact]
    public void Registration_exposes_the_supplied_event_type_and_urls()
    {
        var urls = new[] { "https://a", "https://b" };

        var registration = new WebhookRegistration(WebhookEventType.Clicked, urls);

        Assert.Equal(WebhookEventType.Clicked, registration.EventType);
        Assert.Equal(urls, registration.Urls);
    }

    [Fact]
    public void Registration_rejects_null_urls()
    {
        Assert.Throws<ArgumentNullException>(() => new WebhookRegistration(WebhookEventType.Clicked, null!));
    }

    [Fact]
    public void Registrations_with_the_same_event_and_urls_are_equal_by_value()
    {
        var first = new WebhookRegistration(WebhookEventType.Delivered, new List<string> { "https://a.example/" });
        var second = new WebhookRegistration("delivered", new List<string> { "https://a.example/" });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, new WebhookRegistration(WebhookEventType.Delivered, new List<string> { "https://b.example/" }));
        Assert.NotEqual(first, new WebhookRegistration(WebhookEventType.Opened, new List<string> { "https://a.example/" }));
    }

    [Fact]
    public void A_null_url_does_not_break_hashing()
    {
        var urls = new string[] { null! };

        Assert.Equal(
            new WebhookRegistration(WebhookEventType.Delivered, urls).GetHashCode(),
            new WebhookRegistration(WebhookEventType.Delivered, urls).GetHashCode());
    }
}
