namespace EProcurement.Application.Auditing;

public enum AuditActionBranch
{
    Authentication = 1,
    Entity = 2,
    Platform = 3,
    Supplier = 4,
}

public static class AuditActionCatalog
{
    private static readonly HashSet<string> Authentication = new(AuditActions.Authentication, StringComparer.Ordinal);
    private static readonly HashSet<string> Entity = new(AuditActions.EntityMutations, StringComparer.Ordinal);
    private static readonly HashSet<string> Platform = new(AuditActions.PlatformMutations, StringComparer.Ordinal);
    private static readonly HashSet<string> Supplier = new(AuditActions.SupplierMutations, StringComparer.Ordinal);

    public static bool TryClassify(string? action, out AuditActionBranch branch)
    {
        if (action is not null && Authentication.Contains(action))
        {
            branch = AuditActionBranch.Authentication;
            return true;
        }

        if (action is not null && Entity.Contains(action))
        {
            branch = AuditActionBranch.Entity;
            return true;
        }

        if (action is not null && Platform.Contains(action))
        {
            branch = AuditActionBranch.Platform;
            return true;
        }

        if (action is not null && Supplier.Contains(action))
        {
            branch = AuditActionBranch.Supplier;
            return true;
        }

        branch = default;
        return false;
    }

    public static void EnsureAllowed(string action)
    {
        if (!TryClassify(action, out _))
        {
            throw new InvalidOperationException($"Audit action '{action}' is not on the RLS allowlist.");
        }
    }
}
