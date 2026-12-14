using EProcurement.Domain.Bids;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class BidConfiguration : IEntityTypeConfiguration<Bid>
{
    public const string OneBidPerSupplierAndTender = "UX_Bids_Supplier_Tender";

    public void Configure(EntityTypeBuilder<Bid> builder)
    {
        builder.HasKey(bid => bid.Id);
        builder.Property(bid => bid.Id).ValueGeneratedNever();
        builder.HasIndex(bid => new { bid.SupplierId, bid.TenderId })
            .IsUnique().HasDatabaseName(OneBidPerSupplierAndTender);
        builder.HasOne<Tender>().WithMany()
            .HasForeignKey(bid => new { bid.GovernmentEntityId, bid.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(bid => bid.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(bid => bid.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
