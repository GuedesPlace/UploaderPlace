using System.Security.Claims;
using Meldeplattform.Application.Identity;
using Meldeplattform.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.UnitTests;

public sealed class AccountSignInServiceTests
{
    [Fact]
    public async Task PasswordSignInAsync_WithNonExistentUser_ReturnsInvalidCredentials()
    {
        var userManager = new StubUserManager
        {
            FoundUser = null
        };
        var signInManager = new StubSignInManager(userManager);
        var service = CreateService(signInManager, userManager);

        var result = await service.PasswordSignInAsync("unknown", "irrelevant");

        Assert.Equal(AccountSignInResult.InvalidCredentials, result);
        Assert.Equal(0, signInManager.PasswordSignInCallCount);
    }

    [Fact]
    public async Task PasswordSignInAsync_WithInactiveUser_ReturnsInvalidCredentials()
    {
        var userManager = new StubUserManager
        {
            FoundUser = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = "inactive",
                IsActive = false
            }
        };
        var signInManager = new StubSignInManager(userManager);
        var service = CreateService(signInManager, userManager);

        var result = await service.PasswordSignInAsync("inactive", "irrelevant");

        Assert.Equal(AccountSignInResult.InvalidCredentials, result);
        Assert.Equal(0, signInManager.PasswordSignInCallCount);
    }

    [Fact]
    public async Task PasswordSignInAsync_WithWrongPassword_ReturnsInvalidCredentials()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "active",
            IsActive = true
        };
        var userManager = new StubUserManager
        {
            FoundUser = user
        };
        var signInManager = new StubSignInManager(userManager)
        {
            PasswordSignInResult = SignInResult.Failed
        };
        var service = CreateService(signInManager, userManager);
        var result = await service.PasswordSignInAsync("active", "wrong-password");

        Assert.Equal(AccountSignInResult.InvalidCredentials, result);
        Assert.Equal(1, signInManager.PasswordSignInCallCount);
    }

    [Fact]
    public async Task PasswordSignInAsync_WithLockedOutUser_ReturnsLockedOut()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "active",
            IsActive = true
        };
        var userManager = new StubUserManager
        {
            FoundUser = user
        };
        var signInManager = new StubSignInManager(userManager)
        {
            PasswordSignInResult = SignInResult.LockedOut
        };
        var service = CreateService(signInManager, userManager);

        var result = await service.PasswordSignInAsync("active", "wrong-password");

        Assert.Equal(AccountSignInResult.LockedOut, result);
        Assert.Equal(1, signInManager.PasswordSignInCallCount);
    }

    [Fact]
    public async Task PasswordSignInAsync_WithTwoFactorRequired_ReturnsRequiresTwoFactor()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "active",
            IsActive = true
        };
        var userManager = new StubUserManager
        {
            FoundUser = user
        };
        var signInManager = new StubSignInManager(userManager)
        {
            PasswordSignInResult = SignInResult.TwoFactorRequired
        };
        var service = CreateService(signInManager, userManager);

        var result = await service.PasswordSignInAsync("active", "valid-password");

        Assert.Equal(AccountSignInResult.RequiresTwoFactor, result);
    }

    [Fact]
    public async Task PasskeySignInAsync_WithInactiveUserAfterAssertion_SignsOutAndReturnsInvalidCredentials()
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "passkey-user",
            EmailConfirmed = true,
            IsActive = false
        };
        var userManager = new StubUserManager
        {
            FoundUser = user
        };
        var signInManager = new StubSignInManager(userManager)
        {
            PasskeySignInResult = SignInResult.Success
        };
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "test"))
        };
        var service = CreateService(
            signInManager,
            userManager,
            new HttpContextAccessor { HttpContext = context });

        var result = await service.PasskeySignInAsync("{}");

        Assert.Equal(AccountSignInResult.InvalidCredentials, result);
        Assert.Equal(1, signInManager.SignOutCallCount);
    }

    private static AccountSignInService CreateService(
        StubSignInManager signInManager,
        StubUserManager userManager,
        IHttpContextAccessor? accessor = null)
    {
        return new AccountSignInService(
            signInManager,
            userManager,
            new ApplicationDbContext(
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseNpgsql("Host=localhost;Database=meldeplattform_unit")
                    .Options),
            accessor ?? new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            NullLogger<AccountSignInService>.Instance,
            new NoOpAuditRecorder());
    }

    private sealed class NoOpAuditRecorder : IAuditRecorder
    {
        public Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}

internal sealed class StubUserManager : UserManager<ApplicationUser>
{
    public ApplicationUser? FoundUser { get; set; }

    public StubUserManager()
        : base(
            new StubUserStore(),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<UserManager<ApplicationUser>>.Instance)
    {
    }

    public override Task<ApplicationUser?> FindByNameAsync(string userName)
    {
        return Task.FromResult(FoundUser);
    }

    public override Task<ApplicationUser?> FindByIdAsync(string userId)
    {
        return Task.FromResult(FoundUser?.Id.ToString() == userId ? FoundUser : null);
    }
}

internal sealed class StubSignInManager : SignInManager<ApplicationUser>
{
    public SignInResult PasswordSignInResult { get; set; } = SignInResult.Failed;
    public SignInResult PasskeySignInResult { get; set; } = SignInResult.Failed;
    public int PasswordSignInCallCount { get; private set; }
    public int SignOutCallCount { get; private set; }

    public StubSignInManager(UserManager<ApplicationUser> userManager)
        : base(
            userManager,
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            new StubUserClaimsPrincipalFactory(),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<ApplicationUser>>.Instance,
            new AuthenticationSchemeProvider(
                Microsoft.Extensions.Options.Options.Create(new AuthenticationOptions())),
            new StubUserConfirmation())
    {
    }

    public override Task<SignInResult> PasswordSignInAsync(
        ApplicationUser user,
        string password,
        bool isPersistent,
        bool lockoutOnFailure)
    {
        PasswordSignInCallCount++;
        return Task.FromResult(PasswordSignInResult);
    }

    public override Task<SignInResult> PasskeySignInAsync(string credentialJson)
    {
        return Task.FromResult(PasskeySignInResult);
    }

    public override Task SignOutAsync()
    {
        SignOutCallCount++;
        return Task.CompletedTask;
    }
}

internal sealed class StubUserStore : IUserStore<ApplicationUser>
{
    public void Dispose()
    {
    }

    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.Id.ToString());
    }

    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.UserName);
    }

    public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
    {
        user.UserName = userName;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.NormalizedUserName);
    }

    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.NormalizedUserName = normalizedName;
        return Task.CompletedTask;
    }

    public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        return Task.FromResult<ApplicationUser?>(null);
    }

    public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        return Task.FromResult<ApplicationUser?>(null);
    }
}

internal sealed class StubUserClaimsPrincipalFactory : IUserClaimsPrincipalFactory<ApplicationUser>
{
    public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)
    {
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()) }, "stub"));
        return Task.FromResult(principal);
    }
}

internal sealed class StubUserConfirmation : IUserConfirmation<ApplicationUser>
{
    public Task<bool> IsConfirmedAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        return Task.FromResult(true);
    }
}
