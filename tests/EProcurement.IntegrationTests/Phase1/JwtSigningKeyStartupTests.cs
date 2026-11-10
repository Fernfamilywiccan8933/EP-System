using EProcurement.IntegrationTests.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EProcurement.IntegrationTests.Phase1;

[Collection(nameof(PostgreSqlCollection))]
public sealed class JwtSigningKeyStartupTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public void Production_WithoutSigningKey_FailsDuringServiceRegistration()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
        {
            using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(Environments.Production);
                builder.UseSetting("ConnectionStrings:App", fixture.AppConnectionString);
                builder.UseSetting("ConnectionStrings:Migrate", fixture.MigrateConnectionString);
                builder.UseSetting("Auth:SigningKey", string.Empty);
            });
            _ = factory.Services.CreateScope().ServiceProvider.GetRequiredService<IHostEnvironment>();
        });

        Assert.Contains("Auth:SigningKey is required", exception.Message, StringComparison.Ordinal);
    }
}
