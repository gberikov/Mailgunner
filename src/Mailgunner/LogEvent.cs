namespace Mailgunner;

/// <summary>
/// One Mailgun event, read from the logs (<see cref="IMailgunLogs"/>) or received by a webhook
/// (<see cref="MailgunWebhook"/>). Which members are set depends on <see cref="Event"/>: for example only
/// opens and clicks have a <see cref="Client"/>.
/// </summary>
public sealed class LogEvent
{
    /// <summary>Gets the event id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the event name; <see cref="MailgunEventNames"/> has the known ones.</summary>
    public string Event { get; init; } = string.Empty;

    /// <summary>Gets when the event happened, or <see langword="null"/> when absent or unparseable.</summary>
    public DateTimeOffset? Timestamp { get; init; }

    /// <summary>Gets the sending domain.</summary>
    public string? Domain { get; init; }

    /// <summary>Gets the recipient address.</summary>
    public string? Recipient { get; init; }

    /// <summary>Gets the mailbox provider of the recipient, such as <c>Gmail</c>.</summary>
    public string? RecipientProvider { get; init; }

    /// <summary>Gets the message id, without the angle brackets that <see cref="SendResult.Id"/> has.</summary>
    public string? MessageId { get; init; }

    /// <summary>Gets the <c>From</c> header.</summary>
    public string? From { get; init; }

    /// <summary>Gets the <c>To</c> header.</summary>
    public string? To { get; init; }

    /// <summary>Gets the subject.</summary>
    public string? Subject { get; init; }

    /// <summary>Gets the tags of the message.</summary>
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the custom variables the message was sent with (<see cref="MailgunSendOptions.CustomVariables"/>).
    /// A value that is not a JSON string is given as its JSON text.
    /// </summary>
    public IReadOnlyDictionary<string, string> UserVariables { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the name of the stored template, if one was used.</summary>
    public string? TemplateName { get; init; }

    /// <summary>Gets the failure severity: <c>temporary</c> (Mailgun retries) or <c>permanent</c>.</summary>
    public string? Severity { get; init; }

    /// <summary>Gets the failure or rejection reason.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the outcome of the delivery attempt, for delivered and failed events.</summary>
    public LogDeliveryStatus? DeliveryStatus { get; init; }

    /// <summary>Gets the key that <see cref="IMailgunMessages"/> takes to read or resend the stored message.</summary>
    public string? StorageKey { get; init; }

    /// <summary>Gets the storage URLs of the message; their host is what <see cref="IMailgunMessages.DeleteQueuedAsync"/> needs.</summary>
    public IReadOnlyList<string> StorageUrls { get; init; } = Array.Empty<string>();

    /// <summary>Gets the clicked link.</summary>
    public string? Url { get; init; }

    /// <summary>Gets the IP address of the recipient who opened or clicked.</summary>
    public string? Ip { get; init; }

    /// <summary>Gets the country of the recipient who opened or clicked.</summary>
    public string? Country { get; init; }

    /// <summary>Gets the region of the recipient who opened or clicked.</summary>
    public string? Region { get; init; }

    /// <summary>Gets the city of the recipient who opened or clicked.</summary>
    public string? City { get; init; }

    /// <summary>Gets the program that opened the message or followed the link.</summary>
    public LogClient? Client { get; init; }

    /// <summary>
    /// Gets the event as the JSON text Mailgun sent, for the fields this type does not have. It can be stored
    /// and given to <see cref="MailgunWebhook.TryParse"/> later.
    /// </summary>
    public string Json { get; init; } = string.Empty;
}

/// <summary>The outcome of one delivery attempt.</summary>
public sealed class LogDeliveryStatus
{
    /// <summary>Gets the SMTP or Mailgun status code.</summary>
    public int? Code { get; init; }

    /// <summary>Gets the enhanced SMTP status code, such as <c>5.1.1</c>.</summary>
    public string? EnhancedCode { get; init; }

    /// <summary>Gets the response of the receiving server.</summary>
    public string? Message { get; init; }

    /// <summary>Gets a further description, if any.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the bounce type: <c>hard</c> or <c>soft</c>.</summary>
    public string? BounceType { get; init; }

    /// <summary>Gets the number of this attempt.</summary>
    public int? AttemptNumber { get; init; }

    /// <summary>Gets the seconds until Mailgun tries again, for a temporary failure.</summary>
    public int? RetrySeconds { get; init; }

    /// <summary>Gets the receiving mail server.</summary>
    public string? MxHost { get; init; }
}

/// <summary>The program behind an open or a click.</summary>
public sealed class LogClient
{
    /// <summary>Gets the program name, such as <c>Chrome</c>.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the program type, such as <c>browser</c>.</summary>
    public string? Type { get; init; }

    /// <summary>Gets the operating system.</summary>
    public string? OperatingSystem { get; init; }

    /// <summary>Gets the device type, such as <c>desktop</c>.</summary>
    public string? DeviceType { get; init; }

    /// <summary>Gets the user agent.</summary>
    public string? UserAgent { get; init; }

    /// <summary>Gets the bot Mailgun recognized; set when a program, not a person, caused the event.</summary>
    public string? Bot { get; init; }
}
