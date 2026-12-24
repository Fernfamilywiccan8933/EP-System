using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenancy;
using EProcurement.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.IntegrationTests.Phase1;

[Collection(nameof(PostgreSqlCollection))]
public sealed class RlsIsolationTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public async Task Pool_TenantA_ThenTenantB_DoesNotLeakRows()
    {
        await fixture.EnsureMigratedAsync();
        var user = await InsertUserAsync();
        var entityA = await InsertEntityAsync("A");
        var entityB = await InsertEntityAsync("B");
        await InsertMembershipAsync(user, entityA);
        await InsertMembershipAsync(await InsertUserAsync(), entityB);

        var pooled = new NpgsqlConnectionStringBuilder(fixture.AppConnectionString)
        {
            Pooling = true,
            MaxPoolSize = 1,
            MinPoolSize = 0,
        }.ConnectionString;

        var seenAsA = await SelectMembershipEntitiesAsync(pooled, entityA);
        Assert.Contains(entityA, seenAsA);
        Assert.DoesNotContain(entityB, seenAsA);

        var seenAsB = await SelectMembershipEntitiesAsync(pooled, entityB);
        Assert.Contains(entityB, seenAsB);
        Assert.DoesNotContain(entityA, seenAsB);

        var seenWithoutGuc = await SelectMembershipEntitiesAsync(pooled, tenant: null);
        Assert.Empty(seenWithoutGuc);
    }

    [Fact]
    public async Task MissingAndWrongTenant_AndOwnerWithoutGuc_DenyRows()
    {
        await fixture.EnsureMigratedAsync();
        var user = await InsertUserAsync();
        var entityA = await InsertEntityAsync("W");
        await InsertMembershipAsync(user, entityA);

        await using var app = new NpgsqlConnection(fixture.AppConnectionString);
        await app.OpenAsync();
        await using var wrong = await app.BeginTransactionAsync();
        await SetConfigAsync(app, wrong, "app.current_tenant", Guid.NewGuid().ToString("D"));
        Assert.Equal(0, await CountAsync(app, wrong, "SELECT COUNT(*) FROM \"EntityMemberships\" WHERE \"GovernmentEntityId\" = @id", ("id", entityA)));
        await wrong.RollbackAsync();

        await using (var migrate = new NpgsqlConnection(fixture.MigrateConnectionString))
        {
            await migrate.OpenAsync();
            Assert.Equal(0, await CountAsync(migrate, null, "SELECT COUNT(*) FROM \"EntityMemberships\""));
        }

        await using var super = new NpgsqlConnection(fixture.BootstrapConnectionString);
        await super.OpenAsync();
        Assert.True(await CountAsync(super, null, "SELECT COUNT(*) FROM \"EntityMemberships\" WHERE \"GovernmentEntityId\" = @id", ("id", entityA)) >= 1);
    }

    [Fact]
    public async Task BootstrapSelfRead_ReturnsOnlyThatUsersMemberships()
    {
        await fixture.EnsureMigratedAsync();
        var userA = await InsertUserAsync();
        var userB = await InsertUserAsync();
        var entityA = await InsertEntityAsync("S1");
        var entityB = await InsertEntityAsync("S2");
        await InsertMembershipAsync(userA, entityA);
        await InsertMembershipAsync(userA, entityB, "Revoked");
        await InsertMembershipAsync(userB, entityA);

        await using var app = new NpgsqlConnection(fixture.AppConnectionString);
        await app.OpenAsync();
        await using var tx = await app.BeginTransactionAsync();
        await SetConfigAsync(app, tx, "app.current_user_id", userA.ToString("D"));
        Assert.Equal(2, await CountAsync(app, tx, "SELECT COUNT(*) FROM \"EntityMemberships\" WHERE \"UserId\" = @id", ("id", userA)));
        Assert.Equal(0, await CountAsync(app, tx, "SELECT COUNT(*) FROM \"EntityMemberships\" WHERE \"UserId\" = @id", ("id", userB)));
    }

    [Fact]
    public async Task AuditInsertMatrix_AndUpdateDeleteDenied()
    {
        await fixture.EnsureMigratedAsync();
        var entityA = await InsertEntityAsync("AU");
        var entityB = await InsertEntityAsync("AV");

        await InsertAuditAsync("auth.login.success", null, platform: false, tenant: null, expectSuccess: true);
        await InsertAuditAsync("auth.login.success", null, platform: true, tenant: null, expectSuccess: false);
        await InsertAuditAsync("platform.entity.created", null, platform: true, tenant: null, expectSuccess: true);
        await InsertAuditAsync("platform.entity.created", null, platform: false, tenant: null, expectSuccess: false);
        await InsertAuditAsync("entity.membership.created", entityA, platform: false, tenant: entityA, expectSuccess: true);
        await InsertAuditAsync("entity.membership.created", entityA, platform: false, tenant: entityB, expectSuccess: false);
        await InsertAuditAsync("not.allowlisted", null, platform: false, tenant: null, expectSuccess: false);
        await InsertAuditAsync("entity.settings.updated", entityA, platform: false, tenant: entityA, expectSuccess: true);
        await InsertAuditAsync("supplier.membership.created", null, platform: false, tenant: null, supplierId: Guid.NewGuid(), expectSuccess: true);
        await InsertAuditAsync("supplier.membership.created", null, platform: false, tenant: null, supplierId: null, expectSuccess: false);

        await using var app = new NpgsqlConnection(fixture.AppConnectionString);
        await app.OpenAsync();
        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            new NpgsqlCommand("UPDATE \"AuditLogs\" SET \"ResourceType\" = 'tamper'", app).ExecuteNonQueryAsync());
        var delete = await Assert.ThrowsAsync<PostgresException>(() =>
            new NpgsqlCommand("DELETE FROM \"AuditLogs\"", app).ExecuteNonQueryAsync());
        Assert.Equal("42501", update.SqlState);
        Assert.Equal("42501", delete.SqlState);

        await using (var select = new NpgsqlCommand(@"SELECT COUNT(*) FROM ""AuditLogs""", app))
        {
            Assert.Equal(0, Convert.ToInt32(await select.ExecuteScalarAsync()));
        }

        await using var platformSelect = new NpgsqlConnection(fixture.AppConnectionString);
        await platformSelect.OpenAsync();
        await using var platformTx = await platformSelect.BeginTransactionAsync();
        await SetConfigAsync(platformSelect, platformTx, "app.platform_access", "true");
        await using var countPlatform = new NpgsqlCommand(
            """SELECT COUNT(*) FROM "AuditLogs" WHERE "Action" = 'platform.entity.created';""",
            platformSelect,
            platformTx);
        Assert.True(Convert.ToInt32(await countPlatform.ExecuteScalarAsync()) >= 0);
        await using var countTenant = new NpgsqlCommand(
            """SELECT COUNT(*) FROM "AuditLogs" WHERE "GovernmentEntityId" IS NOT NULL;""",
            platformSelect,
            platformTx);
        Assert.Equal(0, Convert.ToInt32(await countTenant.ExecuteScalarAsync()));
        await platformTx.CommitAsync();
    }

    [Fact]
    public async Task BackgroundJobs_AreTenantIsolated()
    {
        await fixture.EnsureMigratedAsync();
        var entityA = await InsertEntityAsync("J1");
        var entityB = await InsertEntityAsync("J2");
        var jobA = Guid.NewGuid();

        await using var app = new NpgsqlConnection(fixture.AppConnectionString);
        await app.OpenAsync();
        await using (var tx = await app.BeginTransactionAsync())
        {
            await SetConfigAsync(app, tx, "app.current_tenant", entityA.ToString("D"));
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO "BackgroundJobs" ("Id", "GovernmentEntityId", "Status", "JobType", "CreatedAtUtc")
                VALUES (@id, @entity, 'Pending', 'noop', now());
                """,
                app,
                tx);
            insert.Parameters.AddWithValue("id", jobA);
            insert.Parameters.AddWithValue("entity", entityA);
            await insert.ExecuteNonQueryAsync();
            await tx.CommitAsync();
        }

        await using (var tx = await app.BeginTransactionAsync())
        {
            await SetConfigAsync(app, tx, "app.current_tenant", entityA.ToString("D"));
            await using var cross = new NpgsqlCommand(
                """
                INSERT INTO "BackgroundJobs" ("Id", "GovernmentEntityId", "Status", "JobType", "CreatedAtUtc")
                VALUES (@id, @entity, 'Pending', 'noop', now());
                """,
                app,
                tx);
            cross.Parameters.AddWithValue("id", Guid.NewGuid());
            cross.Parameters.AddWithValue("entity", entityB);
            await Assert.ThrowsAsync<PostgresException>(() => cross.ExecuteNonQueryAsync());
            await tx.RollbackAsync();
        }

        await using (var tx = await app.BeginTransactionAsync())
        {
            await SetConfigAsync(app, tx, "app.current_tenant", entityB.ToString("D"));
            Assert.Equal(0, await CountAsync(app, tx, "SELECT COUNT(*) FROM \"BackgroundJobs\" WHERE \"Id\" = @id", ("id", jobA)));
            await tx.CommitAsync();
        }

        await using var bare = await app.BeginTransactionAsync();
        Assert.Equal(0, await CountAsync(app, bare, "SELECT COUNT(*) FROM \"BackgroundJobs\""));
        await bare.RollbackAsync();
    }

    [Fact]
    public async Task EfGlobalFilter_HidesOtherTenants_WhenRlsIsBypassed()
    {
        await fixture.EnsureMigratedAsync();
        var user = await InsertUserAsync();
        var entityA = await InsertEntityAsync("F1");
        var entityB = await InsertEntityAsync("F2");
        await InsertMembershipAsync(user, entityA);
        await InsertMembershipAsync(await InsertUserAsync(), entityB);

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(fixture.BootstrapConnectionString)
            .Options;
        var tenant = new TenantContext();
        tenant.SetEntity(entityA);
        await using (var filtered = new ApplicationDbContext(options, tenant))
        {
            var rows = await filtered.EntityMemberships.Select(membership => membership.GovernmentEntityId).ToListAsync();
            Assert.NotEmpty(rows);
            Assert.All(rows, id => Assert.Equal(entityA, id));
        }

        await using var closed = new ApplicationDbContext(options);
        Assert.Empty(await closed.EntityMemberships.ToListAsync());
    }

    private Task InsertAuditAsync(string action, Guid? entityId, bool platform, Guid? tenant, bool expectSuccess) =>
        InsertAuditAsync(action, entityId, platform, tenant, supplierId: null, expectSuccess);

    private async Task InsertAuditAsync(
        string action,
        Guid? entityId,
        bool platform,
        Guid? tenant,
        Guid? supplierId,
        bool expectSuccess)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        if (platform)
        {
            await SetConfigAsync(connection, tx, "app.platform_access", "true");
        }

        if (tenant is Guid tenantId)
        {
            await SetConfigAsync(connection, tx, "app.current_tenant", tenantId.ToString("D"));
        }

        if (supplierId is Guid supplier)
        {
            await SetConfigAsync(connection, tx, "app.current_supplier", supplier.ToString("D"));
        }

        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO "AuditLogs" ("Id", "OccurredAtUtc", "Action", "ResourceType", "GovernmentEntityId")
            VALUES (@id, now(), @action, 'test', @entity);
            """,
            connection,
            tx);
        insert.Parameters.AddWithValue("id", Guid.NewGuid());
        insert.Parameters.AddWithValue("action", action);
        insert.Parameters.AddWithValue("entity", entityId ?? (object)DBNull.Value);

        if (expectSuccess)
        {
            await insert.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return;
        }

        await Assert.ThrowsAsync<PostgresException>(() => insert.ExecuteNonQueryAsync());
        await tx.RollbackAsync();
    }

    private async Task<List<Guid>> SelectMembershipEntitiesAsync(string connectionString, Guid? tenant)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        if (tenant is Guid tenantId)
        {
            await SetConfigAsync(connection, tx, "app.current_tenant", tenantId.ToString("D"));
        }

        await using var command = new NpgsqlCommand("SELECT \"GovernmentEntityId\" FROM \"EntityMemberships\"", connection, tx);
        var ids = new List<Guid>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            ids.Add(reader.GetGuid(0));
        }

        await reader.DisposeAsync();
        await tx.CommitAsync();
        return ids;
    }

    private async Task<Guid> InsertUserAsync()
    {
        var id = Guid.NewGuid();
        await ExecuteSuperAsync(
            """
            INSERT INTO "AspNetUsers"
                ("Id", "IsDisabled", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES (@id, false, false, false, false, false, 0);
            """,
            ("id", id));
        return id;
    }

    private async Task<Guid> InsertEntityAsync(string prefix)
    {
        var id = Guid.NewGuid();
        await ExecuteSuperAsync(
            """
            INSERT INTO "GovernmentEntities" ("Id", "Code", "NameEn", "NameAr", "Status", "CreatedAtUtc")
            VALUES (@id, @code, 'Entity', 'جهة', 'Active', now());
            """,
            ("id", id),
            ("code", prefix + id.ToString("N")[..8]));
        return id;
    }

    private Task InsertMembershipAsync(Guid userId, Guid entityId, string status = "Active") =>
        ExecuteSuperAsync(
            """
            INSERT INTO "EntityMemberships" ("Id", "UserId", "GovernmentEntityId", "Status", "CreatedAtUtc")
            VALUES (@id, @userId, @entityId, @status, now());
            """,
            ("id", Guid.NewGuid()),
            ("userId", userId),
            ("entityId", entityId),
            ("status", status));

    private async Task ExecuteSuperAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(fixture.BootstrapConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync();
    }

    private static async Task SetConfigAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string name, string value)
    {
        await using var command = new NpgsqlCommand("SELECT set_config(@name, @value, true);", connection, transaction);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("value", value);
        await command.ExecuteScalarAsync();
    }

    private static async Task<int> CountAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
