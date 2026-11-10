namespace EProcurement.Application.Auditing;

public interface IAuditService
{
    /// <summary>
    /// Adds an audit row to the current unit of work. The caller commits.
    /// </summary>
    void Stage(AuditEntry entry);

    /// <summary>
    /// Writes an authentication audit in its own transaction (no tenant GUC, no platform flag).
    /// </summary>
    Task WriteAuthenticationAsync(AuditEntry entry, CancellationToken cancellationToken = default);
}
