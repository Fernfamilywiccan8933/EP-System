using EProcurement.Domain.Bids;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class BidDocumentConfiguration : IEntityTypeConfiguration<BidDocument>
{
    public void Configure(EntityTypeBuilder<BidDocument> builder)
    {
        builder.ToTable("BidDocuments", table =>
        {
            table.HasCheckConstraint("CK_BidDocuments_Envelope", "\"Envelope\" IN ('Technical', 'Financial')");
            table.HasCheckConstraint("CK_BidDocuments_ContentLength", "octet_length(\"EncryptedContent\") BETWEEN 33 AND 5242908");
        });
        builder.HasKey(document => document.Id);
        builder.Property(document => document.Id).ValueGeneratedNever();
        builder.Property(document => document.Envelope).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(document => new { document.SupplierId, document.TenderId, document.Envelope }).IsUnique();
        builder.HasOne<Tender>().WithMany()
            .HasForeignKey(document => new { document.GovernmentEntityId, document.TenderId })
            .HasPrincipalKey(tender => new { tender.GovernmentEntityId, tender.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Supplier>().WithMany().HasForeignKey(document => document.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}
