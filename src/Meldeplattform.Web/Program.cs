using Meldeplattform.Infrastructure;
using Meldeplattform.Application.Identity;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Web.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;
using System.Buffers.Text;
using Meldeplattform.Web.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

var postgresConnection = builder.Configuration["Meldeplattform:PostgresConnection"];
if (string.IsNullOrWhiteSpace(postgresConnection))
{
    throw new InvalidOperationException(
        "Meldeplattform:PostgresConnection must be configured.");
}

builder.Services.AddInfrastructure(postgresConnection);

var passkeyServerDomain = builder.Configuration["Meldeplattform:Passkey:ServerDomain"];
builder.Services.Configure<IdentityPasskeyOptions>(options =>
{
    options.AuthenticatorTimeout = TimeSpan.FromMinutes(5);
    options.ChallengeSize = 32;
    options.UserVerificationRequirement = "required";
    options.ResidentKeyRequirement = "preferred";
    options.AttestationConveyancePreference = "none";
    if (!string.IsNullOrWhiteSpace(passkeyServerDomain))
    {
        options.ServerDomain = passkeyServerDomain;
    }
});

var keyPath = builder.Configuration["Meldeplattform:DataProtection:KeyPath"];
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(keyPath))
{
    throw new InvalidOperationException(
        "Meldeplattform:DataProtection:KeyPath must be configured in production.");
}

if (!string.IsNullOrWhiteSpace(keyPath))
{
    var directory = new DirectoryInfo(keyPath);
    if (!directory.Exists)
    {
        directory.Create();
    }

    builder.Services.AddDataProtection()
        .SetApplicationName("Meldeplattform")
        .PersistKeysToFileSystem(directory);
}
else
{
    builder.Services.AddDataProtection()
        .SetApplicationName("Meldeplattform");
}

builder.Services.AddScoped<BootstrapAdminSeeder>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Meldeplattform.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.Cookie.MaxAge = TimeSpan.FromHours(8);
    options.LoginPath = "/auth/login";
    options.LogoutPath = "/auth/logout";
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<BootstrapAdminSeeder>();
    await seeder.SeedAsync();
}

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapPost("/auth/login", async (
    IAccountSignInService signIn,
    HttpContext httpContext,
    LoginRequest request,
    CancellationToken cancellationToken) =>
{
    var result = await signIn.PasswordSignInAsync(
        request.UserName,
        request.Password,
        cancellationToken);

    if (result == AccountSignInResult.Succeeded)
    {
        return Results.Redirect("/");
    }
    if (result == AccountSignInResult.RequiresTwoFactor)
    {
        return Results.Redirect("/auth/mfa");
    }

    httpContext.Response.Headers.Append("Cache-Control", "no-store");
    return Results.Redirect("/auth/login?error=invalid");
}).WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/logout", async (
    IAccountSignInService signIn,
    CancellationToken cancellationToken) =>
{
    await signIn.SignOutAsync(cancellationToken);
    return Results.Redirect("/");
}).WithMetadata(new ValidateAntiForgeryTokenAttribute())
  .RequireAuthorization(AuthorizationPolicies.Authenticated);

app.MapPost("/auth/passkey/request-options", async (
    HttpContext httpContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IAntiforgery antiforgery,
    string? username,
    CancellationToken cancellationToken) =>
{
    await antiforgery.ValidateRequestAsync(httpContext);
    var user = string.IsNullOrWhiteSpace(username)
        ? null
        : await userManager.FindByNameAsync(username);

    if (user is not null && (!user.IsActive || !user.EmailConfirmed))
    {
        user = null;
    }

    var json = await signInManager.MakePasskeyRequestOptionsAsync(user);
    return Results.Text(json, "application/json");
}).WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/passkey/sign-in", async (
    HttpContext httpContext,
    IAccountSignInService signIn,
    SignInManager<ApplicationUser> signInManager,
    PasskeyLoginRequest request,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.CredentialJson))
    {
        return Results.Redirect("/auth/login?error=invalid");
    }

    var result = await signIn.PasskeySignInAsync(
        request.CredentialJson,
        cancellationToken);

    return result switch
    {
        AccountSignInResult.Succeeded => Results.Redirect("/"),
        AccountSignInResult.LockedOut => Results.Redirect("/auth/login?error=locked"),
        _ => Results.Redirect("/auth/login?error=invalid")
    };
}).WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/passkey/creation-options", async (
    HttpContext httpContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IAntiforgery antiforgery,
    CancellationToken cancellationToken) =>
{
    await antiforgery.ValidateRequestAsync(httpContext);
    var user = await userManager.GetUserAsync(httpContext.User);
    if (user is null)
    {
        return Results.NotFound();
    }

    var userName = await userManager.GetUserNameAsync(user) ?? "user";
    var json = await signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
    {
        Id = user.Id.ToString(),
        Name = userName,
        DisplayName = userName
    });
    return Results.Text(json, "application/json");
}).RequireAuthorization(AuthorizationPolicies.ActiveAccount)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/passkey/attest", async (
    HttpContext httpContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    PasskeyAttestationRequest request,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.CredentialJson))
    {
        return Results.Redirect("/auth/mfa/passkey?error=invalid");
    }

    var user = await userManager.GetUserAsync(httpContext.User);
    if (user is null)
    {
        return Results.Redirect("/auth/login");
    }

    var passkeys = await userManager.GetPasskeysAsync(user);
    if (passkeys.Count >= 10)
    {
        return Results.Redirect("/auth/mfa/passkey?error=limit");
    }

    var attestation = await signInManager.PerformPasskeyAttestationAsync(request.CredentialJson);
    if (!attestation.Succeeded)
    {
        return Results.Redirect("/auth/mfa/passkey?error=invalid");
    }

    var addResult = await userManager.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
    if (!addResult.Succeeded)
    {
        return Results.Redirect("/auth/mfa/passkey?error=invalid");
    }

    await userManager.UpdateSecurityStampAsync(user);
    await signInManager.RefreshSignInAsync(user);
    return Results.Redirect("/auth/mfa/setup-required");
}).RequireAuthorization(AuthorizationPolicies.ActiveAccount)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/mfa/verify", async (
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    MfaVerifyRequest request,
    CancellationToken cancellationToken) =>
{
    var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
    if (user is null)
    {
        return Results.Redirect("/auth/login");
    }

    var code = (request.Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
    var result = await signInManager.TwoFactorAuthenticatorSignInAsync(
        code,
        request.RememberMe,
        request.RememberMachine);

    if (result.Succeeded)
    {
        return Results.Redirect("/");
    }

    if (result.IsLockedOut)
    {
        return Results.Redirect("/auth/login?error=locked");
    }

    return Results.Redirect("/auth/mfa?error=invalid");
}).WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/mfa/recovery", async (
    SignInManager<ApplicationUser> signInManager,
    RecoveryVerifyRequest request,
    CancellationToken cancellationToken) =>
{
    var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
    if (user is null)
    {
        return Results.Redirect("/auth/login");
    }

    var result = await signInManager.TwoFactorRecoveryCodeSignInAsync(
        (request.Code ?? string.Empty).Replace(" ", string.Empty));

    return result.Succeeded
        ? Results.Redirect("/auth/mfa/setup-required")
        : result.IsLockedOut
            ? Results.Redirect("/auth/login?error=locked")
            : Results.Redirect("/auth/mfa?error=recovery");
}).WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.Run();

public partial class Program;

public sealed record LoginRequest(string UserName, string Password);
public sealed record PasskeyLoginRequest(string? CredentialJson);
public sealed record PasskeyAttestationRequest(string? CredentialJson);
public sealed record MfaVerifyRequest(string? Code, bool RememberMe, bool RememberMachine);
public sealed record RecoveryVerifyRequest(string? Code);
