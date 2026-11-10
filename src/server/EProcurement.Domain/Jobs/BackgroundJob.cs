using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Jobs;

/// <summary>
/// Tenant-owned job row. Phase 1 stores the table only: no worker, queue, or enqueue API.
/// </summary>
public sealed class BackgroundJob : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid GovernmentEntityId { get; set; }

    public string Status { get; set; } = string.Empty;

    public string JobType { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public string? PayloadJson { get; set; }
}
