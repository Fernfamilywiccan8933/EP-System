using System.Data;
using EProcurement.Application.Tenancy;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EProcurement.Infrastructure.Tenancy;

public sealed class UnitOfWork(ApplicationDbContext db, ITenantContext tenant) : IUnitOfWork
{
    private IDbContextTransaction? _transaction;
    private bool _entityTransaction;
    private bool _supplierTransaction;

    public bool HasActiveTransaction => _transaction is not null;

    public void EnsureEntityTransaction()
    {
        if (!_entityTransaction || _transaction is null)
        {
            throw new InvalidOperationException(
                "Tenant-protected EF operations require an active database transaction.");
        }
    }

    public void EnsureSupplierTransaction()
    {
        if (!_supplierTransaction || _transaction is null)
        {
            throw new InvalidOperationException(
                "Supplier-protected EF operations require an active database transaction.");
        }
    }

    public async Task BeginEntityTransactionAsync(Guid governmentEntityId, CancellationToken cancellationToken = default)
    {
        var tenantValue = TenantGucValue.Format(governmentEntityId);
        await BeginCoreAsync(cancellationToken).ConfigureAwait(false);
        await SetConfigAsync("app.current_tenant", tenantValue, cancellationToken).ConfigureAwait(false);
        tenant.SetEntity(governmentEntityId);
        _entityTransaction = true;
        _supplierTransaction = false;
    }

    public async Task BeginSupplierTransactionAsync(Guid supplierOrganizationId, CancellationToken cancellationToken = default)
    {
        var supplierValue = TenantGucValue.Format(supplierOrganizationId);
        await BeginCoreAsync(cancellationToken).ConfigureAwait(false);
        await SetConfigAsync("app.current_supplier", supplierValue, cancellationToken).ConfigureAwait(false);
        tenant.SetSupplier(supplierOrganizationId);
        _supplierTransaction = true;
        _entityTransaction = false;
    }

    public async Task BeginBootstrapTransactionAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            throw new InvalidOperationException("Bootstrap user id must be a non-empty UUID.");
        }

        await BeginCoreAsync(cancellationToken).ConfigureAwait(false);
        await SetConfigAsync("app.current_user_id", userId.ToString("D"), cancellationToken).ConfigureAwait(false);
        tenant.SetUser(userId);
    }

    public async Task BeginPlatformTransactionAsync(CancellationToken cancellationToken = default)
    {
        await BeginCoreAsync(cancellationToken).ConfigureAwait(false);
        await SetConfigAsync("app.platform_access", "true", cancellationToken).ConfigureAwait(false);
        tenant.Clear();
        tenant.SetPlatformAccess(true);
    }

    public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        BeginCoreAsync(cancellationToken);

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
        _entityTransaction = false;
        _supplierTransaction = false;
        tenant.Clear();
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        await _transaction.DisposeAsync().ConfigureAwait(false);
        _transaction = null;
        _entityTransaction = false;
        _supplierTransaction = false;
        tenant.Clear();
        db.ChangeTracker.Clear();
    }

    private async Task BeginCoreAsync(CancellationToken cancellationToken)
    {
        if (_transaction is not null)
        {
            throw new InvalidOperationException("A database transaction is already active.");
        }

        _transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SetConfigAsync(string name, string value, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = "SELECT set_config(@name, @value, true);";

        var nameParameter = command.CreateParameter();
        nameParameter.ParameterName = "name";
        nameParameter.Value = name;
        command.Parameters.Add(nameParameter);

        var valueParameter = command.CreateParameter();
        valueParameter.ParameterName = "value";
        valueParameter.Value = value;
        command.Parameters.Add(valueParameter);

        await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }
}
