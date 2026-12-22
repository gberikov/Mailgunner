namespace Mailgunner;

/// <summary>A template stored for the domain, as read through <see cref="IMailgunTemplates"/>.</summary>
public sealed class MailgunTemplate
{
    /// <summary>Gets the template name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the description.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the template id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets who created the template, as given on creation.</summary>
    public string? CreatedBy { get; init; }

    /// <summary>Gets when the template was created, or <see langword="null"/> when absent or unparseable.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>Gets the version the response carries (the active or just created one), or <see langword="null"/> when it has none.</summary>
    public MailgunTemplateVersion? Version { get; init; }
}

/// <summary>One version of a stored template.</summary>
public sealed class MailgunTemplateVersion
{
    /// <summary>Gets the version tag.</summary>
    public string Tag { get; init; } = string.Empty;

    /// <summary>Gets the template text. Empty in a list of versions.</summary>
    public string? Template { get; init; }

    /// <summary>Gets the comment.</summary>
    public string? Comment { get; init; }

    /// <summary>Gets a value indicating whether sends use this version by default.</summary>
    public bool Active { get; init; }

    /// <summary>Gets the version id.</summary>
    public string? Id { get; init; }

    /// <summary>Gets when the version was created, or <see langword="null"/> when absent or unparseable.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>Gets the message headers stored with the version (<c>From</c>, <c>Subject</c>, <c>Reply-To</c>).</summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();
}
