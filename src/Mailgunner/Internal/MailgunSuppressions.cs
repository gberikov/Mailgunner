namespace Mailgunner.Internal;

/// <summary>
/// Default <see cref="IMailgunSuppressions"/> implementation. Constructs the typed
/// <see cref="MailgunSuppressionList{TEntry, TDto}"/> instances over the client's configured
/// <see cref="HttpClient"/> and sending domain, supplying each with its list segment,
/// DTO-to-model projection, add-body factory, and source-generated JSON metadata.
/// </summary>
internal sealed class MailgunSuppressions : IMailgunSuppressions
{
    /// <summary>The Mailgun-documented maximum number of add entries accepted per JSON-array request.</summary>
    private const int MaxAddPerRequest = 1000;

    /// <summary>Initializes a new instance of the <see cref="MailgunSuppressions"/> class.</summary>
    /// <param name="httpClient">The configured typed HTTP client (region base URL + Basic auth).</param>
    /// <param name="domain">The sending domain (already trimmed).</param>
    public MailgunSuppressions(HttpClient httpClient, string domain)
    {
        Bounces = new MailgunSuppressionList<Bounce, BounceDto>(
            httpClient, domain, "bounces", ProjectBounce,
            static entries => JsonArray(entries, ToAddBounce, SuppressionJsonContext.Default.ListAddBounceDto),
            MaxAddPerRequest, static b => b.Address,
            SuppressionJsonContext.Default.PageDtoBounceDto,
            SuppressionJsonContext.Default.BounceDto);

        Unsubscribes = new MailgunSuppressionList<Unsubscribe, UnsubscribeDto>(
            httpClient, domain, "unsubscribes", ProjectUnsubscribe,
            static entries => JsonArray(entries, ToAddUnsubscribe, SuppressionJsonContext.Default.ListAddUnsubscribeDto),
            MaxAddPerRequest, static u => u.Address,
            SuppressionJsonContext.Default.PageDtoUnsubscribeDto,
            SuppressionJsonContext.Default.UnsubscribeDto);

        Complaints = new MailgunSuppressionList<Complaint, ComplaintDto>(
            httpClient, domain, "complaints", ProjectComplaint,
            static entries => JsonArray(entries, ToAddComplaint, SuppressionJsonContext.Default.ListAddComplaintDto),
            MaxAddPerRequest, static c => c.Address,
            SuppressionJsonContext.Default.PageDtoComplaintDto,
            SuppressionJsonContext.Default.ComplaintDto);

        // This endpoint takes form fields, one entry per request.
        Allowlist = new MailgunSuppressionList<AllowlistEntry, AllowlistEntryDto>(
            httpClient, domain, "whitelists", ProjectAllowlistEntry, ToAllowlistForm,
            maxAddPerRequest: 1, static a => a.Value,
            SuppressionJsonContext.Default.PageDtoAllowlistEntryDto,
            SuppressionJsonContext.Default.AllowlistEntryDto);
    }

    /// <inheritdoc />
    public ISuppressionList<Bounce> Bounces { get; }

    /// <inheritdoc />
    public ISuppressionList<Unsubscribe> Unsubscribes { get; }

    /// <inheritdoc />
    public ISuppressionList<Complaint> Complaints { get; }

    /// <inheritdoc />
    public ISuppressionList<AllowlistEntry> Allowlist { get; }

    private static StringContent JsonArray<TEntry, TAddDto>(
        IReadOnlyList<TEntry> entries,
        Func<TEntry, TAddDto> toBody,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<TAddDto>> typeInfo)
    {
        var content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(entries.Select(toBody).ToList(), typeInfo),
            System.Text.Encoding.UTF8);

        // With "; charset=utf-8" Mailgun does not read the body as JSON and answers 400 "Missing mandatory parameter: address".
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        return content;
    }

    private static MultipartFormDataContent ToAllowlistForm(IReadOnlyList<AllowlistEntry> entries)
    {
        var value = entries[0].Value;
        var content = new MultipartFormDataContent();
        MailgunHttp.AddField(content, value.LastIndexOf('@') >= 0 ? "address" : "domain", value);
        return content;
    }

    private static AllowlistEntry ProjectAllowlistEntry(AllowlistEntryDto dto) => new()
    {
        Value = dto.Value ?? string.Empty,
        Type = dto.Type,
        Reason = dto.Reason,
        CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
    };

    private static Bounce ProjectBounce(BounceDto dto) => new()
    {
        Address = dto.Address ?? string.Empty,
        Code = dto.Code,
        Error = dto.Error,
        CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
    };

    private static Unsubscribe ProjectUnsubscribe(UnsubscribeDto dto) => new()
    {
        Address = dto.Address ?? string.Empty,
        Tags = dto.Tags is null
            ? Array.Empty<string>()
            : (IReadOnlyList<string>)dto.Tags,
        CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
    };

    private static Complaint ProjectComplaint(ComplaintDto dto) => new()
    {
        Address = dto.Address ?? string.Empty,
        CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
    };

    private static AddBounceDto ToAddBounce(Bounce entry) => new()
    {
        Address = entry.Address,
        Code = entry.Code,
        Error = entry.Error,
    };

    private static AddUnsubscribeDto ToAddUnsubscribe(Unsubscribe entry) => new()
    {
        Address = entry.Address,
        Tags = entry.Tags is { Count: > 0 }
            ? new List<string>(entry.Tags)
            : null,
    };

    private static AddComplaintDto ToAddComplaint(Complaint entry) => new()
    {
        Address = entry.Address,
    };
}

/// <summary>
/// Parses Mailgun's RFC-2822/RFC-1123-style <c>created_at</c> timestamps (for example
/// <c>Fri, 21 Oct 2011 11:02:55 GMT</c>) into a UTC <see cref="DateTimeOffset"/>. Returns
/// <see langword="null"/> for absent or unparseable values so a single odd row never fails a page parse.
/// </summary>
internal static class SuppressionTime
{
    /// <summary>Mailgun's documented <c>created_at</c> shape, e.g. <c>Thu, 11 Dec 2025 01:49:40 UTC</c>.</summary>
    private const string MailgunFormat = "ddd, dd MMM yyyy HH:mm:ss 'UTC'";

    public static DateTimeOffset? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        const System.Globalization.DateTimeStyles styles =
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal;

        if (DateTimeOffset.TryParseExact(value, MailgunFormat, inv, styles, out var exact))
        {
            return exact;
        }

        // Fallback for RFC 1123 ("GMT") and numeric-offset variants.
        return DateTimeOffset.TryParse(value, inv, styles, out var general) ? general : null;
    }
}
