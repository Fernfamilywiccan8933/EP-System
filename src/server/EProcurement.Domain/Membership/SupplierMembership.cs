namespace EProcurement.Domain.Membership;

/// <summary>
/// Global supplier membership. Phase 1 keeps this table without tenant RLS and filters <c>UserId</c> in the application.
/// </summary>
public sealed class SupplierMembership
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SupplierId { get; set; }

    public MembershipStatus Status { get; set; }

    public bool CanManageUsers { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}
