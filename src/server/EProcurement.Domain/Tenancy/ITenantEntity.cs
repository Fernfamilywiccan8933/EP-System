namespace EProcurement.Domain.Tenancy;

/// <summary>
/// Marker for rows owned by one government entity. EF global filters and PostgreSQL RLS both key off <see cref="GovernmentEntityId"/>.
/// </summary>
public interface ITenantEntity
{
    Guid GovernmentEntityId { get; }
}
