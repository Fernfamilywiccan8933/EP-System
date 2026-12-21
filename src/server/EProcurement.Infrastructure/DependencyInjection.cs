using EProcurement.Application.Bids;
using EProcurement.Infrastructure.Bids;
using EProcurement.Application.Auditing;
using EProcurement.Application.Auth;
using EProcurement.Application.Entities;
using EProcurement.Application.Platform;
using EProcurement.Application.Suppliers;
using EProcurement.Application.Tenders;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Infrastructure.Auditing;
using EProcurement.Infrastructure.Auth;
using EProcurement.Infrastructure.Configuration;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Entities;
using EProcurement.Infrastructure.Identity;
using EProcurement.Infrastructure.Platform;
using EProcurement.Infrastructure.Suppliers;
using EProcurement.Infrastructure.Rbac;
using EProcurement.Infrastructure.Tenancy;
using EProcurement.Infrastructure.Tenders;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EProcurement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostgresConnectionSettings>(configuration.GetSection(PostgresConnectionSettings.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.AddHostedService<DevelopmentUserSeeder>();

        var connectionString = configuration.GetConnectionString("App");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return services;
        }

        services.AddScoped<ITenantContext, TenantContext>();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name)));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IPermissionAssignmentSource, EfPermissionAssignmentSource>();
        services.AddScoped<IEntityAccessGuard, EntityAccessGuard>();
        services.AddScoped<ISupplierAccessGuard, SupplierAccessGuard>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountEnrollment, AccountEnrollmentService>();
        services.AddScoped<IDiscoveryService, DiscoveryService>();
        services.AddScoped<IPlatformEntityService, PlatformEntityService>();
        services.AddScoped<ICrossEntityGrantService, CrossEntityGrantService>();
        services.AddScoped<IEntityMembershipService, EntityMembershipService>();
        services.AddScoped<ISupplierMembershipService, SupplierMembershipService>();
        services.AddScoped<IPlatformAuditService, PlatformAuditService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ITenderService, TenderService>();
        services.AddScoped<IPublishedTenderService, PublishedTenderService>();
        services.AddScoped<IBidService, BidService>();
        services.AddScoped<IOfficialScoringService, OfficialScoringService>();
        services.AddScoped<ITenderAwardService, TenderAwardService>();
        services.AddScoped<IBidOpeningService, BidOpeningService>();
        services.AddScoped<IBidEvaluationService, BidOpeningService>();
        services.AddSingleton<BidDocumentEncryption>();
        services.AddScoped<IBidDocumentService, BidDocumentService>();
        return services;
    }
}
