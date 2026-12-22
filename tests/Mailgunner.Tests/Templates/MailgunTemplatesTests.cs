using System.Net;
using Mailgunner.Tests.Fakes;
using Mailgunner.Tests.WebhookManagement;
using Xunit;

namespace Mailgunner.Tests.Templates;

public class MailgunTemplatesTests
{
    private const string Root = "/v3/mg.example.com/templates";

    private const string Version =
        "{\"tag\":\"v1\",\"template\":\"<p>{{name}}</p>\",\"createdAt\":\"Sat, 12 Nov 1955 06:38:00 UTC\",\"comment\":\"c\","
        + "\"active\":true,\"id\":\"vid\",\"headers\":{\"Subject\":\"Hello\"}}";

    private const string Envelope =
        "{\"message\":\"ok\",\"template\":{\"name\":\"welcome\",\"description\":\"d\",\"createdAt\":\"Sat, 12 Nov 1955 06:38:00 UTC\","
        + "\"createdBy\":\"ci\",\"id\":\"tid\",\"version\":" + Version + "}}";

    private static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> source)
    {
        var items = new List<T>();
        await foreach (var item in source)
        {
            items.Add(item);
        }

        return items;
    }

    [Fact]
    public async Task Get_returns_the_template_with_its_active_version()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Envelope);

        var template = await client.Templates.GetAsync("wel come");

        Assert.Equal(Root + "/wel%20come?active=yes", stub.LastRequestUri!.PathAndQuery);
        Assert.Equal("welcome", template.Name);
        Assert.Equal("ci", template.CreatedBy);
        Assert.Equal(1955, template.CreatedAt!.Value.Year);
        Assert.Equal("v1", template.Version!.Tag);
        Assert.Equal("<p>{{name}}</p>", template.Version.Template);
        Assert.True(template.Version.Active);
        Assert.Equal("Hello", template.Version.Headers["Subject"]);
    }

    [Fact]
    public async Task Create_sends_the_template_with_its_first_version()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Envelope);
        var version = new TemplateVersionContent { Template = "<p>Hi</p>", Comment = "first", Active = true };
        version.Headers["Subject"] = "Hello";

        await client.Templates.CreateAsync(new NewMailgunTemplate
        {
            Name = "welcome",
            Description = "d",
            CreatedBy = "ci",
            Version = version,
            VersionTag = "v1",
        });

        Assert.Equal(HttpMethod.Post, stub.LastMethod);
        Assert.Equal(Root, stub.LastRequestUri!.AbsolutePath);
        Assert.Equal(
            new List<string> { "name=welcome", "description=d", "createdBy=ci", "tag=v1", "template=<p>Hi</p>", "comment=first", "headers={\"Subject\":\"Hello\"}" },
            stub.LastFormData.Select(f => $"{f.Name}={f.Value}"));
    }

    [Fact]
    public async Task Version_is_created_and_activated()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Envelope);

        var version = await client.Templates.CreateVersionAsync(
            "welcome", "v1", new TemplateVersionContent { Template = "<p>Hi</p>", Active = true });

        Assert.Equal("v1", version.Tag);
        Assert.Equal(HttpMethod.Post, stub.LastMethod);
        Assert.Equal(Root + "/welcome/versions", stub.LastRequestUri!.AbsolutePath);
        Assert.Equal(new List<string> { "tag=v1", "template=<p>Hi</p>", "active=yes" }, stub.LastFormData.Select(f => $"{f.Name}={f.Value}"));
    }

    [Fact]
    public async Task Version_update_sends_only_what_changes()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: "{\"message\":\"ok\"}");

        await client.Templates.UpdateVersionAsync("welcome", "v1", new TemplateVersionContent { Active = true });

        Assert.Equal(HttpMethod.Put, stub.LastMethod);
        Assert.Equal(Root + "/welcome/versions/v1", stub.LastRequestUri!.AbsolutePath);
        Assert.Equal("active", Assert.Single(stub.LastFormData).Name);
        await Assert.ThrowsAsync<ArgumentException>(
            () => client.Templates.UpdateVersionAsync("welcome", "v1", new TemplateVersionContent()));
        Assert.Single(stub.Requests);
    }

    [Fact]
    public async Task Bodyless_operations_use_the_documented_routes()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: "{\"message\":\"ok\",\"version\":" + Version + "}");
        var templates = client.Templates;

        await templates.RenameAsync("a", "b/c");
        await templates.CopyVersionAsync("a", "v0", "v1", "why not");
        await templates.DeleteVersionAsync("a", "v0");
        await templates.DeleteAsync("a");
        await templates.DeleteAllAsync();

        Assert.Equal(
            new List<string>
            {
                $"PUT {Root}/a/rename/b%2Fc",
                $"PUT {Root}/a/versions/v0/copy/v1?comment=why%20not",
                $"DELETE {Root}/a/versions/v0",
                $"DELETE {Root}/a",
                $"DELETE {Root}",
            },
            stub.Requests.Select(r => $"{r.Method} {r.RequestUri!.PathAndQuery}"));
    }

    [Fact]
    public async Task Description_can_be_cleared()
    {
        var (client, stub) = WebhookHarness.BuildClient();

        await client.Templates.UpdateDescriptionAsync("a", "");

        Assert.Equal(HttpMethod.Put, stub.LastMethod);
        Assert.Equal("", Assert.Single(stub.LastFormData).Value);
    }

    [Fact]
    public async Task Copy_reports_the_targets_that_failed()
    {
        var (client, stub) = WebhookHarness.BuildClient(
            body: "{\"message\":\"m\",\"failed_copies\":[{\"account_id\":\"2\",\"name\":\"y\",\"domain\":\"d\"}]}");

        var failed = await client.Templates.CopyAsync(
            "a",
            new[] { new TemplateCopyTarget { AccountId = "1", Name = "x" }, new TemplateCopyTarget { AccountId = "2", Name = "y", Domain = "d" } },
            new List<string> { "v1" });

        Assert.Equal(Root + "/a/copy", stub.LastRequestUri!.AbsolutePath);
        Assert.Equal(
            "{\"requests\":[{\"account_id\":\"1\",\"name\":\"x\"},{\"account_id\":\"2\",\"name\":\"y\",\"domain\":\"d\"}],\"source_versions\":[\"v1\"]}",
            stub.LastBody);
        Assert.Equal("y", Assert.Single(failed).Name);
    }

    [Fact]
    public async Task Lists_follow_pages_on_the_clients_own_host_and_path()
    {
        // The next link names the template by an internal id, and here another host: neither may be used.
        var stub = new StubHttpMessageHandler(HttpStatusCode.OK)
        {
            ResponseSelector = i => (HttpStatusCode.OK, i switch
            {
                0 => "{\"template\":{\"name\":\"a\",\"versions\":[" + Version + "]},\"paging\":{\"next\":\"https://evil.example/v3/d/templates/INTERNAL/versions?page=next&p=v1&limit=1\"}}",
                1 => "{\"template\":{\"name\":\"a\",\"versions\":null},\"paging\":{\"next\":\"https://evil.example/x?page=next&p=v1&limit=1\"}}",
                2 => "{\"items\":[{\"name\":\"a\"}],\"paging\":{\"next\":\"https://api.mailgun.net" + Root + "?page=next&p=a\"}}",
                _ => "{\"items\":null,\"paging\":{}}",
            }),
        };
        var client = WebhookHarness.BuildClient(stub);

        Assert.Equal("v1", Assert.Single(await ToListAsync(client.Templates.ListVersionsAsync("a", pageSize: 1))).Tag);
        Assert.Equal("a", Assert.Single(await ToListAsync(client.Templates.ListAsync())).Name);

        Assert.Equal(
            new List<string>
            {
                $"https://api.mailgun.net{Root}/a/versions?limit=1",
                $"https://api.mailgun.net{Root}/a/versions?page=next&p=v1&limit=1",
                $"https://api.mailgun.net{Root}",
                $"https://api.mailgun.net{Root}?page=next&p=a",
            },
            stub.Requests.Select(r => r.RequestUri!.AbsoluteUri));
    }

    [Fact]
    public async Task A_page_that_points_to_itself_is_not_followed_forever()
    {
        var (client, stub) = WebhookHarness.BuildClient(
            body: "{\"items\":[{\"name\":\"a\"}],\"paging\":{\"next\":\"https://api.mailgun.net" + Root + "?page=next&p=a\"}}");

        await Assert.ThrowsAsync<MailgunnerException>(() => ToListAsync(client.Templates.ListAsync()));

        Assert.Equal(2, stub.Requests.Count);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"template\":null}")]
    [InlineData("{\"template\":{}}")]
    public async Task Malformed_response_is_a_protocol_error(string body)
    {
        var (client, _) = WebhookHarness.BuildClient(body: body);

        await Assert.ThrowsAsync<MailgunnerException>(() => client.Templates.GetAsync("a"));
        await Assert.ThrowsAsync<MailgunnerException>(() => client.Templates.GetVersionAsync("a", "v1"));
    }

    [Fact]
    public async Task Invalid_arguments_issue_no_request()
    {
        var (client, stub) = WebhookHarness.BuildClient(body: Envelope);
        var templates = client.Templates;
        var broken = new TemplateVersionContent { Template = "t" };
        broken.Headers["Subject"] = "a\r\nBcc: x@example.com";

        // A blank or ".." name would turn these into requests for the whole template list.
        await Assert.ThrowsAsync<ArgumentException>(() => templates.DeleteAsync(" "));
        await Assert.ThrowsAsync<ArgumentException>(() => templates.DeleteVersionAsync("a", ".."));
        await Assert.ThrowsAsync<ArgumentException>(() => templates.CreateAsync(new NewMailgunTemplate()));
        await Assert.ThrowsAsync<ArgumentException>(
            () => templates.CreateAsync(new NewMailgunTemplate { Name = "a", VersionTag = "v1" }));
        await Assert.ThrowsAsync<ArgumentException>(
            () => templates.CreateVersionAsync("a", "v1", new TemplateVersionContent()));
        await Assert.ThrowsAsync<ArgumentException>(() => templates.CreateVersionAsync("a", "v1", broken));
        await Assert.ThrowsAsync<ArgumentException>(() => templates.CopyAsync("a", Array.Empty<TemplateCopyTarget>()));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ToListAsync(templates.ListAsync(pageSize: 101)));

        Assert.Empty(stub.Requests);
    }
}
