namespace EProcurement.Application.Tenancy;

public interface IUnitOfWork
{
    bool HasActiveTransaction { get; }

    void EnsureEntityTransaction();

    void EnsureSupplierTransaction();

    Task BeginEntityTransactionAsync(Guid governmentEntityId, CancellationToken cancellationToken = default);

    Task BeginSupplierTransactionAsync(Guid supplierOrganizationId, CancellationToken cancellationToken = default);

    Task BeginBootstrapTransactionAsync(Guid userId, CancellationToken cancellationToken = default);

    Task BeginPlatformTransactionAsync(CancellationToken cancellationToken = default);

    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
