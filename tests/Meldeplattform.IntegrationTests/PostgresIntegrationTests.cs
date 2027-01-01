using Meldeplattform.Domain;
using Meldeplattform.Infrastructure;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Infrastructure.Persistence;
using Meldeplattform.Application.Identity;
using System.Security.Cryptography;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using Meldeplattform.Application.Authorization;
using Meldeplattform.Infrastructure.Files;
using Meldeplattform.Application.Files;
using Meldeplattform.Application.Results;
using Meldeplattform.Application.Retention;
using Meldeplattform.Infrastructure.Retention;
using Microsoft.Extensions.Logging.Abstractions;
using System.Data;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PostgresIntegrationTests
{
    private readonly PostgresFixture _fixture;

    public PostgresIntegrationTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migration_MigratesUpAndDownOnEmptySchema()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();

        Assert.True(await dbContext.Database.CanConnectAsync());
        Assert.True(await dbContext.Database.GetAppliedMigrationsAsync() is { } migrations &&
            migrations.Contains("20261221213537_InitialDatabase") &&
            migrations.Contains("20261223091421_Phase03A_GroupsAndSurveys"));

        await dbContext.Database.MigrateAsync("0");
        Assert.Empty(await dbContext.Database.GetAppliedMigrationsAsync());

        await dbContext.Database.MigrateAsync();
    }

    [Fact]
    public async Task Crud_OwnerAndExpiryGuardsAndConstraints()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var group = new ReporterGroup("Testgruppe", null, createdAt);
        dbContext.ReporterGroups.Add(group);
        var membership = new ReporterGroupMembership(group.Id, ownerId, createdAt);
        dbContext.ReporterGroupMemberships.Add(membership);
        var survey = new Survey(
            group.Id,
            ownerId,
            "Testumfrage",
            null,
            createdAt,
            [ownerId]);
        dbContext.Surveys.Add(survey);
        await dbContext.SaveChangesAsync();

        var report = new Report(survey.Id, ownerId, "Testmeldung", createdAt);
        report.MarkUploaded(createdAt);
        dbContext.Reports.Add(report);
        await dbContext.SaveChangesAsync();

        var nowBeforeExpiry = createdAt.AddMonths(1);
        var ownerVisible = await dbContext.Reports
            .Where(item =>
                item.OwnerUserId == ownerId
                && item.ExpiresAtUtc > nowBeforeExpiry)
            .CountAsync();
        var otherOwnerVisible = await dbContext.Reports
            .Where(item =>
                item.OwnerUserId == otherOwnerId
                && item.ExpiresAtUtc > nowBeforeExpiry)
            .CountAsync();
        var expiredCount = await dbContext.Reports
            .Where(item => item.ExpiresAtUtc <= report.ExpiresAtUtc)
            .CountAsync();

        Assert.Equal(1, ownerVisible);
        Assert.Equal(0, otherOwnerVisible);
        Assert.Equal(1, expiredCount);

        var secondReport = new Report(survey.Id, Guid.NewGuid(), "Second", createdAt);
        dbContext.Reports.Add(secondReport);
        await dbContext.SaveChangesAsync();

        var invitation = new Invitation(
            Guid.NewGuid(),
            Enumerable.Repeat((byte)0x5a, 32).ToArray(),
            Guid.NewGuid(),
            createdAt,
            createdAt.AddHours(1),
            [group.Id],
            [survey.Id]);
        dbContext.Invitations.Add(invitation);
        await dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            var duplicate = new Invitation(
                Guid.NewGuid(),
                Enumerable.Repeat((byte)0x5a, 32).ToArray(),
                Guid.NewGuid(),
                createdAt,
                createdAt.AddHours(1),
                [group.Id],
                [survey.Id]);
            dbContext.Invitations.Add(duplicate);
            await dbContext.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task SurveyParticipantSnapshot_RemainsStableAndControlsResultVisibility()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var memberId = Guid.NewGuid();
        var outsiderId = Guid.NewGuid();
        var group = new ReporterGroup("Snapshot Gruppe", null, now);
        dbContext.ReporterGroups.Add(group);
        var membership = new ReporterGroupMembership(group.Id, memberId, now);
        dbContext.ReporterGroupMemberships.Add(membership);

        var survey = new Survey(group.Id, Guid.NewGuid(), "Snapshot Umfrage", null, now, [memberId]);
        dbContext.Surveys.Add(survey);
        await dbContext.SaveChangesAsync();

        membership.Leave(now.AddDays(1));
        await dbContext.SaveChangesAsync();

        Assert.True(await dbContext.SurveyParticipants
            .AnyAsync(participant => participant.SurveyId == survey.Id && participant.UserId == memberId));
        Assert.False(await dbContext.SurveyParticipants
            .AnyAsync(participant => participant.SurveyId == survey.Id && participant.UserId == outsiderId));

        var result = new Result(survey.Id, Guid.NewGuid(), "Veroeffentlichtes Ergebnis", "Content", now);
        result.MarkReadyForPublication(now);
        result.Publish(now);
        dbContext.Results.Add(result);
        await dbContext.SaveChangesAsync();

        var repository = new Meldeplattform.Infrastructure.Persistence.Repositories.ResultRepository(dbContext);
        Assert.NotNull(await repository.FindPublishedForRecipientAsync(result.Id, memberId));
        Assert.Null(await repository.FindPublishedForRecipientAsync(result.Id, outsiderId));

        survey.Close(now.AddDays(2));
        await dbContext.SaveChangesAsync();
        Assert.Null(await repository.FindPublishedForRecipientAsync(result.Id, memberId));

        var publishedResult = await dbContext.Results
            .SingleAsync(item => item.Id == result.Id);
        publishedResult.Withdraw(now.AddDays(3), "Inhalt wurde durch aktualisierte Bewertung ersetzt.");
        await dbContext.SaveChangesAsync();
        Assert.Null(await repository.FindPublishedForRecipientAsync(publishedResult.Id, memberId));

        var invalidWithdrawnResult = new Result(
            survey.Id,
            Guid.NewGuid(),
            "Unzulässiger Direktzugriff",
            "Content",
            now);
        dbContext.Results.Add(invalidWithdrawnResult);
        await dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<PostgresException>(() =>
            dbContext.Database.ExecuteSqlRawAsync(
                """UPDATE "results" SET "status" = 3, "withdraw_reason" = NULL WHERE "id" = {0}""",
                invalidWithdrawnResult.Id));

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            dbContext.Reports.Add(new Report(survey.Id, memberId, "First", now));
            dbContext.Reports.Add(new Report(survey.Id, memberId, "Duplicate", now));
            await dbContext.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ResultService_MarkReady_RejectsClosedSurvey()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var migrationContext = _fixture.CreateContext();
        await migrationContext.Database.MigrateAsync();
        await migrationContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                "results",
                "survey_participants",
                "surveys",
                "reporter_group_memberships",
                "reporter_groups",
                "AspNetUserRoles",
                "AspNetUserLogins",
                "AspNetUserClaims",
                "AspNetRoleClaims",
                "AspNetRoles",
                "AspNetUsers"
            RESTART IDENTITY CASCADE
            """);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddInfrastructure(_fixture.ConnectionString!);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var resultService = scope.ServiceProvider.GetRequiredService<IResultService>();

        await roleManager.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AuthorizationRoles.Admin });
        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "admin-ready@example.invalid",
            Email = "admin-ready@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };
        Assert.True((await userManager.CreateAsync(admin, "Admin#Password123456")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(admin, AuthorizationRoles.Admin)).Succeeded);

        var now = DateTimeOffset.UtcNow;
        var group = new ReporterGroup("Ready Group", null, now);
        dbContext.ReporterGroups.Add(group);
        var survey = new Survey(group.Id, admin.Id, "Closed Survey", null, now, []);
        survey.Close(now.AddMinutes(1));
        dbContext.Surveys.Add(survey);
        var result = new Result(survey.Id, admin.Id, "Draft", "Content", now);
        dbContext.Results.Add(result);
        await dbContext.SaveChangesAsync();

        var operation = await resultService.MarkReadyAsync(admin.Id, result.Id);

        Assert.False(operation.Succeeded);
        Assert.Equal("survey_not_open", operation.Error);
        await dbContext.Entry(result).ReloadAsync();
        Assert.Equal(ResultStatus.Draft, result.Status);
    }

    [Fact]
    public async Task ResultService_FindPublishedForReporter_RequiresSnapshotParticipationAndOpenSurvey()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var migrationContext = _fixture.CreateContext();
        await migrationContext.Database.MigrateAsync();
        await migrationContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                "results",
                "survey_participants",
                "surveys",
                "reporter_group_memberships",
                "reporter_groups",
                "AspNetUserRoles",
                "AspNetUserLogins",
                "AspNetUserClaims",
                "AspNetRoleClaims",
                "AspNetRoles",
                "AspNetUsers"
            RESTART IDENTITY CASCADE
            """);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddInfrastructure(_fixture.ConnectionString!);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var resultService = scope.ServiceProvider.GetRequiredService<IResultService>();

        await roleManager.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AuthorizationRoles.Admin });
        await roleManager.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AuthorizationRoles.Reporter });

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "admin-results@example.invalid",
            Email = "admin-results@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };
        var participant = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "participant@example.invalid",
            Email = "participant@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };
        var outsider = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "outsider@example.invalid",
            Email = "outsider@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };

        Assert.True((await userManager.CreateAsync(admin, "Admin#Password123456")).Succeeded);
        Assert.True((await userManager.CreateAsync(participant, "Reporter#Password123456")).Succeeded);
        Assert.True((await userManager.CreateAsync(outsider, "Reporter#Password123457")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(admin, AuthorizationRoles.Admin)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(participant, AuthorizationRoles.Reporter)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(outsider, AuthorizationRoles.Reporter)).Succeeded);

        var now = DateTimeOffset.UtcNow;
        var group = new ReporterGroup("Result Group", null, now);
        dbContext.ReporterGroups.Add(group);
        dbContext.ReporterGroupMemberships.Add(new ReporterGroupMembership(group.Id, participant.Id, now));
        var survey = new Survey(group.Id, admin.Id, "Result Survey", null, now, [participant.Id]);
        dbContext.Surveys.Add(survey);

        var result = new Result(survey.Id, admin.Id, "Public Result", "Content", now);
        result.MarkReadyForPublication(now.AddMinutes(1));
        result.Publish(now.AddMinutes(2));
        dbContext.Results.Add(result);
        await dbContext.SaveChangesAsync();

        Assert.NotNull(await resultService.FindPublishedForReporterAsync(participant.Id, result.Id));
        Assert.Null(await resultService.FindPublishedForReporterAsync(outsider.Id, result.Id));

        survey.Close(now.AddMinutes(3));
        await dbContext.SaveChangesAsync();

        Assert.Null(await resultService.FindPublishedForReporterAsync(participant.Id, result.Id));
    }

    [Fact]
    public async Task ResultService_Update_ReturnsConcurrencyErrorOnParallelChange()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var migrationContext = _fixture.CreateContext();
        await migrationContext.Database.MigrateAsync();
        await migrationContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                "results",
                "survey_participants",
                "surveys",
                "reporter_group_memberships",
                "reporter_groups",
                "AspNetUserRoles",
                "AspNetUserLogins",
                "AspNetUserClaims",
                "AspNetRoleClaims",
                "AspNetRoles",
                "AspNetUsers"
            RESTART IDENTITY CASCADE
            """);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddInfrastructure(_fixture.ConnectionString!);

        await using var provider = services.BuildServiceProvider();

        Guid adminId;
        Guid resultId;
        var now = DateTimeOffset.UtcNow;

        await using (var seedScope = provider.CreateAsyncScope())
        {
            var dbContext = seedScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = seedScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = seedScope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

            await roleManager.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = AuthorizationRoles.Admin });
            adminId = Guid.NewGuid();
            var admin = new ApplicationUser
            {
                Id = adminId,
                UserName = "admin-concurrency@example.invalid",
                Email = "admin-concurrency@example.invalid",
                EmailConfirmed = true,
                IsActive = true
            };
            Assert.True((await userManager.CreateAsync(admin, "Admin#Password123456")).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(admin, AuthorizationRoles.Admin)).Succeeded);

            var group = new ReporterGroup("Concurrency Group", null, now);
            dbContext.ReporterGroups.Add(group);
            var survey = new Survey(group.Id, adminId, "Concurrency Survey", null, now, []);
            dbContext.Surveys.Add(survey);
            var result = new Result(survey.Id, adminId, "Concurrency", "Initial", now);
            dbContext.Results.Add(result);
            await dbContext.SaveChangesAsync();
            resultId = result.Id;
        }

        await using var scopeA = provider.CreateAsyncScope();
        await using var scopeB = provider.CreateAsyncScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var serviceA = scopeA.ServiceProvider.GetRequiredService<IResultService>();

        _ = await dbA.Results.SingleAsync(item => item.Id == resultId);

        var concurrentResult = await dbB.Results.SingleAsync(item => item.Id == resultId);
        concurrentResult.Update("Changed in other scope", "Second update", adminId, now.AddMinutes(1));
        await dbB.SaveChangesAsync();

        var operation = await serviceA.UpdateAsync(
            adminId,
            resultId,
            "Stale update",
            "Will conflict");

        Assert.False(operation.Succeeded);
        Assert.Equal("concurrency", operation.Error);
    }

    [Fact]
    public async Task UploadedFileAuthorization_AllowsOwnerAndAdmin_BlocksForeignAccess()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

        var now = DateTimeOffset.UtcNow;
        var ownerId = Guid.NewGuid();
        var foreignId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        var group = new ReporterGroup("Upload Group", null, now);
        dbContext.ReporterGroups.Add(group);
        dbContext.ReporterGroupMemberships.Add(new ReporterGroupMembership(group.Id, ownerId, now));
        var survey = new Survey(group.Id, ownerId, "Upload Survey", null, now, [ownerId]);
        dbContext.Surveys.Add(survey);

        var report = new Report(survey.Id, ownerId, "File report", now);
        report.MarkUploaded(now);
        dbContext.Reports.Add(report);

        var uploadedFile = new UploadedFile(
            report.Id,
            "evidence.pdf",
            Guid.NewGuid().ToString("N"),
            1024,
            "application/pdf",
            now);
        uploadedFile.MarkQuarantined();
        uploadedFile.MarkStored("application/pdf", new string('a', 64), now);
        dbContext.UploadedFiles.Add(uploadedFile);

        await dbContext.SaveChangesAsync();

        var handler = new UploadedFileOwnerAuthorizationHandler(
            new AuthorizationPrincipalVerifier(),
            dbContext);
        var requirement = new UploadedFileOwnerRequirement();

        var ownerContext = new AuthorizationHandlerContext(
            [requirement],
            CreateAuthorizedPrincipal(ownerId, AuthorizationRoles.Reporter),
            uploadedFile);
        await handler.HandleAsync(ownerContext);
        Assert.True(ownerContext.HasSucceeded);

        var foreignContext = new AuthorizationHandlerContext(
            [requirement],
            CreateAuthorizedPrincipal(foreignId, AuthorizationRoles.Reporter),
            uploadedFile);
        await handler.HandleAsync(foreignContext);
        Assert.False(foreignContext.HasSucceeded);

        var adminContext = new AuthorizationHandlerContext(
            [requirement],
            CreateAuthorizedPrincipal(adminId, AuthorizationRoles.Admin),
            uploadedFile);
        await handler.HandleAsync(adminContext);
        Assert.True(adminContext.HasSucceeded);
    }

    [Fact]
    public async Task QuarantineCleanup_DeletesOnlyEligibleArtifacts_AndKeepsStoredFiles()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using (var migrationContext = _fixture.CreateContext())
        {
            await migrationContext.Database.MigrateAsync();
        }

        var rootPath = Path.Combine(Path.GetTempPath(), $"meldeplattform-cleanup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(rootPath);
        Directory.CreateDirectory(Path.Combine(rootPath, "temp"));
        Directory.CreateDirectory(Path.Combine(rootPath, "quarantine"));
        Directory.CreateDirectory(Path.Combine(rootPath, "active"));

        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddInfrastructure(_fixture.ConnectionString!);
            services.AddSingleton<IOptions<LocalFileStorageOptions>>(
                Options.Create(new LocalFileStorageOptions
                {
                    RootPath = rootPath
                }));
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

            var now = DateTimeOffset.UtcNow;
            var old = now.AddHours(-25);
            var ownerId = Guid.NewGuid();
            var group = new ReporterGroup("Cleanup Group", null, now);
            dbContext.ReporterGroups.Add(group);
            dbContext.ReporterGroupMemberships.Add(new ReporterGroupMembership(group.Id, ownerId, now));
            var survey = new Survey(group.Id, ownerId, "Cleanup Survey", null, now, [ownerId]);
            dbContext.Surveys.Add(survey);
            var report = new Report(survey.Id, ownerId, "Cleanup report", now);
            report.MarkUploaded(now);
            dbContext.Reports.Add(report);

            var quarantinedKey = Guid.NewGuid().ToString("N");
            var pendingDeleteKey = Guid.NewGuid().ToString("N");
            var storedKey = Guid.NewGuid().ToString("N");
            var orphanKey = Guid.NewGuid().ToString("N");

            var quarantinedFile = new UploadedFile(report.Id, "stale.pdf", quarantinedKey, 100, "application/pdf", old);
            quarantinedFile.MarkQuarantined();
            dbContext.UploadedFiles.Add(quarantinedFile);

            var pendingDeleteFile = new UploadedFile(report.Id, "pending.pdf", pendingDeleteKey, 100, "application/pdf", old);
            pendingDeleteFile.MarkQuarantined();
            pendingDeleteFile.MarkPendingDelete(old);
            dbContext.UploadedFiles.Add(pendingDeleteFile);

            var storedFile = new UploadedFile(report.Id, "stored.pdf", storedKey, 100, "application/pdf", old);
            storedFile.MarkQuarantined();
            storedFile.MarkStored("application/pdf", new string('b', 64), old);
            dbContext.UploadedFiles.Add(storedFile);
            await dbContext.SaveChangesAsync();

            CreateBinaryFile(rootPath, "quarantine", quarantinedKey, old.UtcDateTime);
            CreateBinaryFile(rootPath, "active", pendingDeleteKey, old.UtcDateTime);
            CreateBinaryFile(rootPath, "active", storedKey);
            CreateBinaryFile(rootPath, "quarantine", orphanKey, old.UtcDateTime);

            var cleanup = scope.ServiceProvider.GetServices<IHostedService>()
                .OfType<QuarantineCleanupService>()
                .Single();
            await cleanup.RunCleanupOnceAsync();

            await dbContext.Entry(quarantinedFile).ReloadAsync();
            await dbContext.Entry(pendingDeleteFile).ReloadAsync();
            await dbContext.Entry(storedFile).ReloadAsync();

            Assert.Equal(FileStorageStatus.Deleted, quarantinedFile.StorageStatus);
            Assert.Equal(FileStorageStatus.Deleted, pendingDeleteFile.StorageStatus);
            Assert.Equal(FileStorageStatus.Stored, storedFile.StorageStatus);

            Assert.False(File.Exists(Path.Combine(rootPath, "quarantine", quarantinedKey + ".bin")));
            Assert.False(File.Exists(Path.Combine(rootPath, "active", pendingDeleteKey + ".bin")));
            Assert.True(File.Exists(Path.Combine(rootPath, "active", storedKey + ".bin")));
            Assert.False(File.Exists(Path.Combine(rootPath, "quarantine", orphanKey + ".bin")));
        }
        finally
        {
            if (Directory.Exists(rootPath))
            {
                Directory.Delete(rootPath, recursive: true);
            }

        }
    }

    [Fact]
    public async Task RetentionPurge_RemovesExpiredReportAndFilesIdempotently()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                uploaded_files,
                results,
                survey_participants,
                surveys,
                reporter_group_memberships,
                reporter_groups,
                reports
            RESTART IDENTITY CASCADE
            """);

        var uploadedAt = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var ownerId = Guid.NewGuid();
        var group = new ReporterGroup("Retention Gruppe", null, uploadedAt);
        dbContext.ReporterGroups.Add(group);
        var survey = new Survey(
            group.Id,
            ownerId,
            "Retention Umfrage",
            null,
            uploadedAt,
            [ownerId]);
        dbContext.Surveys.Add(survey);
        await dbContext.SaveChangesAsync();

        var report = new Report(survey.Id, ownerId, "Veraltete Meldung", uploadedAt);
        report.MarkUploaded(uploadedAt);
        dbContext.Reports.Add(report);

        var file = new UploadedFile(
            report.Id,
            "beleg.pdf",
            Guid.NewGuid().ToString("N"),
            100,
            "application/pdf",
            uploadedAt);
        file.MarkQuarantined();
        file.MarkStored("application/pdf", new string('d', 64), uploadedAt);
        dbContext.UploadedFiles.Add(file);
        await dbContext.SaveChangesAsync();

        var root = Path.Combine(Path.GetTempPath(), "meldeplattform-retention-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var storage = new LocalFileStorage(
                Options.Create(new LocalFileStorageOptions { RootPath = root }));
            await File.WriteAllBytesAsync(
                Path.Combine(root, "active", file.StorageKey + ".bin"),
                [1, 2, 3]);
            var purge = new RetentionPurgeService(
                dbContext,
                storage,
                NullLogger<RetentionPurgeService>.Instance,
                new NoOpAuditRecorder());

            var first = await purge.PurgeExpiredAsync(batchSize: 100, CancellationToken.None);
            var second = await purge.PurgeExpiredAsync(batchSize: 100, CancellationToken.None);

            Assert.True(first.ReportsClaimed >= 1);
            Assert.Equal(1, first.ReportsPurged);
            Assert.Equal(1, first.FilesDeleted);
            Assert.Equal(0, first.Failures);
            Assert.Equal(0, second.ReportsClaimed);
            Assert.False(await dbContext.Reports.AnyAsync(item => item.Id == report.Id));
            Assert.False(await dbContext.UploadedFiles.AnyAsync(item => item.Id == file.Id));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ExpiredReport_ConcurrentUploadWaitsForRowLockAndIsRejected()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, survey_participants, surveys, reporter_group_memberships, reporter_groups, reports RESTART IDENTITY CASCADE");

        var uploadedAt = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var ownerId = Guid.NewGuid();
        var group = new ReporterGroup("Race Gruppe", null, uploadedAt);
        dbContext.ReporterGroups.Add(group);
        var survey = new Survey(group.Id, ownerId, "Race Umfrage", null, uploadedAt, [ownerId]);
        dbContext.Surveys.Add(survey);
        await dbContext.SaveChangesAsync();

        var report = new Report(survey.Id, ownerId, "Abgelaufene Meldung", uploadedAt);
        report.MarkUploaded(uploadedAt);
        dbContext.Reports.Add(report);
        await dbContext.SaveChangesAsync();

        await using var uploadContext = _fixture.CreateContext();
        var root = Path.Combine(Path.GetTempPath(), "meldeplattform-race-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var storage = new LocalFileStorage(
                Options.Create(new LocalFileStorageOptions { RootPath = root }));
            var uploadService = new ReportUploadService(
                uploadContext,
                storage,
                new CleanMalwareScanner(),
                new NoOpAuditRecorder());

            await using var lockTransaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT "id" FROM "surveys" WHERE "id" = {survey.Id} FOR UPDATE""");
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""SELECT "id" FROM "reports" WHERE "id" = {report.Id} FOR UPDATE""");

            var uploadTask = uploadService.UploadAsync(
                ownerId,
                survey.Id,
                "Konkurrierender Upload",
                [new ReportUploadFile("race.pdf", "application/pdf", 3, new MemoryStream([1, 2, 3]))]);

            await Task.Delay(200);
            Assert.False(uploadTask.IsCompleted);

            await lockTransaction.CommitAsync();
            var result = await uploadTask;

            Assert.False(result.Succeeded);
            Assert.Contains("retention period", result.Error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await uploadContext.UploadedFiles.CountAsync());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RetentionPurge_FileIoFailureKeepsPendingDeleteAndRetries()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, survey_participants, surveys, reporter_group_memberships, reporter_groups, reports RESTART IDENTITY CASCADE");

        var uploadedAt = new DateTimeOffset(2026, 1, 31, 12, 0, 0, TimeSpan.Zero);
        var ownerId = Guid.NewGuid();
        var group = new ReporterGroup("Retry Gruppe", null, uploadedAt);
        dbContext.ReporterGroups.Add(group);
        var survey = new Survey(group.Id, ownerId, "Retry Umfrage", null, uploadedAt, [ownerId]);
        dbContext.Surveys.Add(survey);
        await dbContext.SaveChangesAsync();

        var report = new Report(survey.Id, ownerId, "Retry Meldung", uploadedAt);
        report.MarkUploaded(uploadedAt);
        dbContext.Reports.Add(report);
        var file = new UploadedFile(
            report.Id,
            "retry.pdf",
            Guid.NewGuid().ToString("N"),
            100,
            "application/pdf",
            uploadedAt);
        file.MarkQuarantined();
        file.MarkStored("application/pdf", new string('e', 64), uploadedAt);
        dbContext.UploadedFiles.Add(file);
        await dbContext.SaveChangesAsync();

        var purge = new RetentionPurgeService(
            dbContext,
            new FailingCleanupFileStorage(),
            NullLogger<RetentionPurgeService>.Instance,
            new NoOpAuditRecorder());

        var first = await purge.PurgeExpiredAsync(batchSize: 100, CancellationToken.None);
        var second = await purge.PurgeExpiredAsync(batchSize: 100, CancellationToken.None);
        await dbContext.Entry(file).ReloadAsync();
        await dbContext.Entry(report).ReloadAsync();

        Assert.Equal(0, first.ReportsPurged);
        Assert.Equal(1, first.Failures);
        Assert.Equal(1, second.Failures);
        Assert.True(first.RetryCount >= 1);
        Assert.Equal(FileStorageStatus.PendingDelete, file.StorageStatus);
        Assert.Equal(ReportStatus.Expired, report.Status);
    }

    [Fact]
    public async Task QuarantineCleanup_LeavesStatusUnchanged_WhenDeletionFails()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using (var migrationContext = _fixture.CreateContext())
        {
            await migrationContext.Database.MigrateAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddInfrastructure(_fixture.ConnectionString!);
        services.AddSingleton<IFileStorage>(new FailingCleanupFileStorage());

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

        var now = DateTimeOffset.UtcNow;
        var ownerId = Guid.NewGuid();
        var group = new ReporterGroup("Cleanup Group", null, now);
        dbContext.ReporterGroups.Add(group);
        dbContext.ReporterGroupMemberships.Add(new ReporterGroupMembership(group.Id, ownerId, now));
        var survey = new Survey(group.Id, ownerId, "Cleanup Survey", null, now, [ownerId]);
        dbContext.Surveys.Add(survey);
        var report = new Report(survey.Id, ownerId, "Cleanup report", now);
        report.MarkUploaded(now);
        dbContext.Reports.Add(report);

        var key = Guid.NewGuid().ToString("N");
        var staleFile = new UploadedFile(report.Id, "stale.pdf", key, 100, "application/pdf", now.AddHours(-25));
        staleFile.MarkQuarantined();
        dbContext.UploadedFiles.Add(staleFile);
        await dbContext.SaveChangesAsync();

        var cleanup = scope.ServiceProvider.GetServices<IHostedService>()
            .OfType<QuarantineCleanupService>()
            .Single();
        await cleanup.RunCleanupOnceAsync();
        await dbContext.Entry(staleFile).ReloadAsync();

        Assert.Equal(FileStorageStatus.Quarantined, staleFile.StorageStatus);
    }

    [Fact]
    public async Task QuarantineCleanup_PropagatesCancellation()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using (var migrationContext = _fixture.CreateContext())
        {
            await migrationContext.Database.MigrateAsync();
        }

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddInfrastructure(_fixture.ConnectionString!);
        services.AddSingleton<IFileStorage>(new CancelingCleanupFileStorage());

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE uploaded_files, results, invitation_survey_selections, invitation_group_selections, invitations, survey_participants, surveys, reporter_group_memberships, reporter_groups, audit_events, reports");

        var now = DateTimeOffset.UtcNow;
        var ownerId = Guid.NewGuid();
        var group = new ReporterGroup("Cleanup Group", null, now);
        dbContext.ReporterGroups.Add(group);
        dbContext.ReporterGroupMemberships.Add(new ReporterGroupMembership(group.Id, ownerId, now));
        var survey = new Survey(group.Id, ownerId, "Cleanup Survey", null, now, [ownerId]);
        dbContext.Surveys.Add(survey);
        var report = new Report(survey.Id, ownerId, "Cleanup report", now);
        report.MarkUploaded(now);
        dbContext.Reports.Add(report);

        var key = Guid.NewGuid().ToString("N");
        var staleFile = new UploadedFile(report.Id, "stale.pdf", key, 100, "application/pdf", now.AddHours(-25));
        staleFile.MarkQuarantined();
        dbContext.UploadedFiles.Add(staleFile);
        await dbContext.SaveChangesAsync();

        var cleanup = scope.ServiceProvider.GetServices<IHostedService>()
            .OfType<QuarantineCleanupService>()
            .Single();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cleanup.RunCleanupOnceAsync(new CancellationToken(canceled: true)));
        await dbContext.Entry(staleFile).ReloadAsync();
        Assert.Equal(FileStorageStatus.Quarantined, staleFile.StorageStatus);
    }

    [Fact]
    public async Task IdentitySchema_PersistsInactiveUsersAndPasskeyTable()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var dbContext = _fixture.CreateContext();
        await dbContext.Database.MigrateAsync();

        var user = new Meldeplattform.Infrastructure.Identity.ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = $"inactive-{Guid.NewGuid():N}",
            NormalizedUserName = $"INACTIVE-{Guid.NewGuid():N}",
            EmailConfirmed = false,
            IsActive = false,
            LockoutEnabled = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        var stored = await dbContext.Users
            .SingleAsync(item => item.Id == user.Id);

        Assert.False(stored.IsActive);
        Assert.True(await dbContext.Database
            .SqlQueryRaw<int>(
                "SELECT 1 FROM information_schema.tables WHERE table_name = 'AspNetUserPasskeys'")
            .AnyAsync());
    }

    [Fact]
    public async Task BootstrapAdminSeeder_CreatesConfirmedUser()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }
        var connectionString = _fixture.ConnectionString!;

        var userName = $"bootstrap-{Guid.NewGuid():N}@example.invalid";
        const string bootstrapPassword = "BootstrapAdmin#Password123";
        var previousPassword = Environment.GetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD");
        Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", bootstrapPassword);

        try
        {
            await using (var migrationContext = _fixture.CreateContext())
            {
                await migrationContext.Database.MigrateAsync();
            }

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Meldeplattform:Identity:EnableBootstrapAdmin"] = "true",
                    ["Meldeplattform:Identity:BootstrapAdminUserName"] = userName
                })
                .Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddLogging();
            services.AddInfrastructure(connectionString);
            services.AddScoped<BootstrapAdminSeeder>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                TRUNCATE TABLE
                    "AspNetUserPasskeys",
                    "AspNetUserTokens",
                    "AspNetUserRoles",
                    "AspNetUserLogins",
                    "AspNetUserClaims",
                    "AspNetRoleClaims",
                    "AspNetRoles",
                    "AspNetUsers"
                RESTART IDENTITY CASCADE
                """);

            var seeder = scope.ServiceProvider.GetRequiredService<BootstrapAdminSeeder>();
            await seeder.SeedAsync();

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByNameAsync(userName);

            Assert.NotNull(user);
            Assert.True(user!.EmailConfirmed);
            Assert.True(user.IsActive);
        }
        finally
        {
            Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", previousPassword);
        }
    }

    [Fact]
    public async Task BootstrapAdminSeeder_ResetsPasswordForExistingUser()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        var connectionString = _fixture.ConnectionString!;
        var userName = $"bootstrap-{Guid.NewGuid():N}@example.invalid";
        const string existingPassword = "ExistingAdmin#Password123";
        const string bootstrapPassword = "UpdatedAdmin#Password123";
        var previousPassword = Environment.GetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD");
        Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", bootstrapPassword);

        try
        {
            await using (var migrationContext = _fixture.CreateContext())
            {
                await migrationContext.Database.MigrateAsync();
            }

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Meldeplattform:Identity:EnableBootstrapAdmin"] = "true",
                    ["Meldeplattform:Identity:BootstrapAdminUserName"] = userName
                })
                .Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddLogging();
            services.AddInfrastructure(connectionString);
            services.AddScoped<BootstrapAdminSeeder>();

            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.ExecuteSqlRawAsync(
                """
                TRUNCATE TABLE
                    "AspNetUserPasskeys",
                    "AspNetUserTokens",
                    "AspNetUserRoles",
                    "AspNetUserLogins",
                    "AspNetUserClaims",
                    "AspNetRoleClaims",
                    "AspNetRoles",
                    "AspNetUsers"
                RESTART IDENTITY CASCADE
                """);

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var existingUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = userName,
                Email = userName,
                EmailConfirmed = true,
                IsActive = true
            };
            var createResult = await userManager.CreateAsync(existingUser, existingPassword);
            Assert.True(createResult.Succeeded);

            var seeder = scope.ServiceProvider.GetRequiredService<BootstrapAdminSeeder>();
            await seeder.SeedAsync();

            var updatedUser = await userManager.FindByNameAsync(userName);
            Assert.NotNull(updatedUser);
            Assert.True(await userManager.CheckPasswordAsync(updatedUser!, bootstrapPassword));
            Assert.False(await userManager.CheckPasswordAsync(updatedUser!, existingPassword));
            Assert.True(await userManager.IsInRoleAsync(
                updatedUser!,
                Meldeplattform.Application.Authorization.AuthorizationRoles.Admin));
        }
        finally
        {
            Environment.SetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD", previousPassword);
        }
    }

    [Fact]
    public async Task RegenerateInvitation_ReplacesActiveInvitation()
    {
        if (!_fixture.IsAvailable)
        {
            return;
        }

        await using var migrationContext = _fixture.CreateContext();
        await migrationContext.Database.MigrateAsync();
        await migrationContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                "invitation_survey_selections",
                "invitation_group_selections",
                "invitations",
                "reporter_group_memberships",
                "reporter_groups",
                "AspNetUserPasskeys",
                "AspNetUserTokens",
                "AspNetUserRoles",
                "AspNetUserLogins",
                "AspNetUserClaims",
                "AspNetRoleClaims",
                "AspNetRoles",
                "AspNetUsers"
            RESTART IDENTITY CASCADE
            """);

        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddInfrastructure(_fixture.ConnectionString!);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var administration = scope.ServiceProvider.GetRequiredService<IUserAdministrationService>();

        await roleManager.CreateAsync(new IdentityRole<Guid>
        {
            Id = Guid.NewGuid(),
            Name = Meldeplattform.Application.Authorization.AuthorizationRoles.Admin
        });
        await roleManager.CreateAsync(new IdentityRole<Guid>
        {
            Id = Guid.NewGuid(),
            Name = Meldeplattform.Application.Authorization.AuthorizationRoles.Reporter
        });

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "admin@example.invalid",
            Email = "admin@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };
        Assert.True((await userManager.CreateAsync(admin, "Admin#Password123456")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(admin, Meldeplattform.Application.Authorization.AuthorizationRoles.Admin)).Succeeded);

        var target = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "invited@example.invalid",
            Email = "invited@example.invalid",
            EmailConfirmed = false,
            IsActive = false
        };
        Assert.True((await userManager.CreateAsync(target, "Placeholder#Password123")).Succeeded);

        var group = new ReporterGroup("Testgruppe", null, DateTimeOffset.UtcNow);
        dbContext.ReporterGroups.Add(group);
        await dbContext.SaveChangesAsync();

        var oldToken = RandomNumberGenerator.GetBytes(32);
        var now = DateTimeOffset.UtcNow;
        dbContext.Invitations.Add(new Invitation(
            target.Id,
            SHA256.HashData(oldToken),
            admin.Id,
            now,
            now.AddHours(24),
            [group.Id]));
        await dbContext.SaveChangesAsync();
        var oldInvitation = await dbContext.Invitations
            .Where(invitation => invitation.UserId == target.Id)
            .SingleAsync();

        var replacement = await administration.RegenerateInvitationAsync(admin.Id, target.Id);

        Assert.NotNull(replacement);
        await dbContext.Entry(oldInvitation).ReloadAsync();
        Assert.True(oldInvitation.Revoked);
        Assert.True(await dbContext.Invitations
            .AnyAsync(invitation =>
                invitation.Id == replacement!.InvitationId &&
                !invitation.Revoked &&
                invitation.UsedAtUtc == null &&
                invitation.ExpiresAtUtc > now));

        var profiles = await administration.ListUsersAsync(admin.Id);
        var profile = profiles.Single(item => item.Id == target.Id);
        Assert.Equal("Ausstehend", profile.InvitationStatus);
        Assert.Equal(replacement.InvitationId, profile.InvitationId);
    }

    private static ClaimsPrincipal CreateAuthorizedPrincipal(Guid userId, string role)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, $"user-{userId:N}"),
            new Claim(ClaimTypes.Role, role),
            new Claim("active_account", "true"),
            new Claim("mfa_configured", "true")
        };
        var identity = new ClaimsIdentity(claims, "test-auth");
        return new ClaimsPrincipal(identity);
    }

    private static void CreateBinaryFile(
        string rootPath,
        string folder,
        string storageKey,
        DateTime? lastWriteTimeUtc = null)
    {
        var path = Path.Combine(rootPath, folder, storageKey + ".bin");
        File.WriteAllBytes(path, [1, 2, 3, 4]);
        if (lastWriteTimeUtc is not null)
        {
            File.SetLastWriteTimeUtc(path, DateTime.SpecifyKind(lastWriteTimeUtc.Value, DateTimeKind.Utc));
        }
    }

    private sealed class NoOpAuditRecorder : IAuditRecorder
    {
        public Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class CleanMalwareScanner : IMalwareScanner
    {
        public Task<MalwareScanResult> ScanAsync(
            string quarantineAbsolutePath,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new MalwareScanResult(
                MalwareScanStatus.Clean,
                null));
        }
    }

    private sealed class FailingCleanupFileStorage : IFileStorage
    {
        public Task<QuarantinedFile> WriteToQuarantineAsync(
            Stream content,
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task MoveToActiveAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new IOException("Simulated failure.");
        }

        public Task<FileDeletionOutcome> TryDeleteAsync(
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromException<FileDeletionOutcome>(
                new IOException("Simulated failure."));
        }

        public Task DeleteQuarantineArtifactsAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new IOException("Simulated failure.");
        }

        public Task<Stream?> OpenActiveAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<string>> ListExpiredQuarantineKeysAsync(
            DateTimeOffset olderThanUtc,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }

    private sealed class CancelingCleanupFileStorage : IFileStorage
    {
        public Task<QuarantinedFile> WriteToQuarantineAsync(
            Stream content,
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task MoveToActiveAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            return Task.FromCanceled(cancellationToken.IsCancellationRequested
                ? cancellationToken
                : new CancellationToken(canceled: true));
        }

        public Task<FileDeletionOutcome> TryDeleteAsync(
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromCanceled<FileDeletionOutcome>(cancellationToken.IsCancellationRequested
                ? cancellationToken
                : new CancellationToken(canceled: true));
        }

        public Task DeleteQuarantineArtifactsAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            return Task.FromCanceled(cancellationToken.IsCancellationRequested
                ? cancellationToken
                : new CancellationToken(canceled: true));
        }

        public Task<Stream?> OpenActiveAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<string>> ListExpiredQuarantineKeysAsync(
            DateTimeOffset olderThanUtc,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }
    }
}

public sealed class PostgresFixture : IDisposable
{
    public string? ConnectionString { get; } =
        Environment.GetEnvironmentVariable("MELDEPLATTFORM_TEST_CONNECTION");
    public bool IsAvailable { get; }

    public PostgresFixture()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            return;
        }

        try
        {
            using var connection = new NpgsqlConnection(ConnectionString);
            connection.Open();
            IsAvailable = true;
        }
        catch (NpgsqlException)
        {
            IsAvailable = false;
        }
    }

    public ApplicationDbContext CreateContext()
    {
        if (ConnectionString is null)
        {
            throw new InvalidOperationException("MELDEPLATTFORM_TEST_CONNECTION is not configured.");
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    public void Dispose()
    {
    }
}

[CollectionDefinition("PostgreSQL", DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
}
