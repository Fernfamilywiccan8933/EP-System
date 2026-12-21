using EProcurement.Domain.Bids;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Auditing;
using EProcurement.Domain.Grants;
using EProcurement.Domain.Jobs;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Identity;
using EProcurement.Infrastructure.Persistence.Configurations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Data;

public sealed class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly ITenantContext? _tenantContext;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : this(options, null)
    {
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantContext? tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public Guid? CurrentGovernmentEntityId => _tenantContext?.GovernmentEntityId;

    public Guid? CurrentSupplierOrganizationId => _tenantContext?.SupplierOrganizationId;

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<GovernmentEntity> GovernmentEntities => Set<GovernmentEntity>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();

    public DbSet<EntitySupplierRegistration> EntitySupplierRegistrations => Set<EntitySupplierRegistration>();

    public DbSet<PermissionDefinition> PermissionDefinitions => Set<PermissionDefinition>();

    public DbSet<RoleDefinition> RoleDefinitions => Set<RoleDefinition>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<EntityMembership> EntityMemberships => Set<EntityMembership>();

    public DbSet<EntityMembershipRole> EntityMembershipRoles => Set<EntityMembershipRole>();

    public DbSet<SupplierMembership> SupplierMemberships => Set<SupplierMembership>();

    public DbSet<SupplierMembershipRole> SupplierMembershipRoles => Set<SupplierMembershipRole>();

    public DbSet<PlatformUserRole> PlatformUserRoles => Set<PlatformUserRole>();

    public DbSet<CrossEntityGrant> CrossEntityGrants => Set<CrossEntityGrant>();

    public DbSet<BackgroundJob> BackgroundJobs => Set<BackgroundJob>();

    public DbSet<FinancialOpening> FinancialOpenings => Set<FinancialOpening>();

    public DbSet<TechnicalBidEvaluation> TechnicalBidEvaluations => Set<TechnicalBidEvaluation>();

    public DbSet<FinancialBidEvaluation> FinancialBidEvaluations => Set<FinancialBidEvaluation>();

    public DbSet<TechnicalOpening> TechnicalOpenings => Set<TechnicalOpening>();

    public DbSet<TenderCommitteeMember> TenderCommitteeMembers => Set<TenderCommitteeMember>();

    public DbSet<OfficialScoringRun> OfficialScoringRuns => Set<OfficialScoringRun>();

    public DbSet<TenderAward> TenderAwards => Set<TenderAward>();

    public DbSet<BidPriceQuote> BidPriceQuotes => Set<BidPriceQuote>();

    public DbSet<Bid> Bids => Set<Bid>();

    public DbSet<BidDocument> BidDocuments => Set<BidDocument>();

    public DbSet<Tender> Tenders => Set<Tender>();

    public DbSet<TenderTranslation> TenderTranslations => Set<TenderTranslation>();

    public DbSet<TenderRoleAssignment> TenderRoleAssignments => Set<TenderRoleAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshTokenConfiguration());
        modelBuilder.ApplyConfiguration(new GovernmentEntityConfiguration());
        modelBuilder.ApplyConfiguration(new SupplierConfiguration());
        modelBuilder.ApplyConfiguration(new EntitySupplierRegistrationConfiguration());
        modelBuilder.ApplyConfiguration(new PermissionDefinitionConfiguration());
        modelBuilder.ApplyConfiguration(new RoleDefinitionConfiguration());
        modelBuilder.ApplyConfiguration(new RolePermissionConfiguration());
        modelBuilder.ApplyConfiguration(new EntityMembershipConfiguration());
        modelBuilder.ApplyConfiguration(new EntityMembershipRoleConfiguration());
        modelBuilder.ApplyConfiguration(new SupplierMembershipConfiguration());
        modelBuilder.ApplyConfiguration(new SupplierMembershipRoleConfiguration());
        modelBuilder.ApplyConfiguration(new PlatformUserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new CrossEntityGrantConfiguration());
        modelBuilder.ApplyConfiguration(new BackgroundJobConfiguration());
        modelBuilder.ApplyConfiguration(new TenderConfiguration());
        modelBuilder.ApplyConfiguration(new BidConfiguration());
        modelBuilder.Entity<OfficialScoringRun>().HasKey(run => new { run.GovernmentEntityId, run.TenderId });
        modelBuilder.Entity<OfficialScoringRun>().HasOne<FinancialOpening>().WithOne()
            .HasForeignKey<OfficialScoringRun>(run => new { run.GovernmentEntityId, run.TenderId }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TenderAward>(builder =>
        {
            builder.HasKey(award => new { award.GovernmentEntityId, award.TenderId });
            builder.Property(award => award.Reason).HasMaxLength(2000);
            builder.HasIndex(award => new { award.SupplierId, award.AwardedAtUtc, award.TenderId });
            builder.HasOne<OfficialScoringRun>().WithOne()
                .HasForeignKey<TenderAward>(award => new { award.GovernmentEntityId, award.TenderId, award.ScoringRunId })
                .HasPrincipalKey<OfficialScoringRun>(run => new { run.GovernmentEntityId, run.TenderId, run.Id })
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Bid>().WithOne()
                .HasForeignKey<TenderAward>(award => new { award.GovernmentEntityId, award.TenderId, award.BidId, award.SupplierId })
                .HasPrincipalKey<Bid>(bid => new { bid.GovernmentEntityId, bid.TenderId, bid.Id, bid.SupplierId })
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<BidPriceQuote>().HasKey(quote => new { quote.GovernmentEntityId, quote.TenderId, quote.BidId });
        modelBuilder.Entity<BidPriceQuote>().HasOne<Bid>().WithOne()
            .HasForeignKey<BidPriceQuote>(quote => new { quote.GovernmentEntityId, quote.TenderId, quote.BidId })
            .HasPrincipalKey<Bid>(bid => new { bid.GovernmentEntityId, bid.TenderId, bid.Id })
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.ApplyConfiguration(new TechnicalOpeningConfiguration());
        modelBuilder.ApplyConfiguration(new FinancialOpeningConfiguration());
        modelBuilder.ApplyConfiguration(new TechnicalBidEvaluationConfiguration());
        modelBuilder.ApplyConfiguration(new FinancialBidEvaluationConfiguration());
        modelBuilder.ApplyConfiguration(new TenderCommitteeMemberConfiguration());
        modelBuilder.ApplyConfiguration(new BidDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new TenderTranslationConfiguration());
        modelBuilder.ApplyConfiguration(new TenderRoleAssignmentConfiguration());

        modelBuilder.Entity<EntityMembership>().HasQueryFilter(
            membership => CurrentGovernmentEntityId != null && membership.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<EntityMembershipRole>().HasQueryFilter(
            assignment => CurrentGovernmentEntityId != null && assignment.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<BackgroundJob>().HasQueryFilter(
            job => CurrentGovernmentEntityId != null && job.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<Tender>().HasQueryFilter(
            tender => CurrentGovernmentEntityId != null && tender.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<TenderTranslation>().HasQueryFilter(
            translation => CurrentGovernmentEntityId != null && translation.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<TenderRoleAssignment>().HasQueryFilter(
            assignment => CurrentGovernmentEntityId != null && assignment.GovernmentEntityId == CurrentGovernmentEntityId);
        modelBuilder.Entity<EntitySupplierRegistration>().HasQueryFilter(registration =>
            registration.GovernmentEntityId == CurrentGovernmentEntityId || registration.SupplierId == CurrentSupplierOrganizationId);
    }
}
