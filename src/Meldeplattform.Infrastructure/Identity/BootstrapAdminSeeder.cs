using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class BootstrapAdminSeeder(
    IConfiguration configuration,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var enabled = configuration.GetValue<bool>("Meldeplattform:Identity:EnableBootstrapAdmin");
        if (!enabled)
        {
            return;
        }

        foreach (var roleName in new[]
                 {
                     Meldeplattform.Application.Authorization.AuthorizationRoles.Admin,
                     Meldeplattform.Application.Authorization.AuthorizationRoles.Reporter
                 })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>
                {
                    Id = Guid.NewGuid(),
                    Name = roleName
                });
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "A required Identity role could not be created: " +
                        string.Join("; ", roleResult.Errors.Select(error => error.Code)));
                }
            }
        }

        var userName = configuration["Meldeplattform:Identity:BootstrapAdminUserName"];
        var password = Environment.GetEnvironmentVariable("MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "The bootstrap admin requires an explicit user name and MELDEPLATTFORM_BOOTSTRAP_ADMIN_PASSWORD.");
        }

        var existingUser = await userManager.FindByNameAsync(userName);
        if (existingUser is not null)
        {
            if (!existingUser.EmailConfirmed || !existingUser.IsActive)
            {
                existingUser.EmailConfirmed = true;
                existingUser.IsActive = true;
                var updateResult = await userManager.UpdateAsync(existingUser);
                if (!updateResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "The bootstrap admin could not be updated: " +
                        string.Join("; ", updateResult.Errors.Select(error => error.Code)));
                }
            }

            var resetToken = await userManager.GeneratePasswordResetTokenAsync(existingUser);
            var passwordResult = await userManager.ResetPasswordAsync(existingUser, resetToken, password);
            if (!passwordResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "The bootstrap admin password could not be reset: " +
                    string.Join("; ", passwordResult.Errors.Select(error => error.Code)));
            }

            if (!await userManager.IsInRoleAsync(
                    existingUser,
                    Meldeplattform.Application.Authorization.AuthorizationRoles.Admin))
            {
                var roleResult = await userManager.AddToRoleAsync(
                    existingUser,
                    Meldeplattform.Application.Authorization.AuthorizationRoles.Admin);
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "The bootstrap admin could not be assigned the ADMIN role.");
                }
            }
            return;
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = userName,
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "The bootstrap admin could not be created: " +
                string.Join("; ", result.Errors.Select(error => error.Code)));
        }

        var addRoleResult = await userManager.AddToRoleAsync(
            user,
            Meldeplattform.Application.Authorization.AuthorizationRoles.Admin);
        if (!addRoleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "The bootstrap admin could not be assigned the ADMIN role.");
        }
    }
}
