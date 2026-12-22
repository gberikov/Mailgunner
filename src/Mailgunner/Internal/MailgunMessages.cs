namespace Mailgunner.Internal;

/// <summary>Default <see cref="IMailgunMessages"/> implementation over the client's configured <see cref="HttpClient"/>.</summary>
internal sealed class MailgunMessages : IMailgunMessages
{
    private readonly HttpClient _httpClient;
    private readonly string _domain;

    /// <summary>Initializes a new instance of the <see cref="MailgunMessages"/> class.</summary>
    /// <param name="httpClient">The configured typed HTTP client (region base URL + Basic auth).</param>
    /// <param name="domain">The sending domain (already trimmed and percent-encoded).</param>
    public MailgunMessages(HttpClient httpClient, string domain)
    {
        _httpClient = httpClient;
        _domain = domain;
    }

    /// <inheritdoc />
    public async Task<StoredMessage> GetStoredAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient, new HttpRequestMessage(HttpMethod.Get, StoredUri(storageKey)), cancellationToken)
            .ConfigureAwait(false);

        var dto = MailgunHttp.Deserialize(body, MessageJsonContext.Default.StoredMessageDto, status);
        if (dto?.Headers is null)
        {
            throw new MailgunnerException(status, body);
        }

        var headers = new List<KeyValuePair<string, string>>(dto.Headers.Count);
        foreach (var header in dto.Headers)
        {
            if (header is not { Count: 2 })
            {
                throw new MailgunnerException(status, body);
            }

            headers.Add(new KeyValuePair<string, string>(header[0], header[1]));
        }

        return new StoredMessage
        {
            From = dto.From,
            To = dto.To,
            Subject = dto.Subject,
            MessageId = dto.MessageId,
            Sender = dto.Sender,
            Recipients = dto.Recipients,
            BodyPlain = dto.BodyPlain,
            BodyHtml = dto.BodyHtml,
            StrippedText = dto.StrippedText,
            StrippedHtml = dto.StrippedHtml,
            StrippedSignature = dto.StrippedSignature,
            TemplateName = dto.TemplateName,
            TemplateVariables = dto.TemplateVariables,
            Headers = headers,
        };
    }

    /// <inheritdoc />
    public async Task<SendResult> ResendAsync(
        string storageKey, IEnumerable<EmailAddress> recipients, CancellationToken cancellationToken = default)
    {
        var uri = StoredUri(storageKey);
        Guard.NotNull(recipients, nameof(recipients));
        var to = recipients.ToList();
        if (!MailgunMessageContent.HasAnyRecipient(to))
        {
            throw new ArgumentException("At least one recipient is required.", nameof(recipients));
        }

        using var content = new MultipartFormDataContent();
        foreach (var recipient in to)
        {
            MailgunMessageContent.AddRecipient(content, "to", recipient);
        }

        return await MailgunHttp.SendMessageAsync(_httpClient, uri, content, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SendingQueues> GetQueuesAsync(CancellationToken cancellationToken = default)
    {
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri($"v3/domains/{_domain}/sending_queues", UriKind.Relative)),
            cancellationToken).ConfigureAwait(false);

        var dto = MailgunHttp.Deserialize(body, MessageJsonContext.Default.SendingQueuesDto, status);
        if (dto?.Regular is null || dto.Scheduled is null)
        {
            throw new MailgunnerException(status, body);
        }

        return new SendingQueues { Regular = Project(dto.Regular), Scheduled = Project(dto.Scheduled) };
    }

    /// <inheritdoc />
    public async Task DeleteQueuedAsync(MailgunStorageHost host, CancellationToken cancellationToken = default)
    {
        // A closed set of hosts: the request carries the API key, so the host must never be free text.
        var name = host switch
        {
            MailgunStorageHost.UsEast4 => "storage-us-east4",
            MailgunStorageHost.UsWest1 => "storage-us-west1",
            MailgunStorageHost.EuropeWest1 => "storage-europe-west1",
            _ => throw new ArgumentOutOfRangeException(nameof(host), host, "Unknown Mailgun storage host."),
        };

        await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Delete, new Uri($"https://{name}.api.mailgun.net/v3/{_domain}/envelopes")),
            cancellationToken).ConfigureAwait(false);
    }

    private Uri StoredUri(string storageKey) => new(
        $"v3/domains/{_domain}/messages/{MailgunHttp.PathSegment(storageKey, nameof(storageKey))}", UriKind.Relative);

    private static SendingQueueStatus Project(SendingQueueDto dto) => new()
    {
        IsDisabled = dto.IsDisabled,
        DisabledUntil = SuppressionTime.Parse(dto.Disabled?.Until),
        DisabledReason = dto.Disabled?.Reason,
    };
}
