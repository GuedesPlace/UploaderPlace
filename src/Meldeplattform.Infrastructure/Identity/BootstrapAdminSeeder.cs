using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class BootstrapAdminSeeder(
    IConfiguration configuration,
    UserManager<ApplicationUser> userManager)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var enabled = configuration.GetValue<bool>("Meldeplattform:Identity:EnableBootstrapAdmin");
        if (!enabled)
        {
            return;
        }

        var userName = configuration["Meldeplattform:Identity:BootstrapAdminUserName"];
        var password = Environment.GetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "The bootstrap admin requires an explicit user name and MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD.");
        }

        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = userName,
            EmailConfirmed = false,
            IsActive = false
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "The bootstrap admin could not be created: " +
                string.Join("; ", result.Errors.Select(error => error.Code)));
        }
    }
}
