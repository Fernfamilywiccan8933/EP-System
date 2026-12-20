using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EProcurement.Api.Auth;
using EProcurement.Application.Auditing;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using EProcurement.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EProcurement.IntegrationTests.Phase1;

[Collection(nameof(PostgreSqlCollection))]
public sealed class Phase1ApiTests(PostgreSqlRoleTestsFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Login_RejectsInvalidCredentials_WithoutEchoingThePassword()
    {
        var client = await CreateSessionAsync();
        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/login", new { email = $"missing-{Guid.NewGuid():N}@example.com", password = "Password1" });
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("Password1", body, StringComparison.Ordinal);
        Assert.Contains("Invalid email or password", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_IsUnauthorized()
    {
        var client = await CreateSessionAsync();
        var response = await client.SendAsync(HttpMethod.Get, "/api/auth/me", bearer: false);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginRefreshLogout_RotatesTokens_AndReuseRevokesTheFamily()
    {
        var email = NewEmail();
        await CreateUserAsync(email);
        var client = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);

        var me = await client.SendAsync(HttpMethod.Get, "/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        var firstRefresh = client.SnapshotCookies();
        var refreshed = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        await client.ReadTokenAsync(refreshed);

        client.RestoreCookies(firstRefresh);
        var reused = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        var logout = await client.SendAsync(HttpMethod.Post, "/api/auth/logout", bearer: false, csrf: true);
        Assert.True(logout.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_WithValidEntityContext_RetainsCapabilities()
    {
        var email = NewEmail();
        var userId = await CreateUserAsync(email);
        var entity = await CreateEntityAsync(GovernmentEntityStatus.Active);
        await CreateMembershipAsync(userId, entity, RoleNames.TenderCreator);

        var client = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);
        var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entity });
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        await client.ReadTokenAsync(switched);

        var before = await client.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var beforeCaps = await before.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(beforeCaps);
        Assert.Equal(entity, beforeCaps.ActiveGovernmentEntityId);
        Assert.Contains(PermissionNames.EntityTendersCreate, beforeCaps.Permissions);

        var refreshed = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        await client.ReadTokenAsync(refreshed);

        var after = await client.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var afterCaps = await after.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(afterCaps);
        Assert.Equal(entity, afterCaps.ActiveGovernmentEntityId);
        Assert.Contains(PermissionNames.EntityTendersCreate, afterCaps.Permissions);
    }

    [Fact]
    public async Task Refresh_AfterMembershipRevoked_FailsAndRevokesFamily()
    {
        var email = NewEmail();
        var userId = await CreateUserAsync(email);
        var entity = await CreateEntityAsync(GovernmentEntityStatus.Active);
        var membershipId = await CreateMembershipReturningIdAsync(userId, entity, RoleNames.TenderCreator);

        var client = await CreateSessionAsync();
        await client.LoginAsync(email);
        var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entity });
        await client.ReadTokenAsync(switched);
        var cookies = client.SnapshotCookies();

        await ExecuteSuperAsync(
            """UPDATE "EntityMemberships" SET "Status" = 'Revoked' WHERE "Id" = @id;""",
            ("id", membershipId));

        var refresh = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        client.RestoreCookies(cookies);
        var reuse = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    [Fact]
    public async Task EntityReactivation_RestoresAccessForActiveMembersAndAuditsOnce()
    {
        var email = NewEmail();
        var userId = await CreateUserAsync(email);
        var entity = await CreateEntityAsync(GovernmentEntityStatus.Active);
        await CreateMembershipAsync(userId, entity, RoleNames.TenderCreator);

        var client = await CreateSessionAsync();
        await client.LoginAsync(email);
        var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entity });
        await client.ReadTokenAsync(switched);

        var adminEmail = NewEmail();
        var adminId = await CreateUserAsync(adminEmail);
        await AssignPlatformAdminAsync(adminId);
        var admin = await CreateSessionAsync();
        await admin.LoginAsync(adminEmail);
        var entityUrl = $"/api/platform/entities/{entity}";
        using var suspended = await admin.SendAsync(HttpMethod.Patch, entityUrl, new { status = "Suspended" });
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);

        using var refresh = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        await client.LoginAsync(email);
        using var denied = await client.SendAsync(HttpMethod.Patch, entityUrl, new { status = "Active" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var updates = await Task.WhenAll(admin.SendAsync(HttpMethod.Patch, entityUrl, new { status = "Active" }),
            admin.SendAsync(HttpMethod.Patch, entityUrl, new { status = "Active" }));
        foreach (var update in updates)
        {
            using (update)
            {
                Assert.Equal(HttpStatusCode.OK, update.StatusCode);
                Assert.Equal("Active", (await update.Content.ReadFromJsonAsync<GovernmentEntityResponse>(JsonOptions))!.Status);
            }
        }

        using var reselected = await client.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entity });
        Assert.Equal(HttpStatusCode.OK, reselected.StatusCode);

        using var audit = await admin.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?pageSize=100");
        var page = await audit.Content.ReadFromJsonAsync<PlatformAuditLogPageResponse>(JsonOptions);
        var entry = Assert.Single(page!.Items, row => row.ResourceId == entity.ToString("D")
            && row.Action == AuditActions.Platform.EntityReactivated);
        Assert.Equal(adminId, entry.ActorUserId);
        Assert.NotNull(entry.Resource);
    }

    [Fact]
    public async Task Refresh_AfterSupplierMembershipRevoked_Fails()
    {
        var email = NewEmail();
        var userId = await CreateUserAsync(email);
        var supplierId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        await ExecuteSuperAsync(
            """
            INSERT INTO "Suppliers" ("Id", "Code", "LegalName", "CreatedAtUtc")
            VALUES (@id, @code, 'Supplier', now());
            INSERT INTO "SupplierMemberships" ("Id", "UserId", "SupplierId", "Status", "CreatedAtUtc")
            VALUES (@membershipId, @userId, @id, 'Active', now());
            INSERT INTO "SupplierMembershipRoles" ("Id", "SupplierMembershipId", "RoleDefinitionId")
            SELECT @roleId, @membershipId, "Id" FROM "RoleDefinitions" WHERE "Name" = 'SupplierUser';
            """,
            ("id", supplierId),
            ("code", "S" + supplierId.ToString("N")[..10]),
            ("membershipId", membershipId),
            ("userId", userId),
            ("roleId", Guid.NewGuid()));

        var client = await CreateSessionAsync();
        await client.LoginAsync(email);
        var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId });
        await client.ReadTokenAsync(switched);

        await ExecuteSuperAsync(
            """UPDATE "SupplierMemberships" SET "Status" = 'Revoked' WHERE "Id" = @id;""",
            ("id", membershipId));

        var refresh = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: true);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithoutCsrf_IsForbidden()
    {
        var email = NewEmail();
        await CreateUserAsync(email);
        var client = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);
        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/refresh", bearer: false, csrf: false);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task DiscoveryAndContext_AreSelfScoped_AndBlockSuspendedEntities()
    {
        var emailA = NewEmail();
        var emailB = NewEmail();
        var userA = await CreateUserAsync(emailA);
        var userB = await CreateUserAsync(emailB);
        var active = await CreateEntityAsync(GovernmentEntityStatus.Active);
        var suspended = await CreateEntityAsync(GovernmentEntityStatus.Suspended);
        await CreateMembershipAsync(userA, active, RoleNames.EntityAdministrator);
        await CreateMembershipAsync(userB, active, RoleNames.TenderCreator);

        var clientA = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await clientA.LoginAsync(emailA)).StatusCode);
        var mine = await clientA.SendAsync(HttpMethod.Get, "/api/auth/me/entity-memberships");
        var memberships = await mine.Content.ReadFromJsonAsync<List<EntityMembershipBody>>(JsonOptions);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.NotNull(memberships);
        Assert.All(memberships, membership => Assert.NotEqual(userB, membership.MembershipId));
        Assert.Contains(memberships, membership => membership.GovernmentEntityId == active);
        Assert.DoesNotContain(memberships, membership => membership.GovernmentEntityId == suspended);

        var clientB = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await clientB.LoginAsync(emailB)).StatusCode);
        var other = await clientB.SendAsync(HttpMethod.Get, "/api/auth/me/entity-memberships");
        var otherMemberships = await other.Content.ReadFromJsonAsync<List<EntityMembershipBody>>(JsonOptions);
        Assert.NotNull(otherMemberships);
        Assert.Single(otherMemberships, membership => membership.GovernmentEntityId == active);
        Assert.DoesNotContain(otherMemberships.Select(item => item.MembershipId), id => memberships.Select(item => item.MembershipId).Contains(id));

        var denied = await clientA.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = suspended });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var missing = await clientA.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Forbidden, missing.StatusCode);
        var switched = await clientA.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = active });
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        await clientA.ReadTokenAsync(switched);
    }

    [Fact]
    public async Task EntityAdmin_ManagesMemberships_AndCannotCrossAssignOrEscalate()
    {
        var adminEmail = NewEmail();
        var memberEmail = NewEmail();
        var adminId = await CreateUserAsync(adminEmail);
        var memberId = await CreateUserAsync(memberEmail);
        var entityA = await CreateEntityAsync(GovernmentEntityStatus.Active);
        var entityB = await CreateEntityAsync(GovernmentEntityStatus.Active);
        await CreateMembershipAsync(adminId, entityA, RoleNames.EntityAdministrator);

        var admin = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.LoginAsync(adminEmail)).StatusCode);
        var switched = await admin.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entityA });
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        await admin.ReadTokenAsync(switched);

        var created = await admin.SendAsync(
            HttpMethod.Post,
            $"/api/entities/{entityA}/memberships",
            new { email = memberEmail, roles = new[] { RoleNames.TenderCreator } });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var membership = JsonSerializer.Deserialize<MembershipBody>(createdBody, JsonOptions);
        Assert.NotNull(membership);
        Assert.Contains(RoleNames.TenderCreator, membership.Roles);

        var member = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await member.LoginAsync(memberEmail)).StatusCode);
        var memberSwitch = await member.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entityA });
        Assert.Equal(HttpStatusCode.OK, memberSwitch.StatusCode);
        await member.ReadTokenAsync(memberSwitch);
        var capabilities = await member.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var caps = await capabilities.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(caps);
        Assert.Contains(PermissionNames.EntityTendersCreate, caps.Permissions);
        Assert.DoesNotContain(PermissionNames.TenderUpdate, caps.Permissions);
        Assert.DoesNotContain(caps.Permissions, permission => permission.StartsWith("committee.", StringComparison.Ordinal));

        var promoted = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/entities/{entityA}/memberships/{membership.Id}/roles",
            new { roles = new[] { RoleNames.EntityAdministrator } });
        Assert.Equal(HttpStatusCode.OK, promoted.StatusCode);
        var after = await member.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var afterCaps = await after.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(afterCaps);
        Assert.Contains(PermissionNames.EntityUsersManage, afterCaps.Permissions);

        var cross = await admin.SendAsync(HttpMethod.Get, $"/api/entities/{entityB}/memberships");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);
        var platformRole = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/entities/{entityA}/memberships/{membership.Id}/roles",
            new { roles = new[] { RoleNames.PlatformAdministrator } });
        Assert.Equal(HttpStatusCode.Forbidden, platformRole.StatusCode);
        var committee = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/entities/{entityA}/memberships/{membership.Id}/roles",
            new { roles = new[] { RoleNames.CommitteeMember } });
        Assert.Equal(HttpStatusCode.Forbidden, committee.StatusCode);
        var award = await admin.SendAsync(
            HttpMethod.Put,
            $"/api/entities/{entityA}/memberships/{membership.Id}/roles",
            new { roles = new[] { RoleNames.AwardApprover } });
        Assert.Equal(HttpStatusCode.Forbidden, award.StatusCode);

        var duplicate = await admin.SendAsync(
            HttpMethod.Post,
            $"/api/entities/{entityA}/memberships",
            new { email = memberEmail, roles = new[] { RoleNames.TenderCreator } });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var revoked = await admin.SendAsync(HttpMethod.Delete, $"/api/entities/{entityA}/memberships/{membership.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        var blocked = await member.SendAsync(HttpMethod.Get, $"/api/entities/{entityA}/memberships");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.NotEqual(Guid.Empty, memberId);
    }

    [Fact]
    public async Task PlatformEntitySearch_FindsEntitiesBeyondTheFirstFiftyAndAllowsSuspension()
    {
        var email = NewEmail();
        var adminId = await CreateUserAsync(email);
        await AssignPlatformAdminAsync(adminId);
        var prefix = $"PAGING-{Guid.NewGuid():N}";
        var target = new GovernmentEntity
        {
            Id = Guid.NewGuid(), Code = prefix + "-99", NameEn = prefix + " Water% Authority",
            NameAr = "هيئة المياه " + prefix, Status = GovernmentEntityStatus.Active, CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(fixture.BootstrapConnectionString).Options;
        await using (var db = new ApplicationDbContext(options))
        {
            db.GovernmentEntities.AddRange(Enumerable.Range(0, 50).Select(index => new GovernmentEntity
            {
                Id = Guid.NewGuid(), Code = $"{prefix}-{index:D2}", NameEn = "Test entity", NameAr = "جهة اختبار",
                Status = GovernmentEntityStatus.Active, CreatedAtUtc = DateTimeOffset.UtcNow,
            }));
            db.GovernmentEntities.Add(target);
            await db.SaveChangesAsync();
        }
        var session = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await session.LoginAsync(email)).StatusCode);
        const string path = "/api/platform/entities/page";
        using var firstResponse = await session.SendAsync(HttpMethod.Get, $"{path}?search={prefix}");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<GovernmentEntityPage>();
        Assert.NotNull(first);
        Assert.Equal(50, first.Items.Count);
        Assert.True(first.HasNextPage);
        Assert.DoesNotContain(first.Items, item => item.Id == target.Id);
        using var secondResponse = await session.SendAsync(HttpMethod.Get, $"{path}?search={prefix}&page=2");
        var second = await secondResponse.Content.ReadFromJsonAsync<GovernmentEntityPage>();
        Assert.NotNull(second);
        Assert.Equal(target.Id, Assert.Single(second.Items).Id);
        Assert.False(second.HasNextPage);

        foreach (var search in new[] { target.Code.ToLowerInvariant(), target.NameEn.ToUpperInvariant(), target.NameAr })
        {
            using var response = await session.SendAsync(HttpMethod.Get, $"{path}?search={Uri.EscapeDataString(search)}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var matches = await response.Content.ReadFromJsonAsync<GovernmentEntityPage>();
            Assert.NotNull(matches);
            Assert.Equal(target.Id, Assert.Single(matches.Items).Id);
        }

        using var suspended = await session.SendAsync(HttpMethod.Patch, $"/api/platform/entities/{target.Id}", new { status = "Suspended" });
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
        var updated = await suspended.Content.ReadFromJsonAsync<GovernmentEntityResponse>();
        Assert.Equal("Suspended", updated?.Status);
    }

    [Fact]
    public async Task PlatformAdmin_CreatesEntityAndGrant_EntityUserSeesNoGrantRows()
    {
        var adminEmail = NewEmail();
        var userEmail = NewEmail();
        var adminId = await CreateUserAsync(adminEmail);
        var userId = await CreateUserAsync(userEmail);
        await AssignPlatformAdminAsync(adminId);
        var entityA = await CreateEntityAsync(GovernmentEntityStatus.Active);
        var entityB = await CreateEntityAsync(GovernmentEntityStatus.Active);
        await CreateMembershipAsync(userId, entityA, RoleNames.EntityAdministrator);

        var admin = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.LoginAsync(adminEmail)).StatusCode);
        var code = "P" + Guid.NewGuid().ToString("N")[..10];
        var created = await admin.SendAsync(HttpMethod.Post, "/api/platform/entities", new { code, nameEn = "Platform", nameAr = "منصة" });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entity = JsonSerializer.Deserialize<EntityBody>(createdBody, JsonOptions);
        Assert.NotNull(entity);
        Assert.True(await AuditExistsAsync(AuditActions.Platform.EntityCreated, entity.Id.ToString("D")));

        var grantResponse = await admin.SendAsync(
            HttpMethod.Post,
            "/api/platform/cross-entity-grants",
            new
            {
                sourceGovernmentEntityId = entityA,
                targetGovernmentEntityId = entityB,
                scope = "OperationalReport",
                expiresAtUtc = DateTimeOffset.UtcNow.AddDays(2),
            });
        var grantBody = await grantResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, grantResponse.StatusCode);
        var grant = JsonSerializer.Deserialize<GrantBody>(grantBody, JsonOptions);
        Assert.NotNull(grant);
        Assert.True(await AuditExistsAsync(AuditActions.Platform.CrossEntityGrantCreated, grant.Id.ToString("D")));

        await using (var app = new NpgsqlConnection(fixture.AppConnectionString))
        {
            await app.OpenAsync();
            await using var tx = await app.BeginTransactionAsync();
            await using var set = new NpgsqlCommand("SELECT set_config('app.current_tenant', @id, true);", app, tx);
            set.Parameters.AddWithValue("id", entityA.ToString("D"));
            await set.ExecuteScalarAsync();
            await using var count = new NpgsqlCommand("SELECT COUNT(*) FROM \"CrossEntityGrants\"", app, tx);
            Assert.Equal(0, Convert.ToInt32(await count.ExecuteScalarAsync()));
            await tx.CommitAsync();
        }

        var revoked = await admin.SendAsync(HttpMethod.Delete, $"/api/platform/cross-entity-grants/{grant.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        Assert.True(await AuditExistsAsync(AuditActions.Platform.CrossEntityGrantRevoked, grant.Id.ToString("D")));
        using var auditResponse = await admin.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?pageSize=100");
        Assert.Equal(HttpStatusCode.OK, auditResponse.StatusCode);
        var slice = await auditResponse.Content.ReadFromJsonAsync<PlatformAuditLogPageResponse>(JsonOptions);
        var auditedGrant = Assert.Single(slice!.Items, row =>
            row.ResourceId == grant.Id.ToString("D") && row.Action == AuditActions.Platform.CrossEntityGrantRevoked);
        Assert.NotNull(auditedGrant.Resource?.Target);
        Assert.NotEqual(auditedGrant.Resource.Subject.Code, auditedGrant.Resource.Target.Code);
        Assert.Equal("OperationalReport", auditedGrant.Resource.Scope);

        var user = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await user.LoginAsync(userEmail)).StatusCode);
        var denied = await user.SendAsync(HttpMethod.Get, "/api/platform/entities");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task SupplierContext_RequiresMembershipRole_ForSupplierPermissions()
    {
        var email = NewEmail();
        var userId = await CreateUserAsync(email);
        var supplierId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        await ExecuteSuperAsync(
            """
            INSERT INTO "Suppliers" ("Id", "Code", "LegalName", "CreatedAtUtc")
            VALUES (@id, @code, 'Supplier', now());
            INSERT INTO "SupplierMemberships" ("Id", "UserId", "SupplierId", "Status", "CreatedAtUtc")
            VALUES (@membershipId, @userId, @id, 'Active', now());
            """,
            ("id", supplierId),
            ("code", "S" + supplierId.ToString("N")[..10]),
            ("membershipId", membershipId),
            ("userId", userId));

        var client = await CreateSessionAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.LoginAsync(email)).StatusCode);
        var switched = await client.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId });
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        await client.ReadTokenAsync(switched);
        var before = await client.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var beforeCaps = await before.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(beforeCaps);
        Assert.DoesNotContain(PermissionNames.SupplierBidsSubmit, beforeCaps.Permissions);

        await ExecuteSuperAsync(
            """
            INSERT INTO "SupplierMembershipRoles" ("Id", "SupplierMembershipId", "RoleDefinitionId")
            SELECT @id, @membershipId, "Id" FROM "RoleDefinitions" WHERE "Name" = 'SupplierUser';
            """,
            ("id", Guid.NewGuid()),
            ("membershipId", membershipId));

        var after = await client.SendAsync(HttpMethod.Get, "/api/me/capabilities");
        var afterCaps = await after.Content.ReadFromJsonAsync<CapabilitiesBody>(JsonOptions);
        Assert.NotNull(afterCaps);
        Assert.Contains(PermissionNames.SupplierBidsSubmit, afterCaps.Permissions);
        Assert.DoesNotContain(PermissionNames.SupplierOrgManage, afterCaps.Permissions);
    }

    [Fact]
    public async Task ResolvedDbContext_UsesTheScopedTenantContext()
    {
        var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var tenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var entityId = Guid.NewGuid();
        tenant.SetEntity(entityId);
        Assert.Equal(entityId, db.CurrentGovernmentEntityId);
    }

    private async Task<bool> AuditExistsAsync(string action, string resourceId)
    {
        await using var connection = new NpgsqlConnection(fixture.BootstrapConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT COUNT(*) FROM "AuditLogs"
            WHERE "Action" = @action AND "ResourceId" = @resourceId;
            """,
            connection);
        command.Parameters.AddWithValue("action", action);
        command.Parameters.AddWithValue("resourceId", resourceId);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) >= 1;
    }

    private async Task<Guid> CreateUserAsync(string email)
    {
        var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
        };
        var result = await users.CreateAsync(user, "Password1");
        Assert.True(result.Succeeded, string.Join(",", result.Errors.Select(error => error.Code)));
        return user.Id;
    }

    private async Task AssignPlatformAdminAsync(Guid userId)
    {
        var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = await db.RoleDefinitions.SingleAsync(item => item.Name == RoleNames.PlatformAdministrator);
        db.PlatformUserRoles.Add(new PlatformUserRole
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleDefinitionId = role.Id,
        });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> CreateEntityAsync(GovernmentEntityStatus status)
    {
        var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = Guid.NewGuid();
        db.GovernmentEntities.Add(new GovernmentEntity
        {
            Id = id,
            Code = "E" + id.ToString("N")[..12],
            NameEn = "Entity",
            NameAr = "جهة",
            Status = status,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private Task CreateMembershipAsync(Guid userId, Guid entityId, string roleName) =>
        CreateMembershipReturningIdAsync(userId, entityId, roleName);

    private async Task<Guid> CreateMembershipReturningIdAsync(Guid userId, Guid entityId, string roleName)
    {
        var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var role = await db.RoleDefinitions.SingleAsync(item => item.Name == roleName);
        await unitOfWork.BeginEntityTransactionAsync(entityId);
        var membership = new EntityMembership
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            GovernmentEntityId = entityId,
            Status = MembershipStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        db.EntityMemberships.Add(membership);
        db.EntityMembershipRoles.Add(new EntityMembershipRole
        {
            Id = Guid.NewGuid(),
            EntityMembershipId = membership.Id,
            RoleDefinitionId = role.Id,
            GovernmentEntityId = entityId,
        });
        await db.SaveChangesAsync();
        await unitOfWork.CommitAsync();
        return membership.Id;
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

    private async Task<ApiSession> CreateSessionAsync()
    {
        var factory = await CreateFactoryAsync();
        return new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
    }

    private async Task<WebApplicationFactory<Program>> CreateFactoryAsync()
    {
        await fixture.EnsureMigratedAsync();
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:App", fixture.AppConnectionString);
            builder.UseSetting("ConnectionStrings:Migrate", "Host=127.0.0.1;Port=1;Database=invalid;Username=invalid;Password=invalid;");
            builder.UseSetting("Auth:SigningKey", "integration-test-signing-key-32b!");
            builder.UseSetting("Auth:Issuer", "eprocurement-test");
            builder.UseSetting("Auth:Audience", "eprocurement-test");
            builder.UseSetting("Auth:LoginPermitLimit", "100");
            builder.UseSetting("Auth:LoginWindowSeconds", "120");
        });
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private sealed record EntityMembershipBody(Guid MembershipId, Guid GovernmentEntityId, string Status);

    private sealed record MembershipBody(Guid Id, Guid UserId, string Email, string Status, string[] Roles);

    private sealed record CapabilitiesBody(string[] Permissions, Guid? ActiveGovernmentEntityId, Guid? SupplierOrganizationId);

    private sealed record EntityBody(Guid Id, string Code, string Status);

    private sealed record GrantBody(Guid Id);

    private sealed class ApiSession(HttpClient client)
    {
        private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

        public async Task<HttpResponseMessage> LoginAsync(string email)
        {
            var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new { email, password = "Password1" }, bearer: false);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await ReadTokenAsync(response);
            return response;
        }

        public async Task ReadTokenAsync(HttpResponseMessage response)
        {
            var body = await response.Content.ReadFromJsonAsync<TokenBody>(JsonOptions);
            if (body?.AccessToken is not null)
            {
                AccessToken = body.AccessToken;
            }

            if (body?.CsrfToken is not null)
            {
                Csrf = body.CsrfToken;
            }
        }

        public string? AccessToken { get; private set; }

        public string? Csrf { get; private set; }

        public Dictionary<string, string> SnapshotCookies() => new(_cookies, StringComparer.Ordinal);

        public void RestoreCookies(Dictionary<string, string> snapshot)
        {
            _cookies.Clear();
            foreach (var (name, value) in snapshot)
            {
                _cookies[name] = value;
            }

            Csrf = _cookies.TryGetValue(AuthCookies.Csrf, out var csrf) ? csrf : Csrf;
        }

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, bool bearer = true, bool csrf = false)
        {
            using var request = new HttpRequestMessage(method, url);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            if (bearer && AccessToken is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
            }

            if (csrf && Csrf is not null)
            {
                request.Headers.TryAddWithoutValidation(AuthCookies.CsrfHeader, Csrf);
            }

            if (_cookies.Count > 0)
            {
                request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
            }

            var response = await client.SendAsync(request);
            if (response.Headers.TryGetValues("Set-Cookie", out var values))
            {
                foreach (var value in values)
                {
                    var pair = value.Split(';', 2)[0];
                    var separator = pair.IndexOf('=');
                    if (separator <= 0)
                    {
                        continue;
                    }

                    var name = pair[..separator].Trim();
                    var cookieValue = pair[(separator + 1)..].Trim();
                    if (cookieValue.Length == 0)
                    {
                        _cookies.Remove(name);
                    }
                    else
                    {
                        _cookies[name] = cookieValue;
                    }
                }
            }

            return response;
        }
    }

    private sealed record TokenBody(string AccessToken, DateTimeOffset ExpiresAtUtc, string CsrfToken);
}

[Collection(nameof(PostgreSqlCollection))]
public sealed class LoginRateLimitTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public async Task Login_IsRateLimited()
    {
        await fixture.EnsureMigratedAsync();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:App", fixture.AppConnectionString);
            builder.UseSetting("Auth:SigningKey", "integration-test-signing-key-32b!");
            builder.UseSetting("Auth:Issuer", "eprocurement-test");
            builder.UseSetting("Auth:Audience", "eprocurement-test");
            builder.UseSetting("Auth:LoginPermitLimit", "2");
            builder.UseSetting("Auth:LoginWindowSeconds", "60");
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var email = $"rate-{Guid.NewGuid():N}@example.com";
        HttpStatusCode? limited = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Password1" });
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                limited = response.StatusCode;
                break;
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, limited);
    }
}
