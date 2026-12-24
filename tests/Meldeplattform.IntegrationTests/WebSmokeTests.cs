using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Authorization;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Identity;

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
    public async Task SignInService_IsMocked_WithoutDatabaseBackend()
    {
        using var scope = _factory.Services.CreateScope();
        var signIn = scope.ServiceProvider.GetRequiredService<IAccountSignInService>();
        var result = await signIn.PasswordSignInAsync("bootstrap-user", "irrelevant");

        Assert.Equal(AccountSignInResult.Succeeded, result);
    }

    [Fact]
    public async Task AuthorizationPolicies_AreRegistered()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();

        foreach (var policyName in new[]
                 {
                     AuthorizationPolicies.Authenticated,
                     AuthorizationPolicies.ActiveAccount,
                     AuthorizationPolicies.ActiveMfaAccount,
                     AuthorizationPolicies.AdminOnly,
                     AuthorizationPolicies.ReporterOnly,
                     AuthorizationPolicies.AdminOrReporter
                 })
        {
            var policy = await provider.GetPolicyAsync(policyName);
            Assert.NotNull(policy);
        }
    }

    [Fact]
    public void UploadedFileAuthorizationHandler_IsRegistered()
    {
        using var scope = _factory.Services.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IAuthorizationHandler>().ToList();

        Assert.Contains(handlers, handler => handler is UploadedFileOwnerAuthorizationHandler);
    }

    [Fact]
    public async Task MfaPages_AreReachable()
    {
        using var client = _factory.CreateClient();

        using var loginResponse = await client.GetAsync("/auth/login");
        using var mfaResponse = await client.GetAsync("/auth/mfa");

        Assert.True(loginResponse.IsSuccessStatusCode);
        Assert.True(mfaResponse.IsSuccessStatusCode);
    }

    [Fact]
    public async Task LoginPage_RendersSeparatePasskeyUsernameField()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/auth/login");
        var html = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode);
        Assert.Contains("id=\"username\"", html);
        Assert.Contains("id=\"passkey-username\"", html);
        Assert.DoesNotContain("id=\"username\" id=\"username\"", html);
    }

    [Fact]
    public async Task Phase06Pages_AreNotPublicRegistration()
    {
        using var client = _factory.CreateClient();

        using var activateResponse = await client.GetAsync(
            $"/invite/{Guid.NewGuid()}");
        var activateHtml = await activateResponse.Content.ReadAsStringAsync();
        using var registerResponse = await client.GetAsync("/auth/register");
        using var inviteResponse = await client.GetAsync("/admin/users");
        var inviteHtml = await inviteResponse.Content.ReadAsStringAsync();

        Assert.True(activateResponse.IsSuccessStatusCode);
        Assert.Contains("id=\"invite-token\"", activateHtml);
        Assert.DoesNotContain("?Token=", activateHtml);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, registerResponse.StatusCode);
        Assert.DoesNotContain("Benutzer einladen", inviteHtml);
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
                    "Host=localhost;Port=5432;Database=meldeplattform_mock;Username=mock;Password=mock",
                ["Meldeplattform:Identity:EnableBootstrapAdmin"] = "false"
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped<IAccountSignInService, MockAccountSignInService>();
        });
    }
}

public sealed class MockAccountSignInService : IAccountSignInService
{
    public Task<AccountSignInResult> PasswordSignInAsync(
        string userName,
        string password,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(AccountSignInResult.Succeeded);
    }

    public Task<AccountSignInResult> PasskeySignInAsync(
        string credentialJson,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(AccountSignInResult.Succeeded);
    }

    public Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
