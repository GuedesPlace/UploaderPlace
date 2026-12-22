using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Meldeplattform.IntegrationTests;

public sealed class WebSmokeTests : IClassFixture<IdentityWebApplicationFactory>
{
    private readonly IdentityWebApplicationFactory _factory;

    public WebSmokeTests(IdentityWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Root_page_is_reachable()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/");

        Assert.True(
            response.IsSuccessStatusCode,
            $"Expected a successful response, but received {(int)response.StatusCode}.");
    }
}

public sealed class IdentityWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Meldeplattform:PostgresConnection"] =
                    "Host=localhost;Port=5432;Database=meldeplattform_test;Username=test;Password=test"
            });
        });
    }
}
