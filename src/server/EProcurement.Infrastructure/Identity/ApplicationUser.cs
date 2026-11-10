using Microsoft.AspNetCore.Identity;

namespace EProcurement.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public bool IsDisabled { get; set; }
}
