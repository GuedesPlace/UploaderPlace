using Meldeplattform.Infrastructure;
using Meldeplattform.Application.Identity;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Web.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var postgresConnection = builder.Configuration["Meldeplattform:PostgresConnection"];
if (string.IsNullOrWhiteSpace(postgresConnection))
{
    throw new InvalidOperationException(
        "Meldeplattform:PostgresConnection must be configured.");
}

builder.Services.AddInfrastructure(postgresConnection);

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

app.Run();

public partial class Program;

public sealed record LoginRequest(string UserName, string Password);
