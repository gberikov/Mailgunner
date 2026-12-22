using Microsoft.Extensions.DependencyInjection;

namespace Mailgunner.IntegrationTests;

/// <summary>
/// Reads live credentials from the environment. Unless <c>Mailgun__RunLiveTests</c> is <c>true</c> and all
/// of them are present, <see cref="Client"/> is null and every test reports Skipped via <c>Assert.Skip</c>.
/// The separate switch matters because the sample reads the same credentials: having them exported must not
/// be enough for a solution-wide test run to change the account.
/// </summary>
internal static class Live
{
    /// <summary>Reason xunit reports for a test skipped because live credentials are not configured.</summary>
    public const string NotConfigured = "Mailgun__RunLiveTests is not true, or Mailgun__Domain / Mailgun__SendingKey / Mailgun__Region not set";

    public static readonly string? Domain = Env("Mailgun__Domain");
    public static readonly string? Recipient = Env("Mailgun__Recipients__0__Address");

    public static readonly IMailgunnerClient? Client = Build();

    /// <summary>
    /// Runs a best-effort cleanup step. A failure is written to the test output, not thrown, so it never
    /// replaces the test's real assertion failure, and callers isolate each cleanup step in its own call so
    /// one failing does not stop a sibling step. A 404 is silent: there was nothing left to remove.
    /// </summary>
    public static async System.Threading.Tasks.Task CleanupAsync(System.Func<System.Threading.Tasks.Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (MailgunnerException ex) when (ex.StatusCode == 404)
        {
        }
        catch (Exception ex) when (ex is MailgunnerException or HttpRequestException or TimeoutException or TaskCanceledException)
        {
            Xunit.TestContext.Current.TestOutputHelper?.WriteLine($"Cleanup failed, check the Mailgun account: {ex}");
        }
    }

    private static IMailgunnerClient? Build()
    {
        if (!string.Equals(Env("Mailgun__RunLiveTests"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var key = Env("Mailgun__SendingKey");
        var region = Env("Mailgun__Region");
        if (Domain is null || key is null || region is null || !Enum.TryParse<MailgunRegion>(region, ignoreCase: true, out var parsed))
        {
            return null;
        }

        var services = new ServiceCollection();
        services.AddMailgunner(Domain, key, parsed);
        return services.BuildServiceProvider().GetRequiredService<IMailgunnerClient>();
    }

    private static string? Env(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
