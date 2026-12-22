using Mailgunner.Internal;
using Microsoft.Extensions.Options;

namespace Mailgunner;

/// <summary>
/// Default <see cref="IMailgunnerClient"/> implementation. Constructed by the HTTP client
/// factory as a typed client whose underlying <see cref="HttpClient"/> is
/// pre-configured with the regional base URL and HTTP Basic authentication.
/// </summary>
internal sealed class MailgunnerClient : IMailgunnerClient
{
    /// <summary>The sending domain, trimmed and percent-encoded for use in request paths.</summary>
    private readonly string _domain;

    /// <summary>
    /// Initializes a new instance of the <see cref="MailgunnerClient"/> class.
    /// </summary>
    /// <param name="httpClient">The configured typed HTTP client.</param>
    /// <param name="options">The configured Mailgunner options supplying the sending domain, trimmed and percent-encoded for use in request paths.</param>
    public MailgunnerClient(HttpClient httpClient, IOptions<MailgunnerOptions> options)
    {
        Guard.NotNull(options, nameof(options));
        HttpClient = httpClient;
        _domain = Uri.EscapeDataString(options.Value.Domain.Trim());
        Suppressions = new MailgunSuppressions(HttpClient, _domain);
        Webhooks = new MailgunWebhooks(HttpClient, _domain);
        Messages = new MailgunMessages(HttpClient, _domain);
        Logs = new MailgunLogs(HttpClient, options.Value.Domain.Trim());
        Templates = new MailgunTemplates(HttpClient, _domain);
    }

    /// <inheritdoc />
    public IMailgunSuppressions Suppressions { get; }

    /// <inheritdoc />
    public IMailgunWebhooks Webhooks { get; }

    /// <inheritdoc />
    public IMailgunMessages Messages { get; }

    /// <inheritdoc />
    public IMailgunLogs Logs { get; }

    /// <inheritdoc />
    public IMailgunTemplates Templates { get; }

    /// <summary>
    /// Gets the configured typed HTTP client backing this client. Exposed to the test project
    /// (via <c>InternalsVisibleTo</c>) so routing and authentication can be asserted; not part
    /// of the public surface.
    /// </summary>
    internal HttpClient HttpClient { get; }

    /// <inheritdoc />
    public async Task<SendResult> SendAsync(
        MailgunMessage message,
        CancellationToken cancellationToken = default)
    {
        using var content = MailgunMessageContent.Build(message);
        return await SendContentAsync("messages", content, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SendResult> SendMimeAsync(
        MailgunMimeMessage message,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(message, nameof(message));
        if (!MailgunMessageContent.HasAnyRecipient(message.To))
        {
            throw new ArgumentException("At least one recipient is required.", nameof(message));
        }

        using var content = new MultipartFormDataContent();
        foreach (var recipient in message.To)
        {
            MailgunMessageContent.AddRecipient(content, "to", recipient);
        }

        MailgunOptionsContent.AddFile(content, "message", message.Mime);
        MailgunOptionsContent.Append(
            content, message.Options, Array.Empty<MailgunFile>(), Array.Empty<MailgunFile>(), replyTo: null);
        return await SendContentAsync("messages.mime", content, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SendResult>> SendBatchAsync(
        MailgunBatchMessage message,
        CancellationToken cancellationToken = default)
    {
        MailgunBatchContent.Validate(message);

        var results = new List<SendResult>();
        string? templateVariables = null;

        var chunkIndex = 0;
        foreach (var chunk in MailgunBatchContent.Chunk(message.Recipients, MailgunBatchContent.MaxRecipientsPerRequest))
        {
            var requestStarted = false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                templateVariables ??= MailgunMessageContent.SerializeTemplateVariables(message.TemplateVariables);
                using var content = MailgunBatchContent.BuildChunk(message, chunk, templateVariables);
                cancellationToken.ThrowIfCancellationRequested();
                requestStarted = true;
                results.Add(await SendContentAsync("messages", content, cancellationToken).ConfigureAwait(false));
            }
            catch (MailgunnerException ex)
            {
                ex.SetBatchProgress(chunkIndex, results);
                BatchSendProgress.Attach(ex, chunkIndex, results, requestStarted);
                throw;
            }
            catch (Exception ex)
            {
                BatchSendProgress.Attach(ex, chunkIndex, results, requestStarted);
                throw;
            }

            chunkIndex++;
        }

        return results;
    }

    private Task<SendResult> SendContentAsync(
        string endpoint, HttpContent content, CancellationToken cancellationToken) =>
        MailgunHttp.SendMessageAsync(
            HttpClient, new Uri($"v3/{_domain}/{endpoint}", UriKind.Relative), content, cancellationToken);
}
