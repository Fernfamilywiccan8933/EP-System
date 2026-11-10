using EProcurement.Domain.Jobs;
using EProcurement.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class BackgroundJobConfiguration : IEntityTypeConfiguration<BackgroundJob>
{
    public void Configure(EntityTypeBuilder<BackgroundJob> builder)
    {
        builder.ToTable("BackgroundJobs");
        builder.HasKey(job => job.Id);
        builder.Property(job => job.Status).HasMaxLength(32).IsRequired();
        builder.Property(job => job.JobType).HasMaxLength(128).IsRequired();
        builder.Property(job => job.PayloadJson).HasColumnType("text");
        builder.HasIndex(job => job.GovernmentEntityId);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(job => job.GovernmentEntityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
