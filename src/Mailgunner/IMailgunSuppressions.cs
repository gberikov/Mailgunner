namespace Mailgunner;

/// <summary>
/// Access to a domain's Mailgun suppression lists — bounces, unsubscribes, and complaints — and to the
/// allowlist that overrides bounces. Reached via <see cref="IMailgunnerClient.Suppressions"/>. Each list exposes the same operations (list, get,
/// add, remove, clear) over its own typed entry, independently of the sending pipeline.
/// </summary>
public interface IMailgunSuppressions
{
    /// <summary>
    /// Gets the operations on the domain's <c>bounces</c> list.
    /// </summary>
    ISuppressionList<Bounce> Bounces { get; }

    /// <summary>
    /// Gets the operations on the domain's <c>unsubscribes</c> list.
    /// </summary>
    ISuppressionList<Unsubscribe> Unsubscribes { get; }

    /// <summary>
    /// Gets the operations on the domain's <c>complaints</c> list.
    /// </summary>
    ISuppressionList<Complaint> Complaints { get; }

    /// <summary>
    /// Gets the operations on the domain's allowlist (Mailgun's <c>whitelists</c>): the addresses and
    /// domains that Mailgun never adds to the bounces list. Where an operation takes an address, a domain
    /// is accepted too. Mailgun adds one entry per request here, so
    /// <see cref="ISuppressionList{TEntry}.AddRangeAsync"/> issues one request for each entry.
    /// </summary>
    ISuppressionList<AllowlistEntry> Allowlist { get; }
}
