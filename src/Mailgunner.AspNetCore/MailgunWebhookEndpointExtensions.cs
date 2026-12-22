using System.Text;
using Mailgunner;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Microsoft.AspNetCore.Builder;

/// <summary>Maps an endpoint that receives Mailgun event webhooks.</summary>
public static partial class MailgunWebhookEndpointExtensions
{
    /// <summary>
    /// Mailgun repeats an unanswered webhook for about 8 hours. Whether it signs the repeats anew is not
    /// documented, so the default accepts a signature that is as old as the last repeat.
    /// </summary>
    private static readonly TimeSpan DefaultMaxAge = TimeSpan.FromHours(12);

    /// <summary>
    /// Maps a <c>POST</c> endpoint that reads a Mailgun event webhook, verifies its signature, and calls
    /// <paramref name="handler"/> with the event.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The answer tells Mailgun what to do next: <c>200</c> after the handler has finished; <c>401</c> for a wrong
    /// or old signature, which Mailgun repeats, so that events survive a wrong key in your settings; <c>406</c>
    /// for a body that is not an event, which it does not repeat. An exception from the handler is not caught:
    /// it ends in <c>500</c>, and Mailgun repeats the event.
    /// </para>
    /// <para>
    /// The same event can therefore arrive more than once: skip a <see cref="LogEvent.Id"/> you already have. The
    /// signature is the protection of this endpoint; if your application requires a signed-in user by default,
    /// add <c>AllowAnonymous()</c> to the result.
    /// </para>
    /// </remarks>
    /// <param name="endpoints">The route builder.</param>
    /// <param name="pattern">The route pattern, such as <c>/hooks/mailgun</c>.</param>
    /// <param name="signingKey">
    /// The Mailgun HTTP webhook signing key, not a sending key. For events of subaccounts it can be the key of the
    /// primary account.
    /// </param>
    /// <param name="handler">Handles one verified event.</param>
    /// <param name="maxAge">The largest accepted age of a signature; 12 hours when null.</param>
    /// <returns>A builder for further configuration of the endpoint.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="endpoints"/>, <paramref name="pattern"/> or <paramref name="handler"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="signingKey"/> is null or blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxAge"/> is not positive.</exception>
    public static IEndpointConventionBuilder MapMailgunWebhook(
        this IEndpointRouteBuilder endpoints,
        string pattern,
        string signingKey,
        Func<LogEvent, HttpContext, CancellationToken, Task> handler,
        TimeSpan? maxAge = null)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(handler);
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            // The key itself is never part of the message.
            throw new ArgumentException("A webhook signing key is required.", nameof(signingKey));
        }

        var age = maxAge ?? DefaultMaxAge;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(age, TimeSpan.Zero, nameof(maxAge));

        RequestDelegate endpoint = context => ReceiveAsync(context, signingKey, handler, age);
        return endpoints.MapPost(pattern, endpoint).WithMetadata(new BodySizeLimit());
    }

    private static async Task ReceiveAsync(
        HttpContext context,
        string signingKey,
        Func<LogEvent, HttpContext, CancellationToken, Task> handler,
        TimeSpan maxAge)
    {
        string body;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
        }

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Mailgunner.AspNetCore.Webhook");
        if (!MailgunWebhook.TryParse(body, out var webhook))
        {
            LogNotAnEvent(logger);
            context.Response.StatusCode = StatusCodes.Status406NotAcceptable;
            return;
        }

        var clock = context.RequestServices.GetService<TimeProvider>();
        var fields = webhook.Signature;
        if (!MailgunWebhookSignature.Verify(signingKey, fields.Timestamp, fields.Token, fields.Signature, maxAge, clock)
            && !MailgunWebhookSignature.Verify(signingKey, fields.Timestamp, fields.Token, fields.ParentSignature, maxAge, clock))
        {
            LogNotAuthentic(logger);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await handler(webhook.Event, context, context.RequestAborted).ConfigureAwait(false);
    }

    // Neither message has data from the request: it is unverified, and an address is personal data.
    [LoggerMessage(1, LogLevel.Warning, "A request to the Mailgun webhook endpoint is not an event; answered 406.")]
    private static partial void LogNotAnEvent(ILogger logger);

    [LoggerMessage(2, LogLevel.Warning, "A Mailgun webhook has a wrong or old signature; answered 401. If this repeats, check the webhook signing key.")]
    private static partial void LogNotAuthentic(ILogger logger);

    /// <summary>Anyone can post here before the signature is checked, so the body is limited to 1 MB.</summary>
    private sealed class BodySizeLimit : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => 1024 * 1024;
    }
}
