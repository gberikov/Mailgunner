namespace Mailgunner.Internal;

/// <summary>
/// Default <see cref="IMailgunWebhooks"/> implementation. Issues the v3 domain-webhook requests over the
/// client's configured <see cref="HttpClient"/> (region base URL + Basic auth) and the
/// trimmed sending domain. Create and update send <c>multipart/form-data</c> (<c>id</c>/<c>url</c>) parts;
/// list, read-one, and delete carry no body. Responses are JSON, deserialized with the source-generated
/// <see cref="WebhookJsonContext"/> and projected to <see cref="WebhookRegistration"/>. Any non-success
/// response surfaces the single <see cref="MailgunnerException"/>.
/// </summary>
internal sealed class MailgunWebhooks : IMailgunWebhooks
{
    /// <summary>Mailgun's limit of callback URLs per event type.</summary>
    private const int MaxUrls = 3;

    private readonly HttpClient _httpClient;
    private readonly string _domain;

    /// <summary>Initializes a new instance of the <see cref="MailgunWebhooks"/> class.</summary>
    /// <param name="httpClient">The configured typed HTTP client (region base URL + Basic auth).</param>
    /// <param name="domain">The sending domain (already trimmed).</param>
    public MailgunWebhooks(HttpClient httpClient, string domain)
    {
        _httpClient = httpClient;
        _domain = domain;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WebhookRegistration>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Get, RootUri()),
            cancellationToken).ConfigureAwait(false);

        return ParseList(status, body);
    }

    private static List<WebhookRegistration> ParseList(int status, string body)
    {
        var dto = MailgunHttp.Deserialize(body, WebhookJsonContext.Default.WebhookListDto, status);
        if (dto?.Webhooks is null)
        {
            throw new MailgunnerException(status, body);
        }

        var result = new List<WebhookRegistration>(dto.Webhooks.Count);
        foreach (var pair in dto.Webhooks)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
            {
                throw new MailgunnerException(status, body);
            }

            // Mailgun's schema allows null for an event that has no webhook.
            if (pair.Value is null)
            {
                continue;
            }

            var urls = pair.Value.Urls ?? throw new MailgunnerException(status, body);
            if (urls.Count == 0)
            {
                continue;
            }

            ValidateResponseUrls(urls, status, body);
            result.Add(new WebhookRegistration(pair.Key, urls));
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<WebhookRegistration> GetAsync(
        WebhookEventType eventType,
        CancellationToken cancellationToken = default)
    {
        var uri = ItemUri(eventType);
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Get, uri),
            cancellationToken).ConfigureAwait(false);

        return ProjectEnvelope(eventType, status, body);
    }

    /// <inheritdoc />
    public async Task<WebhookRegistration> CreateAsync(
        WebhookEventType eventType,
        IEnumerable<string> urls,
        CancellationToken cancellationToken = default)
    {
        var list = ValidateUrls(urls, nameof(urls));
        var token = WebhookEventTypes.ToToken(eventType);

        var content = new MultipartFormDataContent
        {
            { new StringContent(token), "id" },
        };
        foreach (var url in list)
        {
            content.Add(new StringContent(url), "url");
        }

        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Post, RootUri()) { Content = content },
            cancellationToken).ConfigureAwait(false);

        return ProjectEnvelope(eventType, status, body, fallbackUrls: list);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WebhookRegistration>> CreateAsync(
        IEnumerable<WebhookEventType> eventTypes,
        string url,
        CancellationToken cancellationToken = default)
    {
        if (eventTypes is null)
        {
            throw new ArgumentException("At least one event type is required.", nameof(eventTypes));
        }

        var single = ValidateUrls(new[] { url }, nameof(url));

        // Distinct, in first-seen order: a second create for the same event type is rejected by the service.
        var types = new List<WebhookEventType>();
        var seen = new HashSet<WebhookEventType>();
        foreach (var eventType in eventTypes)
        {
            _ = WebhookEventTypes.ToToken(eventType);
            if (seen.Add(eventType))
            {
                types.Add(eventType);
            }
        }

        if (types.Count == 0)
        {
            throw new ArgumentException("At least one event type is required.", nameof(eventTypes));
        }

        var results = new List<WebhookRegistration>(types.Count);
        foreach (var eventType in types)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(await CreateAsync(eventType, single, cancellationToken).ConfigureAwait(false));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WebhookEventType>> EnsureAsync(
        string url,
        IEnumerable<WebhookEventType> eventTypes,
        CancellationToken cancellationToken = default)
    {
        if (!IsHttpUrl(url))
        {
            throw new ArgumentException("A callback URL must be an absolute http or https URL.", nameof(url));
        }

        var types = eventTypes?.Distinct().ToList();
        if (types is null || types.Count == 0)
        {
            throw new ArgumentException("At least one event type is required.", nameof(eventTypes));
        }

        var fields = new List<KeyValuePair<string, string>> { new("url", url) };
        var missing = new List<WebhookEventType>();
        types.ForEach(static type => _ = WebhookEventTypes.ToToken(type)); // Rejects Unknown before any request.

        var existing = await ListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var type in types)
        {
            var urls = existing.FirstOrDefault(r => r.EventType == type)?.Urls ?? Array.Empty<string>();
            if (ContainsUrl(urls, url))
            {
                continue;
            }

            if (urls.Count >= MaxUrls)
            {
                throw new InvalidOperationException(
                    $"The event type {type} already has {urls.Count} callback URLs; Mailgun allows {MaxUrls}.");
            }

            missing.Add(type);
            fields.Add(new("event_types", WebhookEventTypes.ToToken(type)));
        }

        if (missing.Count == 0)
        {
            return missing;
        }

        // v4 adds one URL to event types. The v3 update replaces the whole list, so a read followed by an
        // update would drop a URL registered in between.
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri($"v4/domains/{_domain}/webhooks", UriKind.Relative))
            {
                Content = new FormUrlEncodedContent(fields),
            },
            cancellationToken).ConfigureAwait(false);

        var registered = ParseList(status, body);
        if (!missing.TrueForAll(type => registered.Exists(r => r.EventType == type && ContainsUrl(r.Urls, url))))
        {
            throw new MailgunnerException(status, body);
        }

        return missing;
    }

    /// <inheritdoc />
    public async Task<WebhookRegistration> UpdateAsync(
        WebhookEventType eventType,
        IEnumerable<string> urls,
        CancellationToken cancellationToken = default)
    {
        var list = ValidateUrls(urls, nameof(urls));
        var uri = ItemUri(eventType);

        var content = new MultipartFormDataContent();
        foreach (var url in list)
        {
            content.Add(new StringContent(url), "url");
        }

        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Put, uri) { Content = content },
            cancellationToken).ConfigureAwait(false);

        return ProjectEnvelope(eventType, status, body, fallbackUrls: list);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(
        WebhookEventType eventType,
        CancellationToken cancellationToken = default)
    {
        var uri = ItemUri(eventType);
        await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Delete, uri),
            cancellationToken).ConfigureAwait(false);
    }

    private Uri RootUri() =>
        new Uri($"v3/domains/{_domain}/webhooks", UriKind.Relative);

    private Uri ItemUri(WebhookEventType eventType) =>
        new Uri($"v3/domains/{_domain}/webhooks/{WebhookEventTypes.ToToken(eventType)}", UriKind.Relative);

    /// <summary>
    /// Materializes the supplied URLs, dropping null/blank entries, and requires at least one to remain.
    /// Each remaining URL must be an absolute <c>http</c> or <c>https</c> URI, so an obviously malformed
    /// callback fails fast under the <see cref="ArgumentException"/> contract instead of as a service
    /// rejection; any further service-side validation still surfaces via <see cref="MailgunnerException"/>.
    /// </summary>
    private static List<string> ValidateUrls(
        IEnumerable<string> urls, string paramName)
    {
        if (urls is null)
        {
            throw new ArgumentException("At least one callback URL is required.", paramName);
        }

        var list = new List<string>();
        foreach (var url in urls)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            if (!IsHttpUrl(url))
            {
                throw new ArgumentException(
                    $"A callback URL must be an absolute http or https URL; got '{url}'.", paramName);
            }

            list.Add(url);
        }

        if (list.Count == 0)
        {
            throw new ArgumentException("At least one callback URL is required.", paramName);
        }

        return list;
    }

    /// <summary>
    /// Deserializes a single-webhook envelope and projects it to a <see cref="WebhookRegistration"/>. On a
    /// success response whose body cannot be parsed into a webhook, throws <see cref="MailgunnerException"/>
    /// (mirroring the send path). When <paramref name="fallbackUrls"/> is supplied (create/update), it is
    /// used when the response omits the URL list.
    /// </summary>
    private static WebhookRegistration ProjectEnvelope(
        WebhookEventType eventType,
        int status,
        string body,
        IReadOnlyList<string>? fallbackUrls = null)
    {
        var envelope = MailgunHttp.Deserialize(body, WebhookJsonContext.Default.WebhookEnvelopeDto, status);
        if (envelope?.Webhook is null)
        {
            if (fallbackUrls is not null && !string.IsNullOrWhiteSpace(envelope?.Message))
            {
                return new WebhookRegistration(eventType, fallbackUrls);
            }

            throw new MailgunnerException(status, body);
        }

        var urls = envelope.Webhook.Urls;
        ValidateResponseUrls(urls, status, body);
        return new WebhookRegistration(eventType, urls!);
    }

    /// <summary>
    /// Whether the list has the URL, however its host and default port are spelled. Not <see cref="Uri"/> equality:
    /// that ignores credentials.
    /// </summary>
    private static bool ContainsUrl(IReadOnlyList<string> urls, string url)
    {
        var target = new Uri(url).AbsoluteUri;
        return urls.Any(u => string.Equals(new Uri(u).AbsoluteUri, target, StringComparison.Ordinal));
    }

    private static bool IsHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static void ValidateResponseUrls(List<string>? urls, int status, string body)
    {
        if (urls is null || urls.Count == 0)
        {
            throw new MailgunnerException(status, body);
        }

        foreach (var url in urls)
        {
            if (!IsHttpUrl(url))
            {
                throw new MailgunnerException(status, body);
            }
        }
    }
}
