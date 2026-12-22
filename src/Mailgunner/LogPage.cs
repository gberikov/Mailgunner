namespace Mailgunner;

/// <summary>One page of log events, returned by <see cref="IMailgunLogs.ListPageAsync"/>.</summary>
public sealed class LogPage
{
    /// <summary>Initializes a new instance of the <see cref="LogPage"/> class.</summary>
    /// <param name="items">The events on this page.</param>
    /// <param name="nextToken">The token of the next page, if any.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    public LogPage(IReadOnlyList<LogEvent> items, string? nextToken)
    {
        Internal.Guard.NotNull(items, nameof(items));
        Items = items;
        NextToken = nextToken;
        HasMore = items.Count > 0 && !string.IsNullOrEmpty(nextToken);
    }

    /// <summary>Gets the events on this page, in service order.</summary>
    public IReadOnlyList<LogEvent> Items { get; }

    /// <summary>Gets the opaque token of the next page, or <see langword="null"/> when there is none.</summary>
    public string? NextToken { get; }

    /// <summary>Gets a value indicating whether to fetch another page. An empty page marks the end.</summary>
    public bool HasMore { get; }
}
