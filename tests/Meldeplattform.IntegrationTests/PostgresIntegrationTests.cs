using Meldeplattform.Domain;
using Meldeplattform.Infrastructure;
using Meldeplattform.Infrastructure.Identity;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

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
        Assert.True(await dbContext.Database.GetAppliedMigrationsAsync() is { } migrations && migrations.Contains("20261221213537_InitialDatabase"));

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
        await dbContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE uploaded_files, result_recipients, results, invitations, audit_events, reports");

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var report = new Report(ownerId, "Testmeldung", createdAt);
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

        var secondReport = new Report(ownerId, "Second", createdAt);
        dbContext.Reports.Add(secondReport);
        await dbContext.SaveChangesAsync();

        var invitation = new Invitation(
            Guid.NewGuid(),
            Enumerable.Repeat((byte)0x5a, 32).ToArray(),
            Guid.NewGuid(),
            createdAt,
            createdAt.AddHours(1));
        dbContext.Invitations.Add(invitation);
        await dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            var duplicate = new Invitation(
                Guid.NewGuid(),
                Enumerable.Repeat((byte)0x5a, 32).ToArray(),
                Guid.NewGuid(),
                createdAt,
                createdAt.AddHours(1));
            dbContext.Invitations.Add(duplicate);
            await dbContext.SaveChangesAsync();
        });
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
