using System.Runtime.CompilerServices;

namespace Mailgunner.Internal;

/// <summary>
/// Default <see cref="IMailgunLogs"/> implementation. The endpoint is account-wide and takes its query as
/// a JSON POST body; it only reads, so it is not marked as a send and follows the full retry policy.
/// </summary>
internal sealed class MailgunLogs : IMailgunLogs
{
    private const int MaxPageSize = 100;

    private readonly HttpClient _httpClient;
    private readonly string _domain;

    /// <summary>Initializes a new instance of the <see cref="MailgunLogs"/> class.</summary>
    /// <param name="httpClient">The configured typed HTTP client (region base URL + Basic auth).</param>
    /// <param name="domain">The sending domain, trimmed but not percent-encoded: it goes into the JSON body.</param>
    public MailgunLogs(HttpClient httpClient, string domain)
    {
        _httpClient = httpClient;
        _domain = domain;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<LogEvent> ListAsync(
        LogQuery? query = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Built once: a query changed during enumeration must not mix two result sets.
        var request = BuildRequest(query);
        while (true)
        {
            var page = await FetchAsync(request, cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                yield return item;
            }

            if (!page.HasMore)
            {
                yield break;
            }

            cancellationToken.ThrowIfCancellationRequested();
            request.Pagination.Token = page.NextToken;
        }
    }

    /// <inheritdoc />
    public async Task<LogPage> ListPageAsync(
        LogQuery? query = null, string? pageToken = null, CancellationToken cancellationToken = default)
    {
        var request = BuildRequest(query);
        request.Pagination.Token = string.IsNullOrEmpty(pageToken) ? null : pageToken;
        return await FetchAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LogPage> FetchAsync(LogsRequestDto request, CancellationToken cancellationToken)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(request, LogJsonContext.Default.LogsRequestDto);
        var (status, body) = await MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(HttpMethod.Post, new Uri("v1/analytics/logs", UriKind.Relative))
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            },
            cancellationToken).ConfigureAwait(false);

        var dto = MailgunHttp.Deserialize(body, LogJsonContext.Default.LogsResponseDto, status);
        if (dto?.Items is null)
        {
            throw new MailgunnerException(status, body);
        }

        var items = new List<LogEvent>(dto.Items.Count);
        foreach (var item in dto.Items)
        {
            if (string.IsNullOrWhiteSpace(item?.Id) || string.IsNullOrWhiteSpace(item!.Event))
            {
                throw new MailgunnerException(status, body);
            }

            items.Add(Project(item));
        }

        var page = new LogPage(items, dto.Pagination?.Next);
        if (page.HasMore && string.Equals(page.NextToken, request.Pagination.Token, StringComparison.Ordinal))
        {
            throw new MailgunnerException(status, body); // The page points to itself: following it never ends.
        }

        return page;
    }

    private LogsRequestDto BuildRequest(LogQuery? query)
    {
        query ??= new LogQuery();
        if (query.PageSize is < 1 or > MaxPageSize)
        {
            throw new ArgumentException($"PageSize must be between 1 and {MaxPageSize}.", nameof(query));
        }

        if (query.Start > query.End)
        {
            throw new ArgumentException("Start must not be later than End.", nameof(query));
        }

        var filter = new LogFilterGroupDto();
        if (!query.AllDomains)
        {
            filter.And.Add(Condition("domain", "=", _domain));
        }

        if (!string.IsNullOrWhiteSpace(query.MessageId))
        {
            filter.And.Add(Condition("message_id", "=", query.MessageId!.Trim().TrimStart('<').TrimEnd('>')));
        }

        if (!string.IsNullOrWhiteSpace(query.Recipient))
        {
            filter.And.Add(Condition("recipient", "=", query.Recipient!.Trim()));
        }

        foreach (var extra in query.Filters)
        {
            if (extra is null)
            {
                throw new ArgumentException("A filter must not be null.", nameof(query));
            }

            filter.And.Add(Condition(extra.Attribute, extra.Comparator, extra.Values.ToArray()));
        }

        return new LogsRequestDto
        {
            Start = Format(query.Start),
            End = Format(query.End),
            Events = query.Events.Count > 0 ? query.Events.ToList() : null,
            Filter = filter.And.Count > 0 ? filter : null,
            Pagination = new LogsRequestPaginationDto
            {
                Sort = query.OldestFirst ? "timestamp:asc" : "timestamp:desc",
                Limit = query.PageSize,
            },
        };
    }

    private static string? Format(DateTimeOffset? value) =>
        value is DateTimeOffset instant ? MailgunOptionsContent.FormatRfc2822(instant) : null;

    private static LogFilterDto Condition(string attribute, string comparator, params string[] values) => new()
    {
        Attribute = attribute,
        Comparator = comparator,
        Values = values.Select(static v => new LogFilterValueDto { Label = v, Value = v }).ToList(),
    };

    private static LogEvent Project(LogEventDto dto)
    {
        var headers = dto.Message?.Headers;
        return new LogEvent
        {
            Id = dto.Id!,
            Event = dto.Event!,
            Timestamp = SuppressionTime.Parse(dto.Timestamp),
            Domain = dto.Domain?.Name,
            Recipient = dto.Recipient,
            RecipientProvider = dto.RecipientProvider,
            MessageId = headers?.MessageId,
            From = headers?.From,
            To = headers?.To,
            Subject = headers?.Subject,
            Tags = dto.Tags ?? (IReadOnlyList<string>)Array.Empty<string>(),
            UserVariables = dto.UserVariables,
            TemplateName = dto.Template?.Name,
            Severity = dto.Severity,
            Reason = dto.Reason,
            DeliveryStatus = dto.DeliveryStatus is { } delivery ? Project(delivery) : null,
            StorageKey = dto.Storage?.Key,
            StorageUrls = dto.Storage?.Url ?? (IReadOnlyList<string>)Array.Empty<string>(),
            Url = dto.Url,
            Ip = dto.Ip,
            Country = dto.Geolocation?.Country,
            Region = dto.Geolocation?.Region,
            City = dto.Geolocation?.City,
            Client = dto.Client is { } client ? Project(client) : null,
        };
    }

    private static LogDeliveryStatus Project(LogDeliveryStatusDto dto) => new()
    {
        Code = dto.Code,
        EnhancedCode = dto.EnhancedCode,
        Message = dto.Message,
        Description = dto.Description,
        BounceType = dto.BounceType,
        AttemptNumber = dto.AttemptNumber,
        RetrySeconds = dto.RetrySeconds,
        MxHost = dto.MxHost,
    };

    private static LogClient Project(LogClientDto dto) => new()
    {
        Name = dto.Name,
        Type = dto.Type,
        OperatingSystem = dto.OperatingSystem,
        DeviceType = dto.DeviceType,
        UserAgent = dto.UserAgent,
        Bot = dto.Bot,
    };
}
