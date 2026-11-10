namespace EProcurement.Domain.Suppliers;

/// <summary>
/// Global supplier organization. Registration APIs are deferred (Q-S4).
/// </summary>
public sealed class Supplier
{
    public Guid Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string LegalName { get; set; } = string.Empty;

    public string? LegalNameAr { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}
