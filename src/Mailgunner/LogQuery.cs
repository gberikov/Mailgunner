namespace Mailgunner;

/// <summary>Selects events for <see cref="IMailgunLogs"/>. Every condition that is set must hold.</summary>
public sealed class LogQuery
{
    /// <summary>Gets or sets the start of the period; <see langword="null"/> means one day before now.</summary>
    public DateTimeOffset? Start { get; set; }

    /// <summary>Gets or sets the end of the period; <see langword="null"/> means now.</summary>
    public DateTimeOffset? End { get; set; }

    /// <summary>
    /// Gets the event names to include, all when empty: <c>accepted</c>, <c>delivered</c>, <c>failed</c>,
    /// <c>opened</c>, <c>clicked</c>, <c>unsubscribed</c>, <c>complained</c>, <c>rejected</c>,
    /// <c>stored</c>, and the rarer ones in the Mailgun reference.
    /// </summary>
    public IList<string> Events { get; } = new List<string>();

    /// <summary>
    /// Gets or sets the message to look for. Pass <see cref="SendResult.Id"/> as it is: Mailgun logs the id
    /// without its angle brackets, and the library removes them.
    /// </summary>
    public string? MessageId { get; set; }

    /// <summary>Gets or sets the recipient address to look for.</summary>
    public string? Recipient { get; set; }

    /// <summary>Gets further conditions, for example on a tag or the failure severity.</summary>
    public IList<LogFilter> Filters { get; } = new List<LogFilter>();

    /// <summary>
    /// Gets or sets a value indicating whether to read the events of every domain of the account. By
    /// default only the client's own domain is included.
    /// </summary>
    public bool AllDomains { get; set; }

    /// <summary>Gets or sets a value indicating whether the oldest event comes first. By default the newest does.</summary>
    public bool OldestFirst { get; set; }

    /// <summary>Gets or sets the page size, 1 to 100; <see langword="null"/> leaves it to the service.</summary>
    public int? PageSize { get; set; }
}
