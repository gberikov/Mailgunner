namespace Mailgunner;

/// <summary>
/// A typed entry on a domain's allowlist: an address, or a whole domain, that Mailgun never adds to the
/// bounces list. Used both as the result of reading the list and as the input to
/// <see cref="ISuppressionList{TEntry}.AddAsync"/>, where only <see cref="Value"/> is sent.
/// </summary>
public sealed class AllowlistEntry
{
    /// <summary>
    /// Gets the allowlisted address or domain. Required on add (non-blank): a value with an <c>@</c> is
    /// added as an address, any other value as a domain.
    /// </summary>
    public string Value { get; init; } = string.Empty;

    /// <summary>
    /// Gets the entry type as Mailgun reports it (<c>address</c> or <c>domain</c>). Server-populated on
    /// read; ignored on add.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>Gets the recorded reason, if any. Server-populated on read; ignored on add.</summary>
    public string? Reason { get; init; }

    /// <summary>
    /// Gets the instant the entry was recorded, or <see langword="null"/> when absent or unparseable.
    /// Server-populated on read; ignored on add.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; init; }
}
