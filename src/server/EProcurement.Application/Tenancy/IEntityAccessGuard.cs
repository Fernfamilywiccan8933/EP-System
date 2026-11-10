namespace EProcurement.Application.Tenancy;

public interface IEntityAccessGuard
{
    Task<bool> CanAccessAsync(Guid userId, Guid governmentEntityId, CancellationToken cancellationToken = default);
}
