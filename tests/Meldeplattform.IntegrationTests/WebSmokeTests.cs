using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Meldeplattform.Application.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Authorization;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Application.Audit;
using Meldeplattform.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.Extensions.Options;
using System.Text.Json;
using Meldeplattform.Web.Components.Pages;
using Microsoft.Extensions.Logging;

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

public sealed class AuditExportTests : IClassFixture<AuditExportWebApplicationFactory>
{
    private readonly AuditExportWebApplicationFactory _factory;

    public AuditExportTests(AuditExportWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AdminAuditCsvExport_UsesLimitFilterAndEmptyActorField()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/admin/audit/export.csv?action=auth.login&resourceType=Account&resourceId=resource-1&outcome=Succeeded");
        var csv = await response.Content.ReadAsStringAsync();
        var query = _factory.Query;

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(AuditExportDefaults.MaxEntries.ToString(), response.Headers.GetValues("X-Audit-Export-Limit").Single());
        Assert.Equal("true", response.Headers.GetValues("X-Audit-Export-Truncated").Single());
        Assert.NotNull(query.LastFilter);
        Assert.Equal("auth.login", query.LastFilter!.Action);
        Assert.Equal("Account", query.LastFilter.ResourceType);
        Assert.Equal("resource-1", query.LastFilter.ResourceId);
        Assert.Equal("Succeeded", query.LastFilter.Outcome);
        Assert.Equal(AuditExportDefaults.MaxEntries, query.LastMaxEntries);
        Assert.Contains("occurred_at_utc,actor_user_id,action,resource_type,resource_id,outcome,correlation_id,redacted_context_json", csv);
        Assert.Contains("\"\",\"auth.logout\",\"Session\",\"session-1\",\"Succeeded\"", csv);
    }

    [Fact]
    public async Task AdminAuditJsonExport_KeepsNullActor()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/admin/audit/export.json");
        var json = await response.Content.ReadAsStringAsync();

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(AuditExportDefaults.MaxEntries.ToString(), response.Headers.GetValues("X-Audit-Export-Limit").Single());
        Assert.Equal("true", response.Headers.GetValues("X-Audit-Export-Truncated").Single());

        using var document = JsonDocument.Parse(json);
        var items = document.RootElement;
        Assert.Equal(JsonValueKind.Array, items.ValueKind);
        Assert.True(items.GetArrayLength() >= 2);
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("actorUserId").ValueKind);
        Assert.Equal("auth.logout", items[0].GetProperty("action").GetString());
    }
}

public sealed class AuditExportWebApplicationFactory : WebApplicationFactory<Program>
{
    public AuditExportQuery Query { get; } = new();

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
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAdminAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAdminAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAdminAuthHandler>(
                TestAdminAuthHandler.SchemeName,
                _ => { });

            services.RemoveAll<IAuditEventQuery>();
            services.AddSingleton(Query);
            services.AddSingleton<IAuditEventQuery>(Query);
        });
    }
}

public sealed class AuditExportQuery : IAuditEventQuery
{
    public AuditFilter? LastFilter { get; private set; }
    public int LastMaxEntries { get; private set; }

    public Task<AuditPage> QueryAsync(
        AuditFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new AuditPage([], 0, page, pageSize));
    }

    public Task<AuditExportPage> ExportAsync(
        AuditFilter filter,
        int maxEntries,
        CancellationToken cancellationToken = default)
    {
        LastFilter = filter;
        LastMaxEntries = maxEntries;

        var items = new List<AuditEvent>
        {
            new(
                DateTimeOffset.UtcNow,
                null,
                "auth.logout",
                "Session",
                "session-1",
                "Succeeded",
                Guid.NewGuid(),
                null),
            new(
                DateTimeOffset.UtcNow.AddSeconds(-1),
                Guid.NewGuid(),
                "auth.login",
                "Account",
                "resource-2",
                "Succeeded",
                Guid.NewGuid(),
                "{\"status\":\"Succeeded\"}")
        };

        return Task.FromResult(new AuditExportPage(items, maxEntries, IsTruncated: true));
    }
}

public sealed class TestAdminAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "TestAdmin";

    public TestAdminAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Name, "audit-admin"),
                new Claim(ClaimTypes.Role, AuthorizationRoles.Admin),
                new Claim("active_account", "true"),
                new Claim("mfa_configured", "true")
            ],
            SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

public sealed class AdminAuditLoadContextTests
{
    [Fact]
    public void BeginLoad_CancelsPreviousToken()
    {
        using var context = new AdminAuditLoadContext();
        var (firstToken, _) = context.BeginLoad();
        var (secondToken, secondSequence) = context.BeginLoad();

        Assert.True(firstToken.IsCancellationRequested);
        Assert.False(secondToken.IsCancellationRequested);
        Assert.True(context.IsCurrent(secondSequence, secondToken));
    }

    [Fact]
    public void Dispose_CancelsCurrentToken()
    {
        var context = new AdminAuditLoadContext();
        var (token, _) = context.BeginLoad();

        context.Dispose();

        Assert.True(token.IsCancellationRequested);
    }

    [Fact]
    public void BeginLoad_AfterDispose_ReturnsNoneToken()
    {
        using var context = new AdminAuditLoadContext();
        context.Dispose();

        var (token, sequence) = context.BeginLoad();

        Assert.Equal(CancellationToken.None, token);
        Assert.Equal(0, sequence);
    }
}
