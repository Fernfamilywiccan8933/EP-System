using EProcurement.Application.Auditing;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Rbac;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using EProcurement.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.UnitTests;

public sealed class Phase1FoundationTests
{
    [Fact]
    public void AuditActions_AreClassified_AndBranchesDoNotOverlap()
    {
        Assert.All(AuditActions.All, action => Assert.True(AuditActionCatalog.TryClassify(action, out _)));
        Assert.False(AuditActionCatalog.TryClassify("not.a.real.action", out _));

        var authentication = AuditActions.Authentication.ToHashSet(StringComparer.Ordinal);
        var entity = AuditActions.EntityMutations.ToHashSet(StringComparer.Ordinal);
        var platform = AuditActions.PlatformMutations.ToHashSet(StringComparer.Ordinal);
        var supplier = AuditActions.SupplierMutations.ToHashSet(StringComparer.Ordinal);
        Assert.Empty(authentication.Intersect(entity));
        Assert.Empty(authentication.Intersect(platform));
        Assert.Empty(authentication.Intersect(supplier));
        Assert.Empty(entity.Intersect(platform));
        Assert.Empty(entity.Intersect(supplier));
        Assert.Empty(platform.Intersect(supplier));
        Assert.Equal(AuditActions.All.Count, authentication.Count + entity.Count + platform.Count + supplier.Count);
    }

    [Fact]
    public void RlsMigration_ContainsEveryAuditAction()
    {
        var root = FindRepositoryRoot();
        var migrations = Directory
            .GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => path.Contains("Migrations", StringComparison.Ordinal) && !path.Contains("Designer", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToArray();
        var sql = string.Join('\n', migrations);
        Assert.All(AuditActions.All, action => Assert.Contains($"'{action}'", sql, StringComparison.Ordinal));
    }

    [Fact]
    public void ProcurementOfficerSeed_IncludesEntityAndTenderPermissions()
    {
        var permissions = RbacCatalog.PermissionNamesForRole(RoleNames.ProcurementOfficer);
        Assert.Contains(PermissionNames.EntityTendersCreate, permissions);
        Assert.Contains(PermissionNames.TenderUpdate, permissions);
        Assert.Contains(PermissionNames.TenderViewInternal, permissions);
        Assert.Contains(PermissionNames.TenderDocumentsManage, permissions);
    }

    [Fact]
    public void ScoringPermission_IsNotBundledWithOperationalRoles()
    {
        Assert.Contains(RbacCatalog.Permissions, permission => permission.Name == PermissionNames.EntityScoringRunOfficial);
        var scoring = Assert.Single(RbacCatalog.Roles,
            role => role.PermissionNames.Contains(PermissionNames.EntityScoringRunOfficial));
        Assert.Equal(RoleNames.AwardOfficer, scoring.Name);
        Assert.Equal(RoleAssignmentKind.EntityMembershipRole, scoring.AllowedAssignmentKinds);
        Assert.Contains(PermissionNames.EntityAwardsDecide, scoring.PermissionNames);
        Assert.Equal(8, RbacCatalog.Roles.Count);
        Assert.DoesNotContain(PermissionNames.SupplierUsersManage, RbacCatalog.PermissionNamesForRole(RoleNames.SupplierRepresentative));
    }

    [Fact]
    public void AssignmentKinds_RejectCommitteeAndPlatformRolesOnEntityMembership()
    {
        Assert.False(RoleAssignmentRules.Allows(
            RbacCatalog.GetRole(RoleNames.TechnicalReviewer).AllowedAssignmentKinds,
            RoleAssignmentKind.EntityMembershipRole));
        Assert.False(RoleAssignmentRules.Allows(
            RbacCatalog.GetRole(RoleNames.FinancialReviewer).AllowedAssignmentKinds,
            RoleAssignmentKind.EntityMembershipRole));
        Assert.False(RoleAssignmentRules.Allows(
            RbacCatalog.GetRole(RoleNames.PlatformAdministrator).AllowedAssignmentKinds,
            RoleAssignmentKind.EntityMembershipRole));
        Assert.True(RoleAssignmentRules.Allows(
            RbacCatalog.GetRole(RoleNames.ProcurementOfficer).AllowedAssignmentKinds,
            RoleAssignmentKind.EntityMembershipRole));
        Assert.False(RoleAssignmentRules.Allows(
            RbacCatalog.GetRole(RoleNames.SupplierRepresentative).AllowedAssignmentKinds,
            RoleAssignmentKind.EntityMembershipRole));
    }

    [Fact]
    public void SupplierActorMayAssign_RejectsPlatformOrEntityRoles()
    {
        Assert.False(RoleAssignmentRules.SupplierActorMayAssign([
            new AssignedPermission(PermissionNames.PlatformEntitiesCreate, PermissionScope.Platform),
        ]));
        Assert.False(RoleAssignmentRules.SupplierActorMayAssign([
            new AssignedPermission(PermissionNames.EntityTendersCreate, PermissionScope.Entity),
        ]));
        Assert.True(RoleAssignmentRules.SupplierActorMayAssign([
            new AssignedPermission(PermissionNames.SupplierUsersManage, PermissionScope.SupplierOrganization),
        ]));
    }

    [Fact]
    public void GeneralDelegationRule_RejectsPermissionsOutsideTheActorScope()
    {
        var actor = RbacCatalog.PermissionNamesForRole(RoleNames.EntityAdministrator).ToHashSet(StringComparer.Ordinal);
        Assert.False(RoleAssignmentRules.EntityActorMayAssign(actor, PermissionsOf(RoleNames.AwardOfficer)));
        Assert.False(RoleAssignmentRules.EntityActorMayAssign(actor, PermissionsOf(RoleNames.PlatformAdministrator)));
        Assert.False(RoleAssignmentRules.EntityActorMayAssign(actor, PermissionsOf(RoleNames.ProcurementOfficer)));
    }

    [Fact]
    public async Task Evaluator_IsScopeSafe()
    {
        var source = new FakeSource();
        source.Entity.AddRange(
        [
            new AssignedPermission(PermissionNames.EntityTendersCreate, PermissionScope.Entity),
            new AssignedPermission(PermissionNames.TenderUpdate, PermissionScope.Tender),
            new AssignedPermission(PermissionNames.CommitteeBidsViewOpened, PermissionScope.Committee),
            new AssignedPermission(PermissionNames.SupplierBidsSubmit, PermissionScope.SupplierOrganization),
            new AssignedPermission(PermissionNames.PlatformEntitiesCreate, PermissionScope.Platform),
        ]);
        var evaluator = new PermissionEvaluator(source);
        var userId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var tenderId = Guid.NewGuid();

        Assert.True(await evaluator.HasPermissionAsync(userId, PermissionNames.EntityTendersCreate, entityId, null, null, null));
        Assert.False(await evaluator.HasPermissionAsync(userId, PermissionNames.TenderUpdate, entityId, null, tenderId, null));
        Assert.False(await evaluator.HasPermissionAsync(userId, PermissionNames.CommitteeBidsViewOpened, entityId, null, null, Guid.NewGuid()));
        Assert.False(await evaluator.HasPermissionAsync(userId, PermissionNames.SupplierBidsSubmit, entityId, null, null, null));
        Assert.False(await evaluator.HasPermissionAsync(userId, PermissionNames.PlatformEntitiesCreate, entityId, null, null, null));

        source.Supplier.Add(new AssignedPermission(PermissionNames.SupplierBidsSubmit, PermissionScope.SupplierOrganization));
        var supplierId = Guid.NewGuid();
        Assert.False(await evaluator.HasPermissionAsync(userId, PermissionNames.SupplierBidsSubmit, null, null, null, null));
        Assert.True(await evaluator.HasPermissionAsync(userId, PermissionNames.SupplierBidsSubmit, null, supplierId, null, null));

        var effective = await evaluator.GetEffectivePermissionsAsync(new PermissionQuery(userId, entityId, supplierId));
        Assert.Contains(PermissionNames.EntityTendersCreate, effective);
        Assert.Contains(PermissionNames.SupplierBidsSubmit, effective);
        Assert.DoesNotContain(PermissionNames.TenderUpdate, effective);
        Assert.DoesNotContain(PermissionNames.CommitteeBidsViewOpened, effective);
    }

    [Fact]
    public void PasswordHash_IsNotReversible()
    {
        var hasher = new PasswordHasher<ApplicationUser>();
        var user = new ApplicationUser();
        const string password = "Password1";
        var hash = hasher.HashPassword(user, password);
        Assert.NotEqual(password, hash);
        Assert.DoesNotContain(password, hash, StringComparison.Ordinal);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, hash, password));
    }

    [Fact]
    public void TenantOperation_WithoutTransaction_IsRejected()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none")
            .Options;
        var unitOfWork = new UnitOfWork(new ApplicationDbContext(options), new TenantContext());
        var exception = Assert.Throws<InvalidOperationException>(() => unitOfWork.EnsureEntityTransaction());
        Assert.Contains("transaction", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MalformedTenantGuc_IsRejectedBeforeSql()
    {
        Assert.Throws<InvalidOperationException>(() => TenantGucValue.ParseRequired("not-a-uuid"));
        Assert.Throws<InvalidOperationException>(() => TenantGucValue.ParseRequired(""));
        Assert.Throws<InvalidOperationException>(() => TenantGucValue.Format(Guid.Empty));
        var id = Guid.NewGuid();
        Assert.Equal(id.ToString("D"), TenantGucValue.Format(id));
        Assert.Equal(id, TenantGucValue.ParseRequired(id.ToString("D")));
    }

    [Fact]
    public void RbacIds_AreStable()
    {
        Assert.Equal(RbacIds.For("permission:entity.tenders.create"), RbacIds.For("permission:entity.tenders.create"));
        Assert.NotEqual(RbacIds.For("role:TenderCreator"), RbacIds.For("permission:entity.tenders.create"));
    }

    private static IReadOnlyList<AssignedPermission> PermissionsOf(string roleName) =>
        RbacCatalog.PermissionNamesForRole(roleName)
            .Select(name => new AssignedPermission(name, RbacCatalog.FindPermission(name)!.RequiredScope))
            .ToArray();

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PHASE_1_IMPLEMENTATION_PLAN.md")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Repository root was not found.");
    }

    private sealed class FakeSource : IPermissionAssignmentSource
    {
        public List<AssignedPermission> Platform { get; } = [];

        public List<AssignedPermission> Entity { get; } = [];

        public List<AssignedPermission> Supplier { get; } = [];

        public Task<IReadOnlyList<AssignedPermission>> GetPlatformAssignmentsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AssignedPermission>>(Platform);

        public Task<IReadOnlyList<AssignedPermission>> GetEntityRoleAssignmentsAsync(Guid userId, Guid governmentEntityId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AssignedPermission>>(Entity);

        public Task<IReadOnlyList<AssignedPermission>> GetTenderRoleAssignmentsAsync(Guid userId, Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AssignedPermission>>([]);

        public Task<IReadOnlyList<AssignedPermission>> GetSupplierRoleAssignmentsAsync(Guid userId, Guid supplierId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AssignedPermission>>(Supplier);
    }
}
