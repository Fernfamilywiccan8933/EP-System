using EProcurement.Domain.Auditing;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EProcurement.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(log => log.Id);
        builder.Property(log => log.Action).HasMaxLength(128).IsRequired();
        builder.Property(log => log.ResourceType).HasMaxLength(128).IsRequired();
        builder.Property(log => log.ResourceId).HasMaxLength(128);
        builder.Property(log => log.MetadataJson).HasColumnType("text");
        builder.Property(log => log.IpAddress).HasMaxLength(64);
        builder.Property(log => log.CorrelationId).HasMaxLength(64);
        builder.HasIndex(log => log.OccurredAtUtc);
        builder.HasIndex(log => log.ActorUserId);
        builder.HasIndex(log => log.GovernmentEntityId);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(log => log.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<GovernmentEntity>()
            .WithMany()
            .HasForeignKey(log => log.GovernmentEntityId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
