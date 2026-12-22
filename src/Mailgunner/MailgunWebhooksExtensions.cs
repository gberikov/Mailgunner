using Mailgunner.Internal;

namespace Mailgunner;

/// <summary>Convenience operations over <see cref="IMailgunWebhooks"/>.</summary>
public static class MailgunWebhooksExtensions
{
    /// <summary>Mailgun's limit of callback URLs per event type.</summary>
    private const int MaxUrls = 3;

    /// <summary>
    /// Makes sure that Mailgun calls <paramref name="url"/> for every one of the event types: registers what is
    /// missing and changes nothing when all is in place. Other URLs of the same event types are kept, and event
    /// types not listed are left alone. Meant to run at application start.
    /// </summary>
    /// <remarks>
    /// Reading and changing are separate requests. Two instances starting at once can both see a missing
    /// registration, and then the later one may get a <see cref="MailgunnerException"/>; a repeated call settles it.
    /// </remarks>
    /// <param name="webhooks">The webhook operations of the domain.</param>
    /// <param name="url">The absolute <c>http</c> or <c>https</c> callback URL.</param>
    /// <param name="eventTypes">The event types the URL must receive; at least one.</param>
    /// <param name="cancellationToken">A token that cancels the operation.</param>
    /// <returns>The event types the URL was added to; empty when nothing had to change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="webhooks"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The URL is not an absolute http(s) URL, or no valid event type is given. Thrown before any request.</exception>
    /// <exception cref="InvalidOperationException">An event type already has three other URLs. Nothing was changed.</exception>
    /// <exception cref="MailgunnerException">The service returned a non-success response; earlier changes stay.</exception>
    public static async Task<IReadOnlyList<WebhookEventType>> EnsureAsync(
        this IMailgunWebhooks webhooks,
        string url,
        IEnumerable<WebhookEventType> eventTypes,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(webhooks, nameof(webhooks));
        if (!MailgunWebhooks.IsHttpUrl(url))
        {
            throw new ArgumentException("A callback URL must be an absolute http or https URL.", nameof(url));
        }

        var types = eventTypes?.Distinct().ToList();
        if (types is null || types.Count == 0)
        {
            throw new ArgumentException("At least one event type is required.", nameof(eventTypes));
        }

        foreach (var type in types)
        {
            _ = WebhookEventTypes.ToToken(type); // Rejects Unknown and undefined values.
        }

        var target = new Uri(url);
        var existing = await webhooks.ListAsync(cancellationToken).ConfigureAwait(false);
        var missing = new List<(WebhookEventType Type, IReadOnlyList<string> Urls)>();
        foreach (var type in types)
        {
            var urls = existing.FirstOrDefault(r => r.EventType == type)?.Urls ?? Array.Empty<string>();
            if (urls.Any(u => Uri.TryCreate(u, UriKind.Absolute, out var other) && other == target))
            {
                continue;
            }

            if (urls.Count >= MaxUrls)
            {
                throw new InvalidOperationException(
                    $"The event type {type} already has {urls.Count} callback URLs; Mailgun allows {MaxUrls}.");
            }

            missing.Add((type, urls));
        }

        foreach (var (type, urls) in missing)
        {
            if (urls.Count == 0)
            {
                await webhooks.CreateAsync(type, new[] { url }, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await webhooks.UpdateAsync(type, urls.Append(url), cancellationToken).ConfigureAwait(false);
            }
        }

        return missing.ConvertAll(m => m.Type);
    }
}
