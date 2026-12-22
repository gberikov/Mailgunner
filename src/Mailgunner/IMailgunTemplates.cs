namespace Mailgunner;

/// <summary>
/// Management of the domain's stored templates and their versions, for example to deploy them from a
/// build. Reached via <see cref="IMailgunnerClient.Templates"/>. To send with a template, set
/// <see cref="MailgunMessage.Template"/>.
/// </summary>
/// <remarks>
/// A version is identified by its tag. A send uses the template's active version unless it names a tag.
/// Every method throws <see cref="ArgumentException"/> before any request when a name or tag is null or
/// blank, and <see cref="MailgunnerException"/> on a non-success response, such as an unknown template.
/// </remarks>
public interface IMailgunTemplates
{
    /// <summary>Lists the domain's templates, following pagination. Versions are not included.</summary>
    /// <param name="pageSize">An optional page size, 1 to 100.</param>
    /// <param name="cancellationToken">A token that stops enumeration.</param>
    /// <returns>An asynchronous sequence of templates.</returns>
    IAsyncEnumerable<MailgunTemplate> ListAsync(int? pageSize = null, CancellationToken cancellationToken = default);

    /// <summary>Fetches a template together with its active version.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The template.</returns>
    Task<MailgunTemplate> GetAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Creates a template, with a first version when <see cref="NewMailgunTemplate.Version"/> is set.</summary>
    /// <param name="newTemplate">The template to create.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The template as stored; Mailgun lower-cases the name.</returns>
    Task<MailgunTemplate> CreateAsync(NewMailgunTemplate newTemplate, CancellationToken cancellationToken = default);

    /// <summary>Changes a template's description.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="description">The new description.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the change.</returns>
    Task UpdateDescriptionAsync(string name, string description, CancellationToken cancellationToken = default);

    /// <summary>Renames a template. Sends that use the old name fail from then on.</summary>
    /// <param name="name">The current name.</param>
    /// <param name="newName">The new name.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the change.</returns>
    Task RenameAsync(string name, string newName, CancellationToken cancellationToken = default);

    /// <summary>Copies a template to other names, domains, or accounts.</summary>
    /// <param name="name">The source template name.</param>
    /// <param name="targets">Where to copy it. At least one is required.</param>
    /// <param name="versionTags">The versions to copy; all when null or empty.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The targets Mailgun could <em>not</em> copy to; empty when every copy succeeded.</returns>
    Task<IReadOnlyList<TemplateCopyTarget>> CopyAsync(
        string name,
        IEnumerable<TemplateCopyTarget> targets,
        IEnumerable<string>? versionTags = null,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a template and all its versions.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the deletion.</returns>
    Task DeleteAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Deletes <em>every</em> template of the domain, with all versions.</summary>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the deletion.</returns>
    Task DeleteAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists a template's versions, following pagination. Mailgun leaves their content empty here; use <see cref="GetVersionAsync"/> to read it.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="pageSize">An optional page size, 1 to 100.</param>
    /// <param name="cancellationToken">A token that stops enumeration.</param>
    /// <returns>An asynchronous sequence of versions.</returns>
    IAsyncEnumerable<MailgunTemplateVersion> ListVersionsAsync(
        string name, int? pageSize = null, CancellationToken cancellationToken = default);

    /// <summary>Fetches one version with its content.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="tag">The version tag.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The version.</returns>
    Task<MailgunTemplateVersion> GetVersionAsync(string name, string tag, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a version. It becomes active when it is the template's first one or when
    /// <see cref="TemplateVersionContent.Active"/> is set. Mailgun keeps at most 40 versions per template.
    /// </summary>
    /// <param name="name">The template name.</param>
    /// <param name="tag">The new version's tag, unique within the template.</param>
    /// <param name="version">The version; its <see cref="TemplateVersionContent.Template"/> is required.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The version as stored.</returns>
    Task<MailgunTemplateVersion> CreateVersionAsync(
        string name, string tag, TemplateVersionContent version, CancellationToken cancellationToken = default);

    /// <summary>Changes a version. Members of <paramref name="changes"/> that are not set stay as they are.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="tag">The version tag.</param>
    /// <param name="changes">What to change; at least one member must be set.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the change.</returns>
    Task UpdateVersionAsync(
        string name, string tag, TemplateVersionContent changes, CancellationToken cancellationToken = default);

    /// <summary>Copies a version within its template.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="tag">The tag of the version to copy.</param>
    /// <param name="newTag">The tag of the copy; it must not exist yet.</param>
    /// <param name="comment">An optional comment on the copy.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>The new version.</returns>
    Task<MailgunTemplateVersion> CopyVersionAsync(
        string name, string tag, string newTag, string? comment = null, CancellationToken cancellationToken = default);

    /// <summary>Deletes one version.</summary>
    /// <param name="name">The template name.</param>
    /// <param name="tag">The version tag.</param>
    /// <param name="cancellationToken">A token that cancels the request.</param>
    /// <returns>A task that completes when the service accepts the deletion.</returns>
    Task DeleteVersionAsync(string name, string tag, CancellationToken cancellationToken = default);
}
