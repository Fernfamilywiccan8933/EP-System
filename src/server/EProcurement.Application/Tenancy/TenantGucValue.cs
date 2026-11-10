namespace EProcurement.Application.Tenancy;

/// <summary>
/// Validates tenant identifiers before they are passed to <c>set_config</c>.
/// A malformed UUID can make PostgreSQL raise a cast error instead of failing closed.
/// </summary>
public static class TenantGucValue
{
    public static string Format(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new InvalidOperationException("Tenant context must be a non-empty UUID.");
        }

        return id.ToString("D");
    }

    public static Guid ParseRequired(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Guid.TryParse(value, out var id) || id == Guid.Empty)
        {
            throw new InvalidOperationException("Tenant context must be a UUID before it is sent to PostgreSQL.");
        }

        return id;
    }
}
