using Microsoft.AspNetCore.Mvc.Testing;

namespace Meldeplattform.IntegrationTests;

public sealed class WebSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public WebSmokeTests(WebApplicationFactory<Program> factory)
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
