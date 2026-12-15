using EProcurement.Domain.Bids;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class TechnicalOpeningConfiguration : IEntityTypeConfiguration<TechnicalOpening>
{
    public void Configure(EntityTypeBuilder<TechnicalOpening> builder)
    {
        builder.HasKey(opening => new { opening.GovernmentEntityId, opening.TenderId });
        builder.HasOne<Tender>().WithMany()
            .HasForeignKey(opening => new { opening.GovernmentEntityId, opening.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(opening => opening.OpenedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TenderCommitteeMemberConfiguration : IEntityTypeConfiguration<TenderCommitteeMember>
{
    public void Configure(EntityTypeBuilder<TenderCommitteeMember> builder)
    {
        builder.HasKey(member => new { member.GovernmentEntityId, member.TenderId, member.EntityMembershipId });
        builder.HasOne<Tender>().WithMany()
            .HasForeignKey(member => new { member.GovernmentEntityId, member.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EntityMembership>().WithMany()
            .HasForeignKey(member => new { member.GovernmentEntityId, member.EntityMembershipId })
            .HasPrincipalKey(member => new { member.GovernmentEntityId, member.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
