using Npgsql;

namespace EProcurement.Infrastructure.Database;

/// <summary>
/// Idempotent creation of <see cref="DatabaseRoleNames.Migrate"/> and <see cref="DatabaseRoleNames.App"/>.
/// Must be executed connected as the database bootstrap owner (Docker <c>POSTGRES_USER</c>).
/// </summary>
public static class DatabaseRoleProvisioner
{
    private static readonly string[] RoleOptionSql =
    [
        "NOSUPERUSER",
        "NOCREATEDB",
        "NOCREATEROLE",
        "NOINHERIT",
        "NOBYPASSRLS",
        "LOGIN",
    ];

    public static async Task ProvisionAsync(
        NpgsqlConnection bootstrapConnection,
        string databaseName,
        string migratePassword,
        string appPassword,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);
        ArgumentException.ThrowIfNullOrWhiteSpace(migratePassword);
        ArgumentException.ThrowIfNullOrWhiteSpace(appPassword);

        await EnsureLoginRoleAsync(
            bootstrapConnection,
            DatabaseRoleNames.Migrate,
            migratePassword,
            cancellationToken).ConfigureAwait(false);

        await EnsureLoginRoleAsync(
            bootstrapConnection,
            DatabaseRoleNames.App,
            appPassword,
            cancellationToken).ConfigureAwait(false);

        await RevokeMutualMembershipAsync(bootstrapConnection, cancellationToken).ConfigureAwait(false);

        var quotedDatabase = await QuoteIdentifierAsync(bootstrapConnection, databaseName, cancellationToken)
            .ConfigureAwait(false);

        await ExecuteNonQueryAsync(
            bootstrapConnection,
            $"""
            GRANT CONNECT ON DATABASE {quotedDatabase} TO {DatabaseRoleNames.Migrate};
            GRANT CONNECT ON DATABASE {quotedDatabase} TO {DatabaseRoleNames.App};
            GRANT USAGE, CREATE ON SCHEMA public TO {DatabaseRoleNames.Migrate};
            REVOKE ALL ON SCHEMA public FROM {DatabaseRoleNames.App};
            GRANT USAGE ON SCHEMA public TO {DatabaseRoleNames.App};
            """,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureLoginRoleAsync(
        NpgsqlConnection connection,
        string roleName,
        string password,
        CancellationToken cancellationToken)
    {
        var exists = await RoleExistsAsync(connection, roleName, cancellationToken).ConfigureAwait(false);
        var options = string.Join(' ', RoleOptionSql);

        var escapedPassword = EscapePasswordLiteral(password);
        var sql = exists
            ? $"ALTER ROLE {QuoteIdent(roleName)} WITH {options} PASSWORD {escapedPassword};"
            : $"CREATE ROLE {QuoteIdent(roleName)} WITH {options} PASSWORD {escapedPassword};";

        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task RevokeMutualMembershipAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await ExecuteNonQueryAsync(
            connection,
            $"""
            REVOKE {DatabaseRoleNames.Migrate} FROM {DatabaseRoleNames.App};
            REVOKE {DatabaseRoleNames.App} FROM {DatabaseRoleNames.Migrate};
            """,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<bool> RoleExistsAsync(
        NpgsqlConnection connection,
        string roleName,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = @roleName;",
            connection);
        command.Parameters.AddWithValue("roleName", roleName);
        var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is not null;
    }

    private static async Task<string> QuoteIdentifierAsync(
        NpgsqlConnection connection,
        string identifier,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT quote_ident(@id);", connection);
        command.Parameters.AddWithValue("id", identifier);
        return (string)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
    }

    private static async Task ExecuteNonQueryAsync(
        NpgsqlConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string QuoteIdent(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string EscapePasswordLiteral(string password) =>
        "'" + password.Replace("'", "''", StringComparison.Ordinal) + "'";
}
