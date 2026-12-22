using System.Globalization;
using System.Runtime.CompilerServices;

namespace Mailgunner.Internal;

/// <summary>Default <see cref="IMailgunTemplates"/> implementation over the client's configured <see cref="HttpClient"/>.</summary>
internal sealed class MailgunTemplates : IMailgunTemplates
{
    private const int MaxPageSize = 100;

    private readonly HttpClient _httpClient;
    private readonly string _root;

    /// <summary>Initializes a new instance of the <see cref="MailgunTemplates"/> class.</summary>
    /// <param name="httpClient">The configured typed HTTP client (region base URL + Basic auth).</param>
    /// <param name="domain">The sending domain (already trimmed and percent-encoded).</param>
    public MailgunTemplates(HttpClient httpClient, string domain)
    {
        _httpClient = httpClient;
        _root = $"v3/{domain}/templates";
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<MailgunTemplate> ListAsync(
        int? pageSize = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var query = FirstPage(pageSize);
        while (query is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (status, body) = await SendAsync(HttpMethod.Get, _root + query, null, cancellationToken).ConfigureAwait(false);
            var page = MailgunHttp.Deserialize(body, TemplateJsonContext.Default.PageDtoTemplateDto, status)
                ?? throw new MailgunnerException(status, body);

            // Mailgun's schema allows null for an empty page.
            var items = page.Items ?? new List<TemplateDto>();
            foreach (var item in items)
            {
                yield return Project(item, status, body);
            }

            query = NextPage(query, items.Count, page.Paging, status, body);
        }
    }

    /// <inheritdoc />
    public async Task<MailgunTemplate> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        var (status, body) = await SendAsync(
            HttpMethod.Get, TemplatePath(name) + "?active=yes", null, cancellationToken).ConfigureAwait(false);
        return Project(ReadTemplate(status, body), status, body);
    }

    /// <inheritdoc />
    public async Task<MailgunTemplate> CreateAsync(
        NewMailgunTemplate newTemplate, CancellationToken cancellationToken = default)
    {
        Guard.NotNull(newTemplate, nameof(newTemplate));
        if (string.IsNullOrWhiteSpace(newTemplate.Name))
        {
            throw new ArgumentException("A template name is required.", nameof(newTemplate));
        }

        if (newTemplate.Version is null && !string.IsNullOrWhiteSpace(newTemplate.VersionTag))
        {
            throw new ArgumentException("A VersionTag requires a Version.", nameof(newTemplate));
        }

        using var content = new MultipartFormDataContent();
        MailgunHttp.AddField(content, "name", newTemplate.Name);
        AddIfPresent(content, "description", newTemplate.Description);
        AddIfPresent(content, "createdBy", newTemplate.CreatedBy);
        AddIfPresent(content, "tag", newTemplate.VersionTag);
        if (newTemplate.Version is { } version)
        {
            // The first version is always active, so the endpoint has no "active" field.
            AddVersion(content, version, requireTemplate: true, withActive: false, nameof(newTemplate));
        }

        var (status, body) = await SendAsync(HttpMethod.Post, _root, content, cancellationToken).ConfigureAwait(false);
        return Project(ReadTemplate(status, body), status, body);
    }

    /// <inheritdoc />
    public async Task UpdateDescriptionAsync(
        string name, string description, CancellationToken cancellationToken = default)
    {
        var path = TemplatePath(name);
        Guard.NotNull(description, nameof(description));

        using var content = new MultipartFormDataContent();
        MailgunHttp.AddField(content, "description", description);
        await SendAsync(HttpMethod.Put, path, content, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task RenameAsync(string name, string newName, CancellationToken cancellationToken = default) =>
        SendAsync(
            HttpMethod.Put,
            $"{TemplatePath(name)}/rename/{MailgunHttp.PathSegment(newName, nameof(newName))}",
            null,
            cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TemplateCopyTarget>> CopyAsync(
        string name,
        IEnumerable<TemplateCopyTarget> targets,
        IEnumerable<string>? versionTags = null,
        CancellationToken cancellationToken = default)
    {
        var path = TemplatePath(name) + "/copy";
        Guard.NotNull(targets, nameof(targets));

        var requests = new List<TemplateCopyTargetDto>();
        foreach (var target in targets)
        {
            if (target is null || string.IsNullOrWhiteSpace(target.AccountId) || string.IsNullOrWhiteSpace(target.Name))
            {
                throw new ArgumentException("Every target needs an AccountId and a Name.", nameof(targets));
            }

            requests.Add(new TemplateCopyTargetDto { AccountId = target.AccountId, Name = target.Name, Domain = target.Domain });
        }

        if (requests.Count == 0)
        {
            throw new ArgumentException("At least one target is required.", nameof(targets));
        }

        var versions = versionTags?.ToList();
        var json = System.Text.Json.JsonSerializer.Serialize(
            new TemplateCopyRequestDto { Requests = requests, SourceVersions = versions is { Count: > 0 } ? versions : null },
            TemplateJsonContext.Default.TemplateCopyRequestDto);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        var (status, body) = await SendAsync(HttpMethod.Put, path, content, cancellationToken).ConfigureAwait(false);
        var response = MailgunHttp.Deserialize(body, TemplateJsonContext.Default.TemplateCopyResponseDto, status)
            ?? throw new MailgunnerException(status, body);

        return (response.FailedCopies ?? new List<TemplateCopyTargetDto>())
            .Select(static f => new TemplateCopyTarget
            {
                AccountId = f.AccountId ?? string.Empty,
                Name = f.Name ?? string.Empty,
                Domain = f.Domain,
            })
            .ToList();
    }

    /// <inheritdoc />
    public Task DeleteAsync(string name, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, TemplatePath(name), null, cancellationToken);

    /// <inheritdoc />
    public Task DeleteAllAsync(CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, _root, null, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<MailgunTemplateVersion> ListVersionsAsync(
        string name, int? pageSize = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var path = TemplatePath(name) + "/versions";
        var query = FirstPage(pageSize);
        while (query is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (status, body) = await SendAsync(HttpMethod.Get, path + query, null, cancellationToken).ConfigureAwait(false);
            var page = MailgunHttp.Deserialize(body, TemplateJsonContext.Default.TemplateEnvelopeDto, status);
            if (page?.Template is null)
            {
                throw new MailgunnerException(status, body);
            }

            var items = page.Template.Versions ?? new List<TemplateVersionDto>();
            foreach (var item in items)
            {
                yield return Project(item, status, body);
            }

            query = NextPage(query, items.Count, page.Paging, status, body);
        }
    }

    /// <inheritdoc />
    public async Task<MailgunTemplateVersion> GetVersionAsync(
        string name, string tag, CancellationToken cancellationToken = default)
    {
        var (status, body) = await SendAsync(
            HttpMethod.Get, VersionPath(name, tag), null, cancellationToken).ConfigureAwait(false);
        return Project(ReadTemplate(status, body).Version, status, body);
    }

    /// <inheritdoc />
    public async Task<MailgunTemplateVersion> CreateVersionAsync(
        string name, string tag, TemplateVersionContent version, CancellationToken cancellationToken = default)
    {
        var path = TemplatePath(name) + "/versions";
        _ = MailgunHttp.PathSegment(tag, nameof(tag)); // The tag becomes a path segment in every later call.
        Guard.NotNull(version, nameof(version));

        using var content = new MultipartFormDataContent();
        MailgunHttp.AddField(content, "tag", tag);
        AddVersion(content, version, requireTemplate: true, withActive: true, nameof(version));

        var (status, body) = await SendAsync(HttpMethod.Post, path, content, cancellationToken).ConfigureAwait(false);
        return Project(ReadTemplate(status, body).Version, status, body);
    }

    /// <inheritdoc />
    public async Task UpdateVersionAsync(
        string name, string tag, TemplateVersionContent changes, CancellationToken cancellationToken = default)
    {
        var path = VersionPath(name, tag);
        Guard.NotNull(changes, nameof(changes));

        using var content = new MultipartFormDataContent();
        AddVersion(content, changes, requireTemplate: false, withActive: true, nameof(changes));
        if (!content.Any())
        {
            throw new ArgumentException("At least one change is required.", nameof(changes));
        }

        await SendAsync(HttpMethod.Put, path, content, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<MailgunTemplateVersion> CopyVersionAsync(
        string name, string tag, string newTag, string? comment = null, CancellationToken cancellationToken = default)
    {
        var path = $"{VersionPath(name, tag)}/copy/{MailgunHttp.PathSegment(newTag, nameof(newTag))}";
        if (!string.IsNullOrWhiteSpace(comment))
        {
            path += "?comment=" + Uri.EscapeDataString(comment!);
        }

        var (status, body) = await SendAsync(HttpMethod.Put, path, null, cancellationToken).ConfigureAwait(false);
        var response = MailgunHttp.Deserialize(body, TemplateJsonContext.Default.TemplateVersionEnvelopeDto, status);
        return Project(response?.Version, status, body);
    }

    /// <inheritdoc />
    public Task DeleteVersionAsync(string name, string tag, CancellationToken cancellationToken = default) =>
        SendAsync(HttpMethod.Delete, VersionPath(name, tag), null, cancellationToken);

    private Task<(int Status, string Body)> SendAsync(
        HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken) =>
        MailgunHttp.SendAsync(
            _httpClient,
            new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content },
            cancellationToken);

    private string TemplatePath(string name) => $"{_root}/{MailgunHttp.PathSegment(name, nameof(name))}";

    private string VersionPath(string name, string tag) =>
        $"{TemplatePath(name)}/versions/{MailgunHttp.PathSegment(tag, nameof(tag))}";

    private static string FirstPage(int? pageSize)
    {
        if (pageSize is < 1 or > MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize), pageSize, $"Page size must be between 1 and {MaxPageSize}.");
        }

        return pageSize is int limit ? "?limit=" + limit.ToString(CultureInfo.InvariantCulture) : string.Empty;
    }

    /// <summary>
    /// Returns the query of the next page, or <see langword="null"/> at the end. Only the query of
    /// Mailgun's next link is used, on this client's own path: the link names a template by its internal
    /// id, and a link to another host must never receive the API key.
    /// </summary>
    private static string? NextPage(string query, int itemCount, PagingDto? paging, int status, string body)
    {
        if (itemCount == 0 || string.IsNullOrEmpty(paging?.Next))
        {
            return null;
        }

        if (!Uri.TryCreate(paging!.Next, UriKind.Absolute, out var next)
            || next.Query.Length == 0
            || string.Equals(next.Query, query, StringComparison.Ordinal))
        {
            throw new MailgunnerException(status, body); // No way forward, or a page that points to itself.
        }

        return next.Query;
    }

    private static void AddVersion(
        MultipartFormDataContent content,
        TemplateVersionContent version,
        bool requireTemplate,
        bool withActive,
        string paramName)
    {
        if (requireTemplate && string.IsNullOrWhiteSpace(version.Template))
        {
            throw new ArgumentException("A new template version needs its Template text.", paramName);
        }

        AddIfPresent(content, "template", version.Template);
        AddIfPresent(content, "comment", version.Comment);
        if (withActive && version.Active)
        {
            MailgunHttp.AddField(content, "active", "yes");
        }

        if (version.Headers.Count == 0)
        {
            return;
        }

        foreach (var header in version.Headers)
        {
            if (string.IsNullOrWhiteSpace(header.Key)
                || header.Value is null
                || TextGuards.ContainsLineBreak(header.Key)
                || TextGuards.ContainsLineBreak(header.Value))
            {
                throw new ArgumentException(
                    "A template header needs a name and a value, both without line breaks.", paramName);
            }
        }

        MailgunHttp.AddField(content, "headers", System.Text.Json.JsonSerializer.Serialize(
            new Dictionary<string, string>(version.Headers), TemplateJsonContext.Default.DictionaryStringString));
    }

    private static void AddIfPresent(MultipartFormDataContent content, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            MailgunHttp.AddField(content, name, value!);
        }
    }

    private static TemplateDto ReadTemplate(int status, string body) =>
        MailgunHttp.Deserialize(body, TemplateJsonContext.Default.TemplateEnvelopeDto, status)?.Template
        ?? throw new MailgunnerException(status, body);

    private static MailgunTemplate Project(TemplateDto? dto, int status, string body)
    {
        if (string.IsNullOrWhiteSpace(dto?.Name))
        {
            throw new MailgunnerException(status, body);
        }

        return new MailgunTemplate
        {
            Name = dto!.Name!,
            Description = dto.Description,
            Id = dto.Id,
            CreatedBy = dto.CreatedBy,
            CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
            Version = dto.Version is null ? null : Project(dto.Version, status, body),
        };
    }

    private static MailgunTemplateVersion Project(TemplateVersionDto? dto, int status, string body)
    {
        if (string.IsNullOrWhiteSpace(dto?.Tag))
        {
            throw new MailgunnerException(status, body);
        }

        return new MailgunTemplateVersion
        {
            Tag = dto!.Tag!,
            Template = dto.Template,
            Comment = dto.Comment,
            Active = dto.Active,
            Id = dto.Id,
            CreatedAt = SuppressionTime.Parse(dto.CreatedAt),
            Headers = dto.Headers ?? new Dictionary<string, string>(),
        };
    }
}
