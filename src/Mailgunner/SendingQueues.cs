namespace Mailgunner;

/// <summary>The state of a domain's sending queues, returned by <see cref="IMailgunMessages.GetQueuesAsync"/>.</summary>
public sealed class SendingQueues
{
    /// <summary>Gets the state of the queue for immediate mail.</summary>
    public SendingQueueStatus Regular { get; init; } = new();

    /// <summary>Gets the state of the queue for scheduled mail.</summary>
    public SendingQueueStatus Scheduled { get; init; } = new();
}

/// <summary>The state of one sending queue.</summary>
public sealed class SendingQueueStatus
{
    /// <summary>Gets a value indicating whether the queue currently rejects new messages.</summary>
    public bool IsDisabled { get; init; }

    /// <summary>Gets when the queue opens again, or <see langword="null"/> when it is open or the time is unparseable.</summary>
    public DateTimeOffset? DisabledUntil { get; init; }

    /// <summary>Gets why the queue is disabled, if it is.</summary>
    public string? DisabledReason { get; init; }
}
