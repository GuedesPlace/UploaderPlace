using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.Http;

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

    [Fact]
    public async Task BootstrapAdmin_CanSignIn_WhenEnabled()
    {
        var testConnection = Environment.GetEnvironmentVariable("MELDEPLATTFORM_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(testConnection))
        {
            return;
        }

        var bootstrapUserName = $"bootstrap-{Guid.NewGuid():N}@example.invalid";
        const string bootstrapPassword = "BootstrapAdmin#Password123";

        using var factory = new BootstrapIdentityWebApplicationFactory(
            testConnection,
            bootstrapUserName,
            bootstrapPassword);

        using var scope = factory.Services.CreateScope();
        var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        httpContextAccessor.HttpContext = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };
        var signIn = scope.ServiceProvider.GetRequiredService<IAccountSignInService>();
        var result = await signIn.PasswordSignInAsync(bootstrapUserName, bootstrapPassword);

        Assert.Equal(AccountSignInResult.Succeeded, result);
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

public sealed class BootstrapIdentityWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly string _bootstrapUserName;
    private readonly string _bootstrapPassword;
    private readonly string? _previousBootstrapPassword;

    public BootstrapIdentityWebApplicationFactory(
        string connectionString,
        string bootstrapUserName,
        string bootstrapPassword)
    {
        _connectionString = connectionString;
        _bootstrapUserName = bootstrapUserName;
        _bootstrapPassword = bootstrapPassword;
        _previousBootstrapPassword = Environment.GetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD");
        Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", _bootstrapPassword);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Meldeplattform:PostgresConnection"] = _connectionString,
                ["Meldeplattform:Identity:EnableBootstrapAdmin"] = "true",
                ["Meldeplattform:Identity:BootstrapAdminUserName"] = _bootstrapUserName
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", _previousBootstrapPassword);
        base.Dispose(disposing);
    }
}
