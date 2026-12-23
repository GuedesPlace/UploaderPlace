using System.Security.Claims;
using Meldeplattform.Application.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class ActiveAccountAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<ActiveAccountRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ActiveAccountRequirement requirement)
    {
        if (await principalVerifier.GetActiveUserAsync(context.User) is not null)
        {
            context.Succeed(requirement);
        }
    }
}

public sealed class MfaAuthorizationHandler(
    AuthorizationPrincipalVerifier principalVerifier)
    : AuthorizationHandler<MfaConfiguredRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MfaConfiguredRequirement requirement)
    {
        if (await principalVerifier.GetAuthorizedUserAsync(context.User) is not null)
        {
            context.Succeed(requirement);
        }
    }
}
