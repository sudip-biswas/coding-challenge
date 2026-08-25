using Npgsql;

namespace FanEvents.Api.DAL;

/// <summary>
/// Thin wrapper around NpgsqlConnection.
/// Inject this via constructor injection and call GetConnection() inside
/// a 'using' block so the connection is always returned to the pool.
/// </summary>
public class DatabaseHelper
{
    private readonly string _connectionString;

    public DatabaseHelper(IConfiguration configuration)
    {
        _connectionString = ResolveConnectionString(configuration);
    }

    /// <summary>
    /// A full connection string wins when one is supplied (appsettings, or the
    /// ConnectionStrings__DefaultConnection environment variable); otherwise it
    /// is composed from the POSTGRES_* values in .env. Tests rely on the first
    /// branch to point the app at a throwaway database.
    /// </summary>
    public static string ResolveConnectionString(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = configuration["POSTGRES_HOST"] ?? "localhost",
            Port = int.TryParse(configuration["POSTGRES_PORT"], out var port) ? port : 5432,
            Database = Required(configuration, "POSTGRES_DB"),
            Username = Required(configuration, "POSTGRES_USER"),
            Password = Required(configuration, "POSTGRES_PASSWORD")
        };

        return builder.ConnectionString;
    }

    /// <summary>Opens and returns a ready-to-use NpgsqlConnection.</summary>
    public NpgsqlConnection GetConnection()
    {
        var conn = new NpgsqlConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"'{key}' is not set. Copy .env.example to .env at the repository root, " +
                "or set ConnectionStrings__DefaultConnection.");
}
