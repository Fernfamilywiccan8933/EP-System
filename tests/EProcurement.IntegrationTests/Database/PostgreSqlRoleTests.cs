using EProcurement.Infrastructure.Database;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace EProcurement.IntegrationTests.Database;

[CollectionDefinition(nameof(PostgreSqlCollection), DisableParallelization = true)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlRoleTestsFixture>;

public sealed class PostgreSqlRoleTestsFixture : IAsyncLifetime
{
    private const string BootstrapUser = "eprocurement";
    private const string BootstrapPassword = "test_bootstrap_pwd";
    private const string MigratePassword = "test_migrate_pwd";
    private const string AppPassword = "test_app_pwd";

    public PostgreSqlContainer Container { get; private set; } = null!;

    public string DatabaseName => "eprocurement";

    public async Task InitializeAsync()
    {
        Container = new PostgreSqlBuilder("postgres:17")
            .WithDatabase(DatabaseName)
            .WithUsername(BootstrapUser)
            .WithPassword(BootstrapPassword)
            .Build();

        await Container.StartAsync().ConfigureAwait(false);

        var bootstrapCs = Container.GetConnectionString();
        await using var connection = new NpgsqlConnection(bootstrapCs);
        await connection.OpenAsync().ConfigureAwait(false);
        await DatabaseRoleProvisioner.ProvisionAsync(
            connection,
            DatabaseName,
            MigratePassword,
            AppPassword).ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        await Container.DisposeAsync().ConfigureAwait(false);
    }

    public string BuildConnectionString(string username, string password) =>
        new NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        {
            Username = username,
            Password = password,
        }.ConnectionString;

    public string MigrateConnectionString => BuildConnectionString(DatabaseRoleNames.Migrate, MigratePassword);

    public string AppConnectionString => BuildConnectionString(DatabaseRoleNames.App, AppPassword);

    public string BootstrapConnectionString => Container.GetConnectionString();

    private readonly SemaphoreSlim _migrateGate = new(1, 1);
    private bool _migrated;

    public async Task EnsureMigratedAsync()
    {
        await _migrateGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_migrated)
            {
                return;
            }

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql(MigrateConnectionString)
                .Options;
            await using var context = new ApplicationDbContext(options);
            await context.Database.MigrateAsync().ConfigureAwait(false);
            _migrated = true;
        }
        finally
        {
            _migrateGate.Release();
        }
    }
}

[Collection(nameof(PostgreSqlCollection))]
public sealed class PostgreSqlRoleTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public async Task MigrateRole_CanConnectAndCreateTable()
    {
        await using var connection = new NpgsqlConnection(fixture.MigrateConnectionString);
        await connection.OpenAsync();
        await using var create = new NpgsqlCommand(
            """
            CREATE TABLE IF NOT EXISTS phase11_migrate_probe (
                id integer PRIMARY KEY
            );
            DROP TABLE IF EXISTS phase11_migrate_probe;
            """,
            connection);
        await create.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task AppRole_CanAuthenticate()
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT 1;", connection);
        Assert.Equal(1, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task AppRole_CanConnect_CannotCreateTable()
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync();

        await using var create = new NpgsqlCommand(
            "CREATE TABLE phase11_app_probe (id integer PRIMARY KEY);",
            connection);

        await Assert.ThrowsAsync<PostgresException>(() => create.ExecuteNonQueryAsync());
    }

    [Fact]
    public async Task AppRole_TablePrivileges_AreAbsentUntilRuntimeGrantsThenRestricted()
    {
        await using var connection = new NpgsqlConnection(fixture.MigrateConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            SELECT table_name, privilege_type
            FROM information_schema.table_privileges
            WHERE grantee = @grantee AND table_schema = 'public';
            """,
            connection);
        command.Parameters.AddWithValue("grantee", DatabaseRoleNames.App);

        var grants = new List<(string Table, string Privilege)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            grants.Add((reader.GetString(0), reader.GetString(1)));
        }

        if (grants.Count == 0)
        {
            return;
        }

        var auditPrivileges = grants
            .Where(grant => grant.Table == "AuditLogs")
            .Select(grant => grant.Privilege)
            .OrderBy(privilege => privilege, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["INSERT", "SELECT"], auditPrivileges);
        Assert.DoesNotContain(grants, grant => grant.Table == "__EFMigrationsHistory");
        Assert.Contains(grants, grant => grant.Table == "EntityMemberships" && grant.Privilege == "SELECT");
    }

    [Fact]
    public async Task AppRole_IsNotSuperuser_AndNoBypassRls()
    {
        await using var connection = new NpgsqlConnection(fixture.MigrateConnectionString);
        await connection.OpenAsync();

        await using var command = new NpgsqlCommand(
            """
            SELECT rolsuper, rolbypassrls, rolcreatedb, rolcreaterole, rolcanlogin, rolinherit
            FROM pg_catalog.pg_roles
            WHERE rolname = @role;
            """,
            connection);
        command.Parameters.AddWithValue("role", DatabaseRoleNames.App);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.False(reader.GetBoolean(0));
        Assert.False(reader.GetBoolean(1));
        Assert.False(reader.GetBoolean(2));
        Assert.False(reader.GetBoolean(3));
        Assert.True(reader.GetBoolean(4));
        Assert.False(reader.GetBoolean(5));
    }

    [Fact]
    public async Task DatabaseRoles_AreNotMembers_AndAppDoesNotOwnTables()
    {
        await using var connection = new NpgsqlConnection(fixture.MigrateConnectionString);
        await connection.OpenAsync();

        await using (var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM pg_auth_members member_of
            JOIN pg_roles role ON role.oid = member_of.roleid
            JOIN pg_roles member ON member.oid = member_of.member
            WHERE member.rolname = @app AND role.rolname = @migrate;
            """,
            connection))
        {
            command.Parameters.AddWithValue("app", DatabaseRoleNames.App);
            command.Parameters.AddWithValue("migrate", DatabaseRoleNames.Migrate);
            Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
        }

        await using (var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM pg_auth_members member_of
            JOIN pg_roles role ON role.oid = member_of.roleid
            JOIN pg_roles member ON member.oid = member_of.member
            WHERE member.rolname = @migrate AND role.rolname = @app;
            """,
            connection))
        {
            command.Parameters.AddWithValue("app", DatabaseRoleNames.App);
            command.Parameters.AddWithValue("migrate", DatabaseRoleNames.Migrate);
            Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
        }

        await using (var command = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM pg_tables
            WHERE schemaname = 'public' AND tableowner = @app;
            """,
            connection))
        {
            command.Parameters.AddWithValue("app", DatabaseRoleNames.App);
            Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
        }
    }

    [Fact]
    public async Task MigrateRole_AppliesEfMigrationsShell()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(fixture.MigrateConnectionString)
            .Options;

        await using var context = new ApplicationDbContext(options);
        await context.Database.MigrateAsync();

        await using var connection = new NpgsqlConnection(fixture.MigrateConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT 1 FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = '__EFMigrationsHistory';
            """,
            connection);
        Assert.NotNull(await command.ExecuteScalarAsync());
    }
}
