# Templates
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

`client.Templates` manages the templates stored for the client's domain, for example to deploy them from a
build. To send with one, see [Sending messages](https://github.com/gberikov/Mailgunner/blob/master/docs/sending.md). It needs an API key that may
manage templates; a Domain Sending Key is not enough.

Create a template with its first version:

```csharp
var version = new TemplateVersionContent { Template = "<p>Hello {{name}}</p>" };
version.Headers["Subject"] = "Welcome";

await client.Templates.CreateAsync(
    new NewMailgunTemplate { Name = "welcome", VersionTag = "v1", Version = version }, ct);
```

Add a version, look at it, then switch sends to it:

```csharp
await client.Templates.CreateVersionAsync(
    "welcome", "v2", new TemplateVersionContent { Template = html, Comment = "build 42" }, ct);

MailgunTemplateVersion v2 = await client.Templates.GetVersionAsync("welcome", "v2", ct);

await client.Templates.UpdateVersionAsync("welcome", "v2", new TemplateVersionContent { Active = true }, ct);
```

- **Active version.** A send uses it unless the message names a version. `GetAsync` returns the template with
  it. A version cannot be deactivated: activate another one. To go back, activate the previous tag.
- **Names are lower-cased** by Mailgun. Compare them without regard to case.
- **40 versions** per template at most; delete old ones with `DeleteVersionAsync`.
- **Headers** can be `From`, `Subject`, and `Reply-To`. The same header set on a message wins.
- **`UpdateVersionAsync`** changes only the members you set.
- **`ListAsync` / `ListVersionsAsync`** follow every page. The list of versions has no content; read it with
  `GetVersionAsync`.
- **`CopyAsync`** copies to other names, domains, or accounts and returns the targets that *failed*, so check
  that the result is empty.
- **`DeleteAsync`** removes a template with all versions, **`DeleteAllAsync`** every template of the domain.
- A retried change can report its own success as an error: see [retry](https://github.com/gberikov/Mailgunner/blob/master/docs/retry.md).

Account-level templates are not covered.
