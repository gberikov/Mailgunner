using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mailgunner.Tests.Webhooks;

/// <summary>Calls the mapped endpoint directly, without a server, so the suite stays off the network.</summary>
public class WebhookEndpointTests
{
    private const string Event = "{\"event\":\"delivered\",\"id\":\"e1\",\"recipient\":\"a@example.com\"}";

    private static readonly DateTimeOffset Signed =
        DateTimeOffset.FromUnixTimeSeconds(long.Parse(WebhookTestVectors.Timestamp, System.Globalization.CultureInfo.InvariantCulture));

    private static readonly string Signature =
        WebhookTestVectors.Sign(WebhookTestVectors.SigningKey, WebhookTestVectors.Timestamp, WebhookTestVectors.Token);

    private readonly List<MailgunWebhook> _received = new();

    private static string Body(string signature, string? parent = null) =>
        "{\"signature\":{\"timestamp\":\"" + WebhookTestVectors.Timestamp + "\",\"token\":\"" + WebhookTestVectors.Token
        + "\",\"signature\":\"" + signature + "\"" + (parent is null ? "" : ",\"parent-signature\":\"" + parent + "\"")
        + "},\"event-data\":" + Event + "}";

    private RouteEndpoint Map(
        WebApplication app, TimeSpan? maxAge = null, Func<MailgunWebhook, HttpContext, CancellationToken, Task>? handler = null)
    {
        app.MapMailgunWebhook("/hooks/mailgun", WebhookTestVectors.SigningKey, handler ?? ((hook, _, _) =>
        {
            _received.Add(hook);
            return Task.CompletedTask;
        }), maxAge);
        return (RouteEndpoint)((IEndpointRouteBuilder)app).DataSources.Single().Endpoints.Single();
    }

    private async Task<int> PostAsync(
        string body, TimeSpan age, TimeSpan? maxAge = null, Func<MailgunWebhook, HttpContext, CancellationToken, Task>? handler = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddSingleton<TimeProvider>(new FixedClock(Signed + age));
        await using var app = builder.Build();
        var context = new DefaultHttpContext { RequestServices = app.Services };
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));

        await Map(app, maxAge, handler).RequestDelegate!(context);

        return context.Response.StatusCode;
    }

    [Fact]
    public async Task Verified_event_reaches_the_handler()
    {
        Assert.Equal(200, await PostAsync(Body(Signature), TimeSpan.FromSeconds(1)));

        var hook = Assert.Single(_received);
        Assert.Equal(WebhookTestVectors.Token, hook.Signature.Token); // for the handler's own replay check
        var e = hook.Event;
        Assert.Equal(MailgunEventNames.Delivered, e.Event);
        Assert.Equal("a@example.com", e.Recipient);
    }

    [Fact]
    public async Task Primary_account_key_verifies_a_subaccounts_event()
    {
        Assert.Equal(200, await PostAsync(Body(new string('0', 64), parent: Signature), TimeSpan.Zero));
        Assert.Single(_received);
    }

    [Fact]
    public async Task Forged_or_unsigned_event_does_not_reach_the_handler()
    {
        Assert.Equal(401, await PostAsync(Body(new string('0', 64)), TimeSpan.Zero));
        Assert.Equal(401, await PostAsync(Body(new string('0', 64), parent: new string('1', 64)), TimeSpan.Zero));
        Assert.Equal(401, await PostAsync(Event, TimeSpan.Zero));
        Assert.Empty(_received);
    }

    [Fact]
    public async Task Repeats_over_eight_hours_are_accepted_and_older_signatures_are_not()
    {
        Assert.Equal(200, await PostAsync(Body(Signature), TimeSpan.FromHours(9)));
        Assert.Equal(401, await PostAsync(Body(Signature), TimeSpan.FromHours(13)));
        Assert.Equal(401, await PostAsync(Body(Signature), TimeSpan.FromMinutes(6), maxAge: TimeSpan.FromMinutes(5)));
        Assert.Single(_received);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("{}")]
    public async Task Body_that_is_not_an_event_is_not_asked_for_again(string body)
    {
        Assert.Equal(406, await PostAsync(body, TimeSpan.Zero));
        Assert.Empty(_received);
    }

    [Fact]
    public async Task Handler_failure_is_not_swallowed()
    {
        // Otherwise Mailgun would get 200 and never send the event again.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => PostAsync(Body(Signature), TimeSpan.Zero, handler: (_, _, _) => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task Endpoint_takes_only_small_posts()
    {
        await using var app = WebApplication.CreateSlimBuilder().Build();
        var endpoint = Map(app);

        Assert.Equal("POST", Assert.Single(endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods));
        Assert.Equal(1024 * 1024, endpoint.Metadata.GetRequiredMetadata<IRequestSizeLimitMetadata>().MaxRequestBodySize);
    }

    [Fact]
    public async Task Invalid_settings_fail_when_mapping()
    {
        await using var app = WebApplication.CreateSlimBuilder().Build();
        static Task Handler(MailgunWebhook w, HttpContext c, CancellationToken t) => Task.CompletedTask;

        Assert.Throws<ArgumentException>(() => app.MapMailgunWebhook("/h", " ", Handler));
        Assert.Throws<ArgumentOutOfRangeException>(() => app.MapMailgunWebhook("/h", "key", Handler, TimeSpan.Zero));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
