using EProcurement.Application.Auditing;
using EProcurement.Domain.Auditing;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Auditing;

public sealed class AuditService(ApplicationDbContext db) : IAuditService
{
    public void Stage(AuditEntry entry)
    {
        db.AuditLogs.Add(ToEntity(entry));
    }

    public async Task WriteAuthenticationAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        if (!AuditActionCatalog.TryClassify(entry.Action, out var branch) || branch != AuditActionBranch.Authentication)
        {
            throw new InvalidOperationException("Authentication audit writes only accept authentication actions.");
        }

        if (entry.GovernmentEntityId is not null)
        {
            throw new InvalidOperationException("Authentication audits cannot set a government entity id.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        db.AuditLogs.Add(ToEntity(entry));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static AuditLog ToEntity(AuditEntry entry)
    {
        AuditActionCatalog.EnsureAllowed(entry.Action);
        return AuditLog.Create(
            entry.Action,
            entry.ResourceType,
            entry.ResourceId,
            entry.ActorUserId,
            entry.GovernmentEntityId,
            entry.MetadataJson,
            Truncate(entry.IpAddress, 64),
            Truncate(entry.CorrelationId, 64),
            DateTimeOffset.UtcNow);
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= max)
        {
            return value;
        }

        return value[..max];
    }
}
