using Meldeplattform.Application.Persistence;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Application.Identity;
using Meldeplattform.Infrastructure.Persistence;
using Meldeplattform.Infrastructure.Persistence.Repositories;
using Meldeplattform.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization;
using Meldeplattform.Application.Files;
using Meldeplattform.Infrastructure.Files;
using Microsoft.Extensions.Hosting;
using Meldeplattform.Application.Results;
using Meldeplattform.Infrastructure.Results;
using Meldeplattform.Application.Retention;
using Meldeplattform.Infrastructure.Retention;
using Meldeplattform.Application.Audit;
using Meldeplattform.Infrastructure.Audit;

namespace Meldeplattform.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("A PostgreSQL connection string is required.", nameof(connectionString));
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString));
        services.AddHttpContextAccessor();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IUploadedFileRepository, UploadedFileRepository>();
        services.AddScoped<IReportUploadService, ReportUploadService>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IMalwareScanner, ClamAvScanner>();
        services.AddHostedService<QuarantineCleanupService>();
        services.AddScoped<IRetentionPurgeService, RetentionPurgeService>();
        services.AddHostedService<RetentionPurgeHostedService>();
        services.AddScoped<IResultRepository, ResultRepository>();
        services.AddScoped<IResultService, ResultService>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<IAuditEventRepository, AuditEventRepository>();
        services.AddScoped<IAuditRecorder, AuditRecorder>();
        services.AddScoped<IAuditEventQuery, AuditEventQuery>();
        services.AddHostedService<AuditRetentionHostedService>();
        services.AddScoped<IUnitOfWork>(provider =>
            provider.GetRequiredService<ApplicationDbContext>());
        services.AddScoped<IAccountSignInService, AccountSignInService>();
        services.AddScoped<IUserAdministrationService, UserAdministrationService>();
        services.AddScoped<AuthorizationPrincipalVerifier>();
        services.AddScoped<IAuthorizationHandler, ActiveAccountAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, MfaAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, GroupManagementAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, SurveyParticipationAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, OpenSurveyAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, ReportOwnerAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, UploadedFileOwnerAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, PublishedResultParticipantAuthorizationHandler>();
        services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, MfaClaimsPrincipalFactory>();
        services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            options.AddPolicy(AuthorizationPolicies.Authenticated, policy =>
                policy.RequireAuthenticatedUser());
            options.AddPolicy(AuthorizationPolicies.ActiveAccount, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new ActiveAccountRequirement()));
            options.AddPolicy(AuthorizationPolicies.ActiveMfaAccount, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new ActiveAccountRequirement(), new MfaConfiguredRequirement()));
            options.AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
                policy.RequireRole(AuthorizationRoles.Admin)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new ActiveAccountRequirement(), new MfaConfiguredRequirement()));
            options.AddPolicy(AuthorizationPolicies.ReporterOnly, policy =>
                policy.RequireRole(AuthorizationRoles.Reporter)
                    .RequireAuthenticatedUser()
                    .AddRequirements(new ActiveAccountRequirement(), new MfaConfiguredRequirement()));
            options.AddPolicy(AuthorizationPolicies.AdminOrReporter, policy =>
                policy.RequireAssertion(context =>
                        context.User.IsInRole(AuthorizationRoles.Admin) ||
                        context.User.IsInRole(AuthorizationRoles.Reporter))
                    .RequireAuthenticatedUser()
                    .AddRequirements(new ActiveAccountRequirement(), new MfaConfiguredRequirement()));
        });
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequiredLength = 16;
                options.Password.RequiredUniqueChars = 4;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.SignIn.RequireConfirmedAccount = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        return services;
    }
}
