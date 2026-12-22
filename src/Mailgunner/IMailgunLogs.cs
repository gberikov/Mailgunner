namespace Mailgunner;

/// <summary>
/// Read access to Mailgun's event logs: accepted, delivered, failed, opened, clicked, and so on. Reached
/// via <see cref="IMailgunnerClient.Logs"/>. Mailgun writes logs with a delay and keeps them for the
/// account's retention period, so a message that was just sent may not be there yet.
/// </summary>
public interface IMailgunLogs
{
    /// <summary>Lists every matching event, following pagination across pages.</summary>
    /// <param name="query">What to look for; <see langword="null"/> means every event of the domain in the last day.</param>
    /// <param name="cancellationToken">A token that stops enumeration; honored between page fetches.</param>
    /// <returns>An asynchronous sequence of events, newest first unless the query says otherwise.</returns>
    /// <exception cref="ArgumentException">The query is invalid. Thrown when enumeration starts, before any request.</exception>
    /// <exception cref="MailgunnerException">A page request returned a non-success response.</exception>
    IAsyncEnumerable<LogEvent> ListAsync(LogQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Fetches one page of matching events.</summary>
    /// <param name="query">What to look for; <see langword="null"/> means every event of the domain in the last day. Repeat the same query for every page.</param>
    /// <param name="pageToken">The <see cref="LogPage.NextToken"/> of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The page of events plus the token of the next one.</returns>
    /// <exception cref="ArgumentException">The query is invalid. Thrown before any request.</exception>
    /// <exception cref="MailgunnerException">The service returned a non-success response.</exception>
    Task<LogPage> ListPageAsync(
        LogQuery? query = null, string? pageToken = null, CancellationToken cancellationToken = default);
}
