using Microsoft.AspNetCore.Identity;

namespace Meldeplattform.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; }
}
