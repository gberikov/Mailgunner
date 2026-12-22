using System.Collections.Generic;
using Mailgunner.Tests.Fakes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Mailgunner.Tests.Registration;

public class UnnamedConfigurationBindingTests
{
    [Fact]
    public async Task Config_section_binding_registers_the_unnamed_client()
    {
        var fake = new CapturingHttpMessageHandler();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mailgun:Domain"] = "mg.example.com",
                ["Mailgun:SendingKey"] = "key-123",
                ["Mailgun:Region"] = "Eu",
                ["Mailgun:Retry:MaxRetryAttempts"] = "5",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddMailgunner(configuration.GetSection("Mailgun"))
                .ConfigurePrimaryHttpMessageHandler(() => fake);
        using var provider = services.BuildServiceProvider();

        var client = (MailgunnerClient)provider.GetRequiredService<IMailgunnerClient>();
        using (await client.HttpClient.GetAsync(new Uri("v3/x", UriKind.Relative)))
        {
        }

        Assert.Equal("api.eu.mailgun.net", fake.LastRequest!.RequestUri!.Host);
        Assert.Equal(5, provider.GetRequiredService<IOptions<MailgunnerOptions>>().Value.Retry.MaxRetryAttempts);
    }
}
