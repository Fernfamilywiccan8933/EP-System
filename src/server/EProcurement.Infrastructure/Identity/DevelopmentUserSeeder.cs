using EProcurement.Application.Rbac;
using EProcurement.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EProcurement.Infrastructure.Identity;

/// <summary>
/// Optional local bootstrap. Runs only when <c>Seed:PlatformAdminEmail</c> and <c>Seed:PlatformAdminPassword</c> are set.
/// </summary>
public sealed class DevelopmentUserSeeder(
    IServiceProvider services,
    IConfiguration configuration,
    ILogger<DevelopmentUserSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("App")))
        {
            return;
        }

        var email = configuration["Seed:PlatformAdminEmail"];
        var password = configuration["Seed:PlatformAdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        try
        {
            using var scope = services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var existing = await users.FindByEmailAsync(email).ConfigureAwait(false);
            if (existing is null)
            {
                existing = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = email.Trim(),
                    Email = email.Trim(),
                    EmailConfirmed = true,
                };
                var created = await users.CreateAsync(existing, password).ConfigureAwait(false);
                if (!created.Succeeded)
                {
                    logger.LogWarning("Development platform admin was not created.");
                    return;
                }
            }

            var role = await db.RoleDefinitions
                .AsNoTracking()
                .SingleOrDefaultAsync(item => item.Name == RoleNames.PlatformAdministrator, cancellationToken)
                .ConfigureAwait(false);
            if (role is null)
            {
                logger.LogWarning("Platform administrator role is not seeded.");
                return;
            }

            var assigned = await db.PlatformUserRoles
                .AnyAsync(item => item.UserId == existing.Id && item.RoleDefinitionId == role.Id, cancellationToken)
                .ConfigureAwait(false);
            if (!assigned)
            {
                db.PlatformUserRoles.Add(new Domain.Membership.PlatformUserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = existing.Id,
                    RoleDefinitionId = role.Id,
                });
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Development platform admin seed failed.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
