namespace Mailgunner;

/// <summary>A template to create with <see cref="IMailgunTemplates.CreateAsync"/>.</summary>
public sealed class NewMailgunTemplate
{
    /// <summary>Gets or sets the name. Required. Mailgun lower-cases it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets an optional note on who creates the template.</summary>
    public string? CreatedBy { get; set; }

    /// <summary>Gets or sets the optional first version. It is always active.</summary>
    public TemplateVersionContent? Version { get; set; }

    /// <summary>Gets or sets the tag of <see cref="Version"/>; Mailgun uses <c>initial</c> when it is not set.</summary>
    public string? VersionTag { get; set; }
}

/// <summary>The content of a template version to create or change.</summary>
public sealed class TemplateVersionContent
{
    /// <summary>Gets or sets the template text (Handlebars). Required for a new version.</summary>
    public string? Template { get; set; }

    /// <summary>Gets or sets the optional comment.</summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to make this version the active one. A version cannot be
    /// deactivated: activate another one instead.
    /// </summary>
    public bool Active { get; set; }

    /// <summary>
    /// Gets the message headers to store with the version. Mailgun supports <c>From</c>, <c>Subject</c>, and
    /// <c>Reply-To</c>; the same header set on a message takes precedence.
    /// </summary>
    public IDictionary<string, string> Headers { get; }
        = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>A destination for <see cref="IMailgunTemplates.CopyAsync"/>.</summary>
public sealed class TemplateCopyTarget
{
    /// <summary>Gets the id of the account to copy to, which may be your own. Required.</summary>
    public string AccountId { get; init; } = string.Empty;

    /// <summary>Gets the name of the new template. Required.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the domain of the new template; without one it becomes an account-level template.</summary>
    public string? Domain { get; init; }
}
