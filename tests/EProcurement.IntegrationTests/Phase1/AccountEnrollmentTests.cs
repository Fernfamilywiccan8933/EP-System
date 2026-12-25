using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EProcurement.Application.Auth;
using EProcurement.Application.Auditing;
using EProcurement.Application.Platform;
using EProcurement.Application.Rbac;
using EProcurement.Application.Suppliers;
using EProcurement.IntegrationTests.Database;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EProcurement.IntegrationTests.Phase1;

[Collection(nameof(PostgreSqlCollection))]
public sealed class AccountEnrollmentTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public async Task SignedInvitations_CreateAccountsWithOnlyTheAssignedOrganizationRole()
    {
        const string basePath = "/api/platform/user-enrollment";
        var marker = Guid.NewGuid().ToString("N");
        var adminEmail = $"enrollment-admin-{marker}@example.test";
        var issuer = await Phase1IntegrationSupport.CreateUserAsync(fixture, adminEmail);
        await Phase1IntegrationSupport.AssignPlatformAdminAsync(fixture, issuer);
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        using var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var publicClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var admin = new ApiSession(adminClient);
        await admin.LoginAsync(adminEmail);

        using var createEntity = await admin.SendAsync(HttpMethod.Post, "/api/platform/entities",
            new { code = $"INV-{marker}", nameEn = "Test ministry", nameAr = "وزارة للاختبار" });
        Assert.Equal(HttpStatusCode.Created, createEntity.StatusCode);
        var entity = await createEntity.Content.ReadFromJsonAsync<GovernmentEntityResponse>();
        Assert.NotNull(entity);

        using var createSupplier = await admin.SendAsync(HttpMethod.Post, $"{basePath}/suppliers",
            new CreateSupplierOrganizationRequest($"SUP-{marker}", "Test supplier", "مورّد للاختبار"));
        Assert.Equal(HttpStatusCode.OK, createSupplier.StatusCode);
        var supplier = await createSupplier.Content.ReadFromJsonAsync<EnrollmentOrganization>();
        Assert.NotNull(supplier);
        using var optionsResponse = await admin.SendAsync(HttpMethod.Get, basePath);
        var options = await optionsResponse.Content.ReadFromJsonAsync<EnrollmentOptions>();
        Assert.NotNull(options);
        Assert.Contains(options.Entities, item => item.Id == entity.Id);
        Assert.Contains(options.Suppliers, item => item.Id == supplier.Id);

        using var unauthorized = await publicClient.PostAsJsonAsync($"{basePath}/invitations",
            new InviteAccountRequest($"outsider-{marker}@example.test", "entity", entity.Id, RoleNames.EntityAdministrator));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var platformRole = await admin.SendAsync(HttpMethod.Post, $"{basePath}/invitations",
            new InviteAccountRequest($"outsider-{marker}@example.test", "entity", entity.Id, RoleNames.PlatformAdministrator));
        Assert.Equal(HttpStatusCode.BadRequest, platformRole.StatusCode);

        var scenarios = new[]
        {
            ("entity", entity.Id, RoleNames.EntityAdministrator, PermissionNames.EntityUsersManage, false),
            ("entity", entity.Id, RoleNames.ProcurementOfficer, PermissionNames.EntityTendersPublish, false),
            ("supplier", supplier.Id, RoleNames.SupplierRepresentative, PermissionNames.SupplierUsersManage, true),
            ("supplier", supplier.Id, RoleNames.SupplierRepresentative, PermissionNames.SupplierBidsSubmit, false),
        };

        foreach (var (kind, organizationId, role, capability, delegateManagement) in scenarios)
        {
            var email = $"{role.ToLowerInvariant()}-{delegateManagement.ToString().ToLowerInvariant()}-{marker}@example.test";
            using var issued = await admin.SendAsync(HttpMethod.Post, $"{basePath}/invitations",
                new InviteAccountRequest(email, kind, organizationId, role, delegateManagement));
            Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
            Assert.True(issued.Headers.CacheControl?.NoStore);
            var invitation = await issued.Content.ReadFromJsonAsync<JsonElement>();
            var token = invitation.GetProperty("token").GetString()!;
            var invalidToken = (token[0] == 'A' ? "B" : "A") + token[1..];
            using var tampered = await publicClient.PostAsJsonAsync("/api/auth/signup",
                new AcceptInvitationRequest(invalidToken, "Password1"));
            Assert.Equal(HttpStatusCode.BadRequest, tampered.StatusCode);

            using var registered = await publicClient.PostAsJsonAsync("/api/auth/signup",
                new AcceptInvitationRequest(token, "Password1"));
            Assert.Equal(HttpStatusCode.NoContent, registered.StatusCode);
            using var replay = await publicClient.PostAsJsonAsync("/api/auth/signup",
                new AcceptInvitationRequest(token, "OtherPassword2"));
            Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);

            using var memberClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var member = new ApiSession(memberClient);
            await member.LoginAsync(email);
            object selection = kind == "entity" ? new { governmentEntityId = organizationId } : new { supplierId = organizationId };
            using var context = await member.SendAsync(HttpMethod.Post, $"/api/auth/context/{kind}", selection);
            Assert.Equal(HttpStatusCode.OK, context.StatusCode);
            await member.ReadTokenAsync(context);
            using var caps = await member.SendAsync(HttpMethod.Get, "/api/me/capabilities");
            var permitted = (await caps.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("permissions").EnumerateArray()
                .Select(value => value.GetString()).ToList();
            Assert.Contains(capability, permitted);
            Assert.DoesNotContain(PermissionNames.PlatformUsersInvite, permitted);
            if (kind == "supplier")
            {
                var managementPath = $"{basePath}/suppliers/{organizationId}/user-management";
                var supplierPath = $"/api/supplier/organizations/{organizationId}";
                Assert.Equal(delegateManagement, permitted.Contains(PermissionNames.SupplierUsersManage));
                using var selfGrant = await member.SendAsync(HttpMethod.Put, managementPath, new SetSupplierUserManagementRequest(email, true));
                Assert.Equal(HttpStatusCode.Forbidden, selfGrant.StatusCode);
                var colleague = new InviteSupplierRepresentativeRequest($"colleague-{marker}@example.test");
                using var crossSupplier = await member.SendAsync(HttpMethod.Post, $"/api/supplier/organizations/{Guid.NewGuid()}/invitations", colleague);
                Assert.Equal(HttpStatusCode.Forbidden, crossSupplier.StatusCode);
                using var supplierInvitation = await member.SendAsync(HttpMethod.Post, $"{supplierPath}/invitations", colleague);
                Assert.Equal(delegateManagement ? HttpStatusCode.OK : HttpStatusCode.Forbidden, supplierInvitation.StatusCode);
                if (delegateManagement)
                {
                    var colleagueToken = (await supplierInvitation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
                    using var enrolled = await publicClient.PostAsJsonAsync("/api/auth/signup", new AcceptInvitationRequest(colleagueToken, "Password1"));
                    Assert.Equal(HttpStatusCode.NoContent, enrolled.StatusCode);
                    using var list = await member.SendAsync(HttpMethod.Get, $"{supplierPath}/memberships");
                    var colleagueRow = Assert.Single((await list.Content.ReadFromJsonAsync<SupplierMembershipResponse[]>())!,
                        row => row.Email == colleague.Email);
                    Assert.False(colleagueRow.CanManageUsers);
                    Assert.Equal(RoleNames.SupplierRepresentative, Assert.Single(colleagueRow.Roles));
                    using var revoked = await member.SendAsync(HttpMethod.Delete, $"{supplierPath}/memberships/{colleagueRow.Id}");
                    Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
                    using var refreshed = await member.SendAsync(HttpMethod.Get, $"{supplierPath}/memberships");
                    Assert.Contains((await refreshed.Content.ReadFromJsonAsync<SupplierMembershipResponse[]>())!,
                        row => row.Id == colleagueRow.Id && row.Status == "Revoked");
                }
                using var update = await admin.SendAsync(HttpMethod.Put, managementPath, new SetSupplierUserManagementRequest(email, !delegateManagement));
                Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
                using var changed = await member.SendAsync(HttpMethod.Get, "/api/me/capabilities");
                var updated = (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("permissions").EnumerateArray()
                    .Select(value => value.GetString()).ToList();
                Assert.Equal(!delegateManagement, updated.Contains(PermissionNames.SupplierUsersManage));
                Assert.Contains(PermissionNames.SupplierBidsSubmit, updated);
            }
            using var forbidden = await member.SendAsync(HttpMethod.Get, basePath);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using var audit = await admin.SendAsync(HttpMethod.Get, "/api/platform/audit-logs?pageSize=100");
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
        var items = (await audit.Content.ReadFromJsonAsync<PlatformAuditLogPageResponse>())!.Items;
        Assert.Contains(items, item => item.ResourceId == entity.Id.ToString("D")
            && item.Resource?.Subject.NameAr == entity.NameAr);
        Assert.Contains(items, item => item.ResourceId == supplier.Id.ToString("D")
            && item.Resource?.Subject.NameEn == supplier.NameEn);
        foreach (var (_, _, role, _, delegateManagement) in scenarios)
            Assert.Contains(items, item => item.Action == AuditActions.Platform.AccountInvited
                && item.Resource?.Subject.NameEn == $"{role.ToLowerInvariant()}-{delegateManagement.ToString().ToLowerInvariant()}-{marker}@example.test");
    }
}
