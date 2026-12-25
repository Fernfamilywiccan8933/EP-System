using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Rbac;
using EProcurement.IntegrationTests.Database;
using Npgsql;

namespace EProcurement.IntegrationTests.Phase1;

[Collection(nameof(PostgreSqlCollection))]
public sealed class Phase1ScopeClosureTests(PostgreSqlRoleTestsFixture fixture)
{
  [Fact]
  public async Task DelegatedSupplierRepresentative_ListsAndCreatesMembers_OnlyForActiveSupplierContext()
  {
    await fixture.EnsureMigratedAsync();
    var adminEmail = NewEmail();
    var memberEmail = NewEmail();
    var adminId = await Phase1IntegrationSupport.CreateUserAsync(fixture, adminEmail);
    await Phase1IntegrationSupport.CreateUserAsync(fixture, memberEmail);
    var supplierA = Guid.NewGuid();
    var supplierB = Guid.NewGuid();
    await SeedSupplierWithAdminAsync(supplierA, adminId);
    var otherAdminEmail = NewEmail();
    await SeedSupplierWithAdminAsync(supplierB, await Phase1IntegrationSupport.CreateUserAsync(fixture, otherAdminEmail));

    var client = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await client.LoginAsync(adminEmail);
    var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId = supplierA });
    Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
    await client.ReadTokenAsync(switched);

    var list = await client.SendAsync(HttpMethod.Get, $"/api/supplier/organizations/{supplierA}/memberships");
    Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    var members = await list.Content.ReadFromJsonAsync<List<SupplierMembershipBody>>(Phase1IntegrationSupport.JsonOptions);
    Assert.NotNull(members);
    Assert.NotEmpty(members);

    var created = await client.SendAsync(
      HttpMethod.Post,
      $"/api/supplier/organizations/{supplierA}/memberships",
      new { email = memberEmail, roles = new[] { RoleNames.SupplierRepresentative } });
    Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    Assert.True(await AuditExistsAsync(AuditActions.Supplier.MembershipCreated));

    var otherAdmin = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await otherAdmin.LoginAsync(otherAdminEmail);
    using var otherSupplier = await otherAdmin.SendAsync(
      HttpMethod.Post, $"/api/supplier/organizations/{supplierB}/memberships",
      new { email = memberEmail, roles = new[] { RoleNames.SupplierRepresentative } });
    Assert.Equal(HttpStatusCode.Conflict, otherSupplier.StatusCode);

    var entityAdminEmail = NewEmail();
    var entityAdminId = await Phase1IntegrationSupport.CreateUserAsync(fixture, entityAdminEmail);
    var entityId = await SeedEntityAsync();
    await SeedEntityMembershipAsync(entityAdminId, entityId, RoleNames.EntityAdministrator);
    var entityAdmin = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await entityAdmin.LoginAsync(entityAdminEmail);
    using var governmentMembership = await entityAdmin.SendAsync(
      HttpMethod.Post, $"/api/entities/{entityId}/memberships",
      new { email = memberEmail, roles = new[] { RoleNames.ProcurementOfficer } });
    Assert.Equal(HttpStatusCode.Conflict, governmentMembership.StatusCode);

    var cross = await client.SendAsync(HttpMethod.Get, $"/api/supplier/organizations/{supplierB}/memberships");
    Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);

    var escalatorEmail = NewEmail();
    await Phase1IntegrationSupport.CreateUserAsync(fixture, escalatorEmail);
    var platformRole = await client.SendAsync(
      HttpMethod.Post,
      $"/api/supplier/organizations/{supplierA}/memberships",
      new { email = escalatorEmail, roles = new[] { RoleNames.PlatformAdministrator } });
    Assert.Equal(HttpStatusCode.Forbidden, platformRole.StatusCode);
  }

  [Fact]
  public async Task PlatformAudit_ReadRequiresPermission_AndReturnsPlatformSliceOnly()
  {
    await fixture.EnsureMigratedAsync();
    var platformEmail = NewEmail();
    var entityEmail = NewEmail();
    var supplierEmail = NewEmail();
    var platformId = await Phase1IntegrationSupport.CreateUserAsync(fixture, platformEmail);
    var entityUserId = await Phase1IntegrationSupport.CreateUserAsync(fixture, entityEmail);
    var supplierAdminId = await Phase1IntegrationSupport.CreateUserAsync(fixture, supplierEmail);
    await Phase1IntegrationSupport.AssignPlatformAdminAsync(fixture, platformId);

    var entityId = await SeedEntityAsync();
    await SeedEntityMembershipAsync(entityUserId, entityId, RoleNames.EntityAdministrator);
    await InsertAuditViaSuperAsync(AuditActions.Entity.MembershipCreated, entityId);
    await InsertAuditViaSuperAsync(AuditActions.Platform.EntityCreated, null);

    var platform = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await platform.LoginAsync(platformEmail);
    var auditResponse = await platform.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?page=1&pageSize=50");
    Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
    var page = await auditResponse.Content.ReadFromJsonAsync<PlatformAuditPageBody>(Phase1IntegrationSupport.JsonOptions);
    Assert.NotNull(page);
    Assert.Contains(page.Items, item => item.Action == AuditActions.Platform.EntityCreated);
    Assert.DoesNotContain(page.Items, item => item.Action == AuditActions.Entity.MembershipCreated);

    var unprivilegedEmail = NewEmail();
    await Phase1IntegrationSupport.CreateUserAsync(fixture, unprivilegedEmail);
    var unprivileged = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await unprivileged.LoginAsync(unprivilegedEmail);
    Assert.Equal(HttpStatusCode.Forbidden, (await unprivileged.SendAsync(HttpMethod.Get, "/api/platform/audit-logs")).StatusCode);

    var entityClient = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await entityClient.LoginAsync(entityEmail);
    var entitySwitch = await entityClient.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entityId });
    await entityClient.ReadTokenAsync(entitySwitch);
  Assert.Equal(HttpStatusCode.Forbidden, (await entityClient.SendAsync(HttpMethod.Get, "/api/platform/audit-logs")).StatusCode);

    var supplierId = Guid.NewGuid();
    await SeedSupplierWithAdminAsync(supplierId, supplierAdminId);
    var supplierClient = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await supplierClient.LoginAsync(supplierEmail);
    var supplierSwitch = await supplierClient.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId });
    await supplierClient.ReadTokenAsync(supplierSwitch);
    Assert.Equal(HttpStatusCode.Forbidden, (await supplierClient.SendAsync(HttpMethod.Get, "/api/platform/audit-logs")).StatusCode);

    var anonymous = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(HttpMethod.Get, "/api/platform/audit-logs", bearer: false)).StatusCode);
  }

  [Fact]
  public async Task PlatformAudit_SecondPageContainsEntriesBeyondTheFirstFifty()
  {
    await fixture.EnsureMigratedAsync();
    var email = NewEmail();
    var platformId = await Phase1IntegrationSupport.CreateUserAsync(fixture, email);
    await Phase1IntegrationSupport.AssignPlatformAdminAsync(fixture, platformId);
    var prefix = $"audit-pagination-{Guid.NewGuid():N}-";
    await ExecuteSuperAsync(
      """
      INSERT INTO "AuditLogs" ("Id", "OccurredAtUtc", "Action", "ResourceType", "ResourceId")
      SELECT gen_random_uuid(), statement_timestamp() + ordinal * interval '1 second',
             @action, 'Test', @prefix || ordinal
      FROM generate_series(1, 51) AS ordinal;
      """,
      ("action", AuditActions.Platform.EntityCreated), ("prefix", prefix));

    var platform = await Phase1IntegrationSupport.CreateSessionAsync(fixture);
    await platform.LoginAsync(email);
    using var first = await platform.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?page=1&pageSize=50");
    Assert.Equal(HttpStatusCode.OK, first.StatusCode);
    var firstPage = await first.Content.ReadFromJsonAsync<PlatformAuditPageBody>(Phase1IntegrationSupport.JsonOptions);
    Assert.NotNull(firstPage);
    Assert.Equal(1, firstPage.Page);
    Assert.Equal(50, firstPage.PageSize);
    Assert.Equal(50, firstPage.Items.Count);
    Assert.True(firstPage.TotalCount >= 51);
    Assert.DoesNotContain(firstPage.Items, item => item.ResourceId == prefix + "1");

    using var second = await platform.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?page=2&pageSize=50");
    Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    var secondPage = await second.Content.ReadFromJsonAsync<PlatformAuditPageBody>(Phase1IntegrationSupport.JsonOptions);
    Assert.NotNull(secondPage);
    Assert.Equal(2, secondPage.Page);
    Assert.Equal(firstPage.TotalCount, secondPage.TotalCount);
    Assert.Contains(secondPage.Items, item => item.ResourceId == prefix + "1");
    Assert.Empty(firstPage.Items.Select(item => item.Id).Intersect(secondPage.Items.Select(item => item.Id)));
  }

  private async Task<bool> AuditExistsAsync(string action)
  {
    await using var connection = new NpgsqlConnection(fixture.BootstrapConnectionString);
    await connection.OpenAsync();
    await using var command = new NpgsqlCommand("""SELECT COUNT(*) FROM "AuditLogs" WHERE "Action" = @action;""", connection);
    command.Parameters.AddWithValue("action", action);
    return Convert.ToInt32(await command.ExecuteScalarAsync()) >= 1;
  }

  private async Task InsertAuditViaSuperAsync(string action, Guid? governmentEntityId)
  {
    await using var connection = new NpgsqlConnection(fixture.BootstrapConnectionString);
    await connection.OpenAsync();
    await using var command = new NpgsqlCommand(
      """
      INSERT INTO "AuditLogs" ("Id", "OccurredAtUtc", "Action", "ResourceType", "GovernmentEntityId")
      VALUES (@id, now(), @action, 'Test', @entity);
      """,
      connection);
    command.Parameters.AddWithValue("id", Guid.NewGuid());
    command.Parameters.AddWithValue("action", action);
    command.Parameters.AddWithValue("entity", (object?)governmentEntityId ?? DBNull.Value);
    await command.ExecuteNonQueryAsync();
  }

  private async Task<Guid> SeedEntityAsync()
  {
    var id = Guid.NewGuid();
    await ExecuteSuperAsync(
      """
      INSERT INTO "GovernmentEntities" ("Id", "Code", "NameEn", "NameAr", "Status", "CreatedAtUtc")
      VALUES (@id, @code, 'Entity', 'جهة', 'Active', now());
      """,
      ("id", id),
      ("code", "E" + id.ToString("N")[..10]));
    return id;
  }

  private Task SeedEntityMembershipAsync(Guid userId, Guid entityId, string roleName) =>
    ExecuteSuperAsync(
      """
      INSERT INTO "EntityMemberships" ("Id", "UserId", "GovernmentEntityId", "Status", "CreatedAtUtc")
      VALUES (@membershipId, @userId, @entityId, 'Active', now());
      INSERT INTO "EntityMembershipRoles" ("Id", "EntityMembershipId", "RoleDefinitionId", "GovernmentEntityId")
      SELECT @roleRow, @membershipId, "Id", @entityId FROM "RoleDefinitions" WHERE "Name" = @role;
      """,
      ("membershipId", Guid.NewGuid()),
      ("userId", userId),
      ("entityId", entityId),
      ("roleRow", Guid.NewGuid()),
      ("role", roleName));

  private async Task SeedSupplierWithAdminAsync(Guid supplierId, Guid adminUserId)
  {
    await ExecuteSuperAsync(
      """
      INSERT INTO "Suppliers" ("Id", "Code", "LegalName", "CreatedAtUtc")
      VALUES (@id, @code, 'Supplier', now());
      INSERT INTO "SupplierMemberships" ("Id", "UserId", "SupplierId", "Status", "CreatedAtUtc", "CanManageUsers")
      VALUES (@membershipId, @userId, @id, 'Active', now(), true);
      INSERT INTO "SupplierMembershipRoles" ("Id", "SupplierMembershipId", "RoleDefinitionId")
      SELECT @roleId, @membershipId, "Id" FROM "RoleDefinitions" WHERE "Name" = 'SupplierRepresentative';
      """,
      ("id", supplierId),
      ("code", "S" + supplierId.ToString("N")[..10]),
      ("membershipId", Guid.NewGuid()),
      ("userId", adminUserId),
      ("roleId", Guid.NewGuid()));
  }

  private async Task ExecuteSuperAsync(string sql, params (string Name, object Value)[] parameters)
  {
    await fixture.EnsureMigratedAsync();
    await using var connection = new NpgsqlConnection(fixture.BootstrapConnectionString);
    await connection.OpenAsync();
    await using var command = new NpgsqlCommand(sql, connection);
    foreach (var (name, value) in parameters)
    {
      command.Parameters.AddWithValue(name, value);
    }

    await command.ExecuteNonQueryAsync();
  }

  private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

  private sealed record SupplierMembershipBody(Guid Id, Guid UserId, string Email, string Status, string[] Roles);

  private sealed record PlatformAuditPageBody(IReadOnlyList<PlatformAuditItemBody> Items, int Page, int PageSize, int TotalCount);

  private sealed record PlatformAuditItemBody(Guid Id, string Action, string? ResourceId);
}
