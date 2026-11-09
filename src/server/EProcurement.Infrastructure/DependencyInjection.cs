using EProcurement.Infrastructure.Configuration;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EProcurement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PostgresConnectionSettings>(configuration.GetSection(PostgresConnectionSettings.SectionName));

        var connectionString = configuration.GetConnectionString("App");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(connectionString, static npgsql =>
                    npgsql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name)));
        }

        return services;
    }
}
