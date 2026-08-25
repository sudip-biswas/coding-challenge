using FanEvents.Api.DAL;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace FanEvents.Api.Tests;

/// <summary>
/// Builds a throwaway 'fan_events_test' database from the same seed.sql the
/// Docker container uses, then boots the real API against it — so the startup
/// DatabaseMigrator runs exactly as it does in production.
/// The dev database (fan_events) is never touched.
/// </summary>
public class PostgresFixture : IAsyncLifetime
{
    private const string TestDatabaseName = "fan_events_test";

    // Credentials come from the same .env the app and Docker use — never
    // hard-coded here, so changing the password in one place is enough.
    private static readonly string AdminConnectionString = ConnectionStringFor("postgres");

    public string ConnectionString { get; } = ConnectionStringFor(TestDatabaseName);
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;

    private static string ConnectionStringFor(string database)
    {
        EnvFile.Load();

        var config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        var builder = new NpgsqlConnectionStringBuilder(DatabaseHelper.ResolveConnectionString(config))
        {
            Database = database
        };

        return builder.ConnectionString;
    }

    public async Task InitializeAsync()
    {
        await using (var admin = new NpgsqlConnection(AdminConnectionString))
        {
            await admin.OpenAsync();
            // FORCE drops any leftover sessions from a previous run (Postgres 13+).
            await ExecuteAsync(admin, $"DROP DATABASE IF EXISTS {TestDatabaseName} WITH (FORCE)");
            await ExecuteAsync(admin, $"CREATE DATABASE {TestDatabaseName}");
        }

        var seed = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "seed.sql"));
        await using (var conn = await OpenAsync())
        {
            await ExecuteAsync(conn, seed);
        }

        Factory = new ApiFactory(ConnectionString);
        // Creating the client starts the host, which is what runs the migrator.
        Client = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
        NpgsqlConnection.ClearAllPools();
    }

    public async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>Wipes RSVPs so each test starts from the seeded events only.</summary>
    public async Task ResetRsvpsAsync()
    {
        await using var conn = await OpenAsync();
        await ExecuteAsync(conn, "TRUNCATE rsvps RESTART IDENTITY");
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var conn = await OpenAsync();
        await ExecuteAsync(conn, sql);
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var conn = await OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        var result = await cmd.ExecuteScalarAsync();
        // Convert rather than cast: Postgres hands back numeric/bigint where the
        // test may want decimal/int, and an InvalidCastException here would look
        // like a product bug instead of a test-helper detail.
        return result is null or DBNull ? default : (T)Convert.ChangeType(result, typeof(T));
    }

    public async Task InsertRsvpAsync(int eventId, string fanName, string email)
    {
        await using var conn = await OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "INSERT INTO rsvps (event_id, fan_name, email) VALUES (@e, @n, @m)", conn);
        cmd.Parameters.AddWithValue("e", eventId);
        cmd.Parameters.AddWithValue("n", fanName);
        cmd.Parameters.AddWithValue("m", email);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteAsync(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private sealed class ApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;

        public ApiFactory(string connectionString) => _connectionString = connectionString;

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
    }
}

/// <summary>
/// One database + one booted API shared by every test class in this collection.
/// xUnit runs a collection's tests sequentially, so tests can safely reset rows.
/// </summary>
[CollectionDefinition(Name)]
public class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
