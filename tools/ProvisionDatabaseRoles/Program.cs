using EProcurement.Infrastructure.Database;
using Npgsql;

static string RequireEnvironmentVariable(string name)
{
    var value = Environment.GetEnvironmentVariable(name);
    if (string.IsNullOrWhiteSpace(value))
    {
        Console.Error.WriteLine($"Missing required environment variable: {name}");
        Environment.Exit(2);
    }

    return value;
}

var bootstrapUser = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "eprocurement";
var bootstrapPassword = RequireEnvironmentVariable("POSTGRES_PASSWORD");
var database = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? "eprocurement";
var host = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "127.0.0.1";
var portText = Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5434";
if (!int.TryParse(portText, out var port))
{
    Console.Error.WriteLine("POSTGRES_PORT must be an integer.");
    Environment.Exit(2);
}

var migratePassword = RequireEnvironmentVariable("POSTGRES_MIGRATE_PASSWORD");
var appPassword = RequireEnvironmentVariable("POSTGRES_APP_PASSWORD");

var bootstrapConnectionString = new NpgsqlConnectionStringBuilder
{
    Host = host,
    Port = port,
    Database = database,
    Username = bootstrapUser,
    Password = bootstrapPassword,
}.ConnectionString;

await using var connection = new NpgsqlConnection(bootstrapConnectionString);
await connection.OpenAsync().ConfigureAwait(false);
await DatabaseRoleProvisioner.ProvisionAsync(
    connection,
    database,
    migratePassword,
    appPassword).ConfigureAwait(false);

Console.WriteLine("Database roles provisioned successfully.");
