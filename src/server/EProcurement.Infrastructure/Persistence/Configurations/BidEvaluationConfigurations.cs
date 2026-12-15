using EProcurement.Domain.Bids;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class TechnicalBidEvaluationConfiguration : IEntityTypeConfiguration<TechnicalBidEvaluation>
{
    public void Configure(EntityTypeBuilder<TechnicalBidEvaluation> builder)
    {
        builder.ToTable("TechnicalBidEvaluations", table => table.HasCheckConstraint("CK_TechnicalBidEvaluations_Quality",
            """("Passed" AND "QualityScore" IS NOT NULL AND "QualityScore" BETWEEN 0 AND 100) OR (NOT "Passed" AND "QualityScore" IS NULL)"""));
        builder.HasKey(evaluation => new { evaluation.GovernmentEntityId, evaluation.TenderId, evaluation.BidId });
        builder.HasOne<Bid>().WithMany()
            .HasForeignKey(evaluation => new { evaluation.GovernmentEntityId, evaluation.TenderId, evaluation.BidId })
            .HasPrincipalKey(bid => new { bid.GovernmentEntityId, bid.TenderId, bid.Id }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(evaluation => evaluation.ReviewerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(evaluation => evaluation.Notes).HasMaxLength(2000);
        builder.Property(evaluation => evaluation.QualityScore).HasPrecision(5, 2);
    }
}

public sealed class FinancialBidEvaluationConfiguration : IEntityTypeConfiguration<FinancialBidEvaluation>
{
    public void Configure(EntityTypeBuilder<FinancialBidEvaluation> builder)
    {
        builder.ToTable("FinancialBidEvaluations", table => table.HasCheckConstraint("CK_FinancialBidEvaluations_Price", "\"Price\" > 0"));
        builder.HasKey(evaluation => new { evaluation.GovernmentEntityId, evaluation.TenderId, evaluation.BidId });
        builder.HasOne<TechnicalBidEvaluation>().WithMany()
            .HasForeignKey(evaluation => new { evaluation.GovernmentEntityId, evaluation.TenderId, evaluation.BidId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(evaluation => evaluation.ReviewerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(evaluation => evaluation.Notes).HasMaxLength(2000);
        builder.Property(evaluation => evaluation.Price).HasPrecision(18, 2);
    }
}

public sealed class FinancialOpeningConfiguration : IEntityTypeConfiguration<FinancialOpening>
{
    public void Configure(EntityTypeBuilder<FinancialOpening> builder)
    {
        builder.ToTable("FinancialOpenings", table => table.HasCheckConstraint("CK_FinancialOpenings_Currency", "\"Currency\" ~ '^[A-Z]{3}$'"));
        builder.HasKey(opening => new { opening.GovernmentEntityId, opening.TenderId });
        builder.HasOne<TechnicalOpening>().WithMany().HasForeignKey(opening => new { opening.GovernmentEntityId, opening.TenderId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(opening => opening.OpenedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(opening => opening.Currency).HasMaxLength(3);
    }
}
