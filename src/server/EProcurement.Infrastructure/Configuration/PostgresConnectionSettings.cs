using EProcurement.Infrastructure.Database;

namespace EProcurement.Infrastructure.Configuration;

/// <summary>
/// PostgreSQL connection parameters shared by migrate and runtime roles.
/// </summary>
public sealed class PostgresConnectionSettings
{
    public const string SectionName = "Postgres";

    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 5434;

    public string Database { get; set; } = "eprocurement";

    /// <summary>Bootstrap admin user (Docker <c>POSTGRES_USER</c> only — not used at API runtime).</summary>
    public string BootstrapUser { get; set; } = "eprocurement";

    public string MigrateUser { get; set; } = DatabaseRoleNames.Migrate;

    public string AppUser { get; set; } = DatabaseRoleNames.App;

    public string BuildConnectionString(string username, string password) =>
        new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = Host,
            Port = Port,
            Database = Database,
            Username = username,
            Password = password,
        }.ConnectionString;
}
