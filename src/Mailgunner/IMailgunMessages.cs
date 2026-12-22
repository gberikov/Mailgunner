namespace Mailgunner;

/// <summary>
/// Operations on messages Mailgun already holds: reading and resending a stored message, checking the
/// domain's sending queues, and clearing them. Reached via <see cref="IMailgunnerClient.Messages"/>.
/// </summary>
public interface IMailgunMessages
{
    /// <summary>
    /// Fetches a stored message. Mailgun keeps messages for the domain's retention period only.
    /// </summary>
    /// <param name="storageKey">The storage key from one of the message's log events (<see cref="LogEvent.StorageKey"/>).</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The stored message.</returns>
    /// <exception cref="ArgumentException"><paramref name="storageKey"/> is null or blank.</exception>
    /// <exception cref="MailgunnerException">The message is not stored (any more), or the service returned any other non-success response.</exception>
    Task<StoredMessage> GetStoredAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a stored message again. This is a send like any other: it follows
    /// <see cref="RetryPolicyOptions.SendRetryMode"/>, and each call delivers a new copy.
    /// </summary>
    /// <param name="storageKey">The storage key from one of the message's log events (<see cref="LogEvent.StorageKey"/>).</param>
    /// <param name="recipients">The recipients of the new copy; the original recipients are not reused.</param>
    /// <param name="cancellationToken">A token that cancels the send.</param>
    /// <returns>Mailgun's id and status message for the new copy.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipients"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="storageKey"/> is null or blank, or there is no recipient.</exception>
    /// <exception cref="MailgunnerException">The service returned a non-success response, or a success response that could not be parsed.</exception>
    Task<SendResult> ResendAsync(
        string storageKey, IEnumerable<EmailAddress> recipients, CancellationToken cancellationToken = default);

    /// <summary>Reads whether the domain's regular and scheduled queues accept new messages.</summary>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The state of both queues.</returns>
    /// <exception cref="MailgunnerException">The service returned a non-success response.</exception>
    Task<SendingQueues> GetQueuesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes <em>all</em> scheduled and undelivered mail of the domain that one storage host holds. It
    /// cannot be undone, and Mailgun has no call that cancels a single message.
    /// </summary>
    /// <param name="host">The storage host, as named in the messages' storage URLs. Mail on other hosts is not affected.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the deletion.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="host"/> is not a defined value.</exception>
    /// <exception cref="MailgunnerException">The service returned a non-success response.</exception>
    Task DeleteQueuedAsync(MailgunStorageHost host, CancellationToken cancellationToken = default);
}
