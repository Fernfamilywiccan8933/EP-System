using System.Data;
using EProcurement.Infrastructure.Database;
using EProcurement.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EProcurement.IntegrationTests.Database;

/// <summary>
/// Verifies ASP.NET Core DI uses <c>ConnectionStrings:App</c> for <see cref="ApplicationDbContext"/>.
/// </summary>
[Collection(nameof(PostgreSqlCollection))]
public sealed class ApplicationDbContextAppConnectivityTests
{
    private readonly PostgreSqlRoleTestsFixture _postgres;
    private readonly WebApplicationFactory<Program> _factory;

    public ApplicationDbContextAppConnectivityTests(PostgreSqlRoleTestsFixture postgres)
    {
        _postgres = postgres;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:App", postgres.AppConnectionString);
            // Deliberately invalid: runtime must not use Migrate for the API DbContext.
            builder.UseSetting(
                "ConnectionStrings:Migrate",
                "Host=127.0.0.1;Port=1;Database=invalid;Username=invalid;Password=invalid;");
        });
    }

    [Fact]
    public async Task ResolvedApplicationDbContext_ConnectsAsEprocurementApp()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await using var connection = context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_user;";
        var currentUser = (string)(await command.ExecuteScalarAsync())!;

        Assert.Equal(DatabaseRoleNames.App, currentUser);
    }

    [Fact]
    public async Task ApplicationDbContext_UsesConnectionStringsApp_NotMigrate()
    {
        var appCs = _factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("App");
        Assert.Equal(_postgres.AppConnectionString, appCs);

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(appCs)
            .Options;

        await using var context = new ApplicationDbContext(options);
        await using var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_user;";
        var currentUser = (string)(await command.ExecuteScalarAsync())!;

        Assert.Equal(DatabaseRoleNames.App, currentUser);
    }
}
