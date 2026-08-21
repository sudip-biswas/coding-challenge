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
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    /// <summary>Opens and returns a ready-to-use NpgsqlConnection.</summary>
    public NpgsqlConnection GetConnection()
    {
        var conn = new NpgsqlConnection(_connectionString);
        conn.Open();
        return conn;
    }
}
