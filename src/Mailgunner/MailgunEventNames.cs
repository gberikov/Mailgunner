namespace Mailgunner;

/// <summary>
/// The known values of <see cref="LogEvent.Event"/>. They differ from the names webhooks are registered under
/// (<see cref="WebhookEventType"/>): a permanent and a temporary failure are both <see cref="Failed"/>, and
/// <see cref="LogEvent.Severity"/> tells them apart.
/// </summary>
public static class MailgunEventNames
{
    /// <summary>Mailgun accepted the message.</summary>
    public const string Accepted = "accepted";

    /// <summary>Mailgun rejected the message.</summary>
    public const string Rejected = "rejected";

    /// <summary>The receiving server accepted the message.</summary>
    public const string Delivered = "delivered";

    /// <summary>A delivery attempt failed; see <see cref="LogEvent.Severity"/>.</summary>
    public const string Failed = "failed";

    /// <summary>The recipient opened the message.</summary>
    public const string Opened = "opened";

    /// <summary>The recipient clicked a tracked link.</summary>
    public const string Clicked = "clicked";

    /// <summary>The recipient unsubscribed.</summary>
    public const string Unsubscribed = "unsubscribed";

    /// <summary>The recipient marked the message as spam.</summary>
    public const string Complained = "complained";

    /// <summary>Mailgun stored an incoming message.</summary>
    public const string Stored = "stored";
}
