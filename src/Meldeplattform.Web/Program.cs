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
using Meldeplattform.Web.Identity;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using System.Data;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Meldeplattform.Application.Files;
using Meldeplattform.Infrastructure.Files;
using Microsoft.AspNetCore.Authorization;
using Meldeplattform.Domain;
using Meldeplattform.Application.Audit;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 105 * 1024 * 1024;
});
const string MfaRateLimitPolicy = "mfa-verification";
const string PasskeyRateLimitPolicy = "passkey-options";
var maxPasskeysPerUser = builder.Configuration.GetValue<int?>("Meldeplattform:Passkey:MaxPerUser") ?? 5;
if (maxPasskeysPerUser < 1)
{
    throw new InvalidOperationException("Meldeplattform:Passkey:MaxPerUser must be at least 1.");
}
var idleTimeoutMinutes = builder.Configuration.GetValue<int?>("Meldeplattform:Session:IdleTimeoutMinutes") ?? 30;
if (idleTimeoutMinutes <= 0)
{
    throw new InvalidOperationException("Meldeplattform:Session:IdleTimeoutMinutes must be greater than zero.");
}
var absoluteTimeoutHours = builder.Configuration.GetValue<int?>("Meldeplattform:Session:AbsoluteTimeoutHours") ?? 8;
if (absoluteTimeoutHours <= 0)
{
    throw new InvalidOperationException("Meldeplattform:Session:AbsoluteTimeoutHours must be greater than zero.");
}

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
builder.Services.Configure<LocalFileStorageOptions>(
    builder.Configuration.GetSection(LocalFileStorageOptions.SectionName));
builder.Services.Configure<ClamAvScannerOptions>(
    builder.Configuration.GetSection(ClamAvScannerOptions.SectionName));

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
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter(MfaRateLimitPolicy, limiterOptions =>
    {
        limiterOptions.PermitLimit = 5;
        limiterOptions.Window = TimeSpan.FromMinutes(15);
        limiterOptions.QueueLimit = 0;
        limiterOptions.AutoReplenishment = true;
    });
    options.AddFixedWindowLimiter(PasskeyRateLimitPolicy, limiterOptions =>
    {
        limiterOptions.PermitLimit = 20;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
        limiterOptions.AutoReplenishment = true;
    });
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Meldeplattform.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(idleTimeoutMinutes);
    options.Cookie.MaxAge = TimeSpan.FromHours(absoluteTimeoutHours);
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
app.UseRateLimiter();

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
}).RequireRateLimiting(PasskeyRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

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
}).RequireRateLimiting(PasskeyRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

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
    if ((await userManager.GetPasskeysAsync(user)).Count >= maxPasskeysPerUser)
    {
        return Results.BadRequest(new { error = "limit" });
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
  .RequireRateLimiting(PasskeyRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/passkey/attest", async (
    HttpContext httpContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext dbContext,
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

    await using var transaction = await dbContext.Database.BeginTransactionAsync(
        IsolationLevel.Serializable,
        cancellationToken);
    await dbContext.Database.ExecuteSqlInterpolatedAsync(
        $"""SELECT "Id" FROM "AspNetUsers" WHERE "Id" = {user.Id} FOR UPDATE""",
        cancellationToken);

    var passkeys = await userManager.GetPasskeysAsync(user);
    if (passkeys.Count >= maxPasskeysPerUser)
    {
        await transaction.RollbackAsync(cancellationToken);
        return Results.Redirect("/auth/mfa/passkey?error=limit");
    }

    var attestation = await signInManager.PerformPasskeyAttestationAsync(request.CredentialJson);
    if (!attestation.Succeeded)
    {
        await transaction.RollbackAsync(cancellationToken);
        return Results.Redirect("/auth/mfa/passkey?error=invalid");
    }

    var addResult = await userManager.AddOrUpdatePasskeyAsync(user, attestation.Passkey);
    if (!addResult.Succeeded)
    {
        await transaction.RollbackAsync(cancellationToken);
        return Results.Redirect("/auth/mfa/passkey?error=invalid");
    }

    await userManager.UpdateSecurityStampAsync(user);
    await signInManager.RefreshSignInAsync(user);
    await transaction.CommitAsync(cancellationToken);
    return Results.Redirect("/auth/mfa/setup-required");
}).RequireAuthorization(AuthorizationPolicies.ActiveAccount)
  .RequireRateLimiting(PasskeyRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/mfa/verify", async (
    SignInManager<ApplicationUser> signInManager,
    ILoggerFactory loggerFactory,
    [Microsoft.AspNetCore.Mvc.FromForm] MfaVerifyRequest request,
    CancellationToken cancellationToken) =>
{
    var logger = loggerFactory.CreateLogger("MfaVerifyEndpoint");
    var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
    if (user is null)
    {
        logger.LogWarning("MFA verify request rejected because no two-factor user context exists.");
        return Results.Redirect("/auth/login");
    }

    var code = (request.Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
    if (!Regex.IsMatch(code, "^[0-9]{6}$"))
    {
        logger.LogWarning("MFA verify request rejected due to invalid code format for user '{UserId}'.", user.Id);
        return Results.Redirect("/auth/mfa?error=invalid");
    }
    var result = await signInManager.TwoFactorAuthenticatorSignInAsync(
        code,
        request.RememberMe,
        request.RememberMachine);

    if (result.Succeeded)
    {
        logger.LogInformation("MFA verify succeeded for user '{UserId}'.", user.Id);
        return Results.Redirect("/");
    }

    if (result.IsLockedOut)
    {
        logger.LogWarning("MFA verify locked out user '{UserId}'.", user.Id);
        return Results.Redirect("/auth/login?error=locked");
    }

    logger.LogWarning("MFA verify failed for user '{UserId}'.", user.Id);
    return Results.Redirect("/auth/mfa?error=invalid");
}).RequireRateLimiting(MfaRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/auth/mfa/recovery", async (
    SignInManager<ApplicationUser> signInManager,
    ILoggerFactory loggerFactory,
    [Microsoft.AspNetCore.Mvc.FromForm] RecoveryVerifyRequest request,
    CancellationToken cancellationToken) =>
{
    var logger = loggerFactory.CreateLogger("MfaRecoveryEndpoint");
    var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
    if (user is null)
    {
        logger.LogWarning("MFA recovery request rejected because no two-factor user context exists.");
        return Results.Redirect("/auth/login");
    }

    var recoveryCode = (request.Code ?? string.Empty).Replace(" ", string.Empty);
    if (string.IsNullOrWhiteSpace(recoveryCode))
    {
        logger.LogWarning("MFA recovery request rejected due to empty recovery code for user '{UserId}'.", user.Id);
        return Results.Redirect("/auth/mfa?error=recovery");
    }
    var result = await signInManager.TwoFactorRecoveryCodeSignInAsync(recoveryCode);

    if (result.Succeeded)
    {
        logger.LogInformation("MFA recovery succeeded for user '{UserId}'.", user.Id);
    }
    else if (result.IsLockedOut)
    {
        logger.LogWarning("MFA recovery locked out user '{UserId}'.", user.Id);
    }
    else
    {
        logger.LogWarning("MFA recovery failed for user '{UserId}'.", user.Id);
    }

    return result.Succeeded
        ? Results.Redirect("/auth/mfa/setup-required")
        : result.IsLockedOut
            ? Results.Redirect("/auth/login?error=locked")
            : Results.Redirect("/auth/mfa?error=recovery");
}).RequireRateLimiting(MfaRateLimitPolicy)
  .WithMetadata(new ValidateAntiForgeryTokenAttribute());

app.MapPost("/reports/upload", async (
    HttpContext httpContext,
    HttpRequest request,
    UserManager<ApplicationUser> userManager,
    IReportUploadService uploadService,
    CancellationToken cancellationToken) =>
{
    var user = await userManager.GetUserAsync(httpContext.User);
    if (user is null)
    {
        return Results.Redirect("/auth/login");
    }
    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new { error = "multipart_required" });
    }

    var form = await request.ReadFormAsync(cancellationToken);
    if (!Guid.TryParse(form["surveyId"], out var surveyId))
    {
        return Results.BadRequest(new { error = "survey_required" });
    }

    var uploadFiles = new List<ReportUploadFile>();
    foreach (var file in form.Files)
    {
        uploadFiles.Add(new ReportUploadFile(
            file.FileName,
            file.ContentType,
            file.Length,
            file.OpenReadStream()));
    }

    var result = await uploadService.UploadAsync(
        user.Id,
        surveyId,
        form["description"].ToString(),
        uploadFiles,
        cancellationToken);

    foreach (var uploadFile in uploadFiles)
    {
        await uploadFile.Content.DisposeAsync();
    }

    if (!result.Succeeded)
    {
        return Results.Redirect($"/reports?error={Uri.EscapeDataString(result.Error ?? "upload_failed")}");
    }

    return Results.Redirect($"/reports/{result.ReportId}");
}).RequireAuthorization(AuthorizationPolicies.ReporterOnly)
  .WithMetadata(new RequestSizeLimitAttribute(
      105 * 1024 * 1024),
      new ValidateAntiForgeryTokenAttribute());

app.MapGet("/files/{fileId:guid}", async (
    Guid fileId,
    HttpContext httpContext,
    ApplicationDbContext dbContext,
    IAuthorizationService authorization,
    IFileStorage fileStorage,
    CancellationToken cancellationToken) =>
{
    var file = await dbContext.UploadedFiles
        .Include(item => item.Report)
        .SingleOrDefaultAsync(item => item.Id == fileId, cancellationToken);
    if (file is null || file.Report is null)
    {
        return Results.NotFound();
    }

    var authorizationResult = await authorization.AuthorizeAsync(
        httpContext.User,
        file,
        new UploadedFileOwnerRequirement());
    if (!authorizationResult.Succeeded)
    {
        return Results.NotFound();
    }

    if (file.StorageStatus != FileStorageStatus.Stored)
    {
        return Results.NotFound();
    }

    var report = file.Report;
    var now = DateTimeOffset.UtcNow;
    if (RetentionPolicy.IsExpired(report.ExpiresAtUtc, now) ||
        report.Status == ReportStatus.Expired)
    {
        return Results.NotFound();
    }

    var stream = await fileStorage.OpenActiveAsync(file.StorageKey, cancellationToken);
    if (stream is null)
    {
        return Results.NotFound();
    }

    httpContext.Response.Headers.CacheControl = "no-store";
    httpContext.Response.Headers.Pragma = "no-cache";
    httpContext.Response.Headers.XContentTypeOptions = "nosniff";
    httpContext.Response.Headers.Append("Content-Security-Policy", "default-src 'none'");

    var safeName = Path.GetFileName(file.OriginalName);
    return Results.Stream(
        stream,
        file.ValidatedMediaType ?? "application/octet-stream",
        safeName,
        enableRangeProcessing: false);
}).RequireAuthorization(AuthorizationPolicies.AdminOrReporter);

static string Csv(string? value)
{
    var escaped = (value ?? string.Empty).Replace("\"", "\"\"");
    return $"\"{escaped}\"";
}

static string? TrimOrNull(string? value)
{
    return string.IsNullOrWhiteSpace(value)
        ? null
        : value.Trim();
}

static AuditFilter BuildAuditFilter(HttpRequest request)
{
    var query = request.Query;
    return new AuditFilter(
        null,
        null,
        TrimOrNull(query["action"]),
        TrimOrNull(query["resourceType"]),
        TrimOrNull(query["outcome"]),
        TrimOrNull(query["resourceId"]));
}

app.MapGet("/admin/audit/export.csv", async (
    HttpContext httpContext,
    IAuditEventQuery auditQuery,
    CancellationToken cancellationToken) =>
{
    var export = await auditQuery.ExportAsync(
        BuildAuditFilter(httpContext.Request),
        AuditExportDefaults.MaxEntries,
        cancellationToken);

    var builder = new StringBuilder();
    builder.AppendLine("occurred_at_utc,actor_user_id,action,resource_type,resource_id,outcome,correlation_id,redacted_context_json");
    foreach (var item in export.Items)
    {
        builder.AppendLine(string.Join(",",
            Csv(item.OccurredAtUtc.ToString("O")),
            Csv(item.ActorUserId?.ToString()),
            Csv(item.Action),
            Csv(item.ResourceType),
            Csv(item.ResourceId),
            Csv(item.Outcome),
            Csv(item.CorrelationId.ToString()),
            Csv(item.RedactedContextJson)));
    }

    httpContext.Response.Headers.Append("X-Audit-Export-Limit", export.AppliedLimit.ToString());
    httpContext.Response.Headers.Append("X-Audit-Export-Truncated", export.IsTruncated ? "true" : "false");
    return Results.File(
        Encoding.UTF8.GetBytes(builder.ToString()),
        "text/csv",
        "audit-export.csv");
}).RequireAuthorization(AuthorizationPolicies.AdminOnly);

app.MapGet("/admin/audit/export.json", async (
    HttpContext httpContext,
    IAuditEventQuery auditQuery,
    CancellationToken cancellationToken) =>
{
    var export = await auditQuery.ExportAsync(
        BuildAuditFilter(httpContext.Request),
        AuditExportDefaults.MaxEntries,
        cancellationToken);
    var payload = export.Items.Select(item => new
    {
        occurredAtUtc = item.OccurredAtUtc,
        actorUserId = item.ActorUserId,
        action = item.Action,
        resourceType = item.ResourceType,
        resourceId = item.ResourceId,
        outcome = item.Outcome,
        correlationId = item.CorrelationId,
        redactedContext = item.RedactedContextJson
    });
    httpContext.Response.Headers.Append("X-Audit-Export-Limit", export.AppliedLimit.ToString());
    httpContext.Response.Headers.Append("X-Audit-Export-Truncated", export.IsTruncated ? "true" : "false");
    var json = JsonSerializer.Serialize(payload);
    return Results.Text(json, "application/json");
}).RequireAuthorization(AuthorizationPolicies.AdminOnly);

app.Run();

public partial class Program;

public sealed record LoginRequest(string UserName, string Password);
public sealed record PasskeyLoginRequest(string? CredentialJson);
public sealed record PasskeyAttestationRequest(string? CredentialJson);
public sealed record MfaVerifyRequest(string? Code, bool RememberMe, bool RememberMachine);
public sealed record RecoveryVerifyRequest(string? Code);
