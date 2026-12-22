# Building from source
[← All Mailgunner docs](https://github.com/gberikov/Mailgunner/blob/master/README.md#documentation)

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) (see `global.json`).

```bash
dotnet restore
dotnet build Mailgunner.slnx -c Release
dotnet test --solution Mailgunner.slnx -c Release
```

Tests run fully offline — no network access or Mailgun credentials are required.

Live integration tests (`tests/Mailgunner.IntegrationTests`) run only when `Mailgun__RunLiveTests=true`
is set together with the `Mailgun__*` variables from the
[sample section](https://github.com/gberikov/Mailgunner/blob/master/docs/getting-started.md#run-the-sample);
otherwise every test reports `Skipped` and the suite stays green. The separate switch is there because
the sample uses the same variables: having them exported does not change your account during a normal
test run. CI and the release workflow run the offline projects only.

```bash
export Mailgun__RunLiveTests=true
dotnet test --project tests/Mailgunner.IntegrationTests
```

The suppression and webhook tests need an API key with management permissions, not a Domain Sending Key.
Run them against a sandbox domain. Sends use `MailgunSendOptions.TestMode`, so nothing is delivered.
Each test removes the suppression entry or webhook it created, also when it fails partway; if the removal
itself fails, the test output says so. The webhook test is skipped when the domain already has a webhook
for the event type it uses, so it never touches yours.


## Project layout

| Path | Purpose |
|------|---------|
| `src/Mailgunner/` | The publishable library. |
| `src/Mailgunner.AspNetCore/` | The publishable webhook endpoint for ASP.NET Core. |
| `tests/Mailgunner.Tests/` | Offline xUnit test suite. |
| `tests/Mailgunner.NetFxTests/` | net48 tests exercising the netstandard2.0 build (Windows CI leg). |
| `tests/Mailgunner.IntegrationTests/` | Opt-in live tests against a real Mailgun account (see above). |
| `Directory.Build.props` | Shared build/quality/package settings. |
| `Directory.Packages.props` | Central Package Management (pinned versions). |
| `.editorconfig` | Build-enforced style & analyzer rules. |

