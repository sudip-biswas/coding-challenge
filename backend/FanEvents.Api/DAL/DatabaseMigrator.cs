using Npgsql;

namespace FanEvents.Api.DAL;

/// <summary>
/// Applies the .sql files in DAL/Migrations in filename order.
/// Each file runs once and is recorded in the schema_migrations table,
/// so calling Run() on every startup is safe.
/// Concurrency-safe: a session-level advisory lock serialises competing
/// migrators, so two API instances booting together cannot apply the same
/// file twice or interleave DDL.
/// </summary>
public class DatabaseMigrator
{
    // Arbitrary but fixed key — every instance of this app must use the same
    // number for the advisory lock to actually serialise them.
    private const long MigrationLockKey = 8_675_309;

    private readonly DatabaseHelper _db;
    private readonly ILogger<DatabaseMigrator> _logger;
    private readonly string _migrationsPath;

    public DatabaseMigrator(DatabaseHelper db, ILogger<DatabaseMigrator> logger)
    {
        _db = db;
        _logger = logger;
        _migrationsPath = Path.Combine(AppContext.BaseDirectory, "DAL", "Migrations");
    }

    public void Run()
    {
        if (!Directory.Exists(_migrationsPath))
        {
            _logger.LogWarning("No migrations directory at {Path} — nothing to apply.", _migrationsPath);
            return;
        }

        var files = Directory.GetFiles(_migrationsPath, "*.sql")
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .ToList();

        using var conn = _db.GetConnection();

        // Blocks until any other migrating instance has finished and committed,
        // so the ledger we read below is never stale.
        AcquireLock(conn);
        try
        {
            EnsureLedger(conn);
            ApplyPending(conn, files);
        }
        finally
        {
            ReleaseLock(conn);
        }
    }

    private void ApplyPending(NpgsqlConnection conn, IEnumerable<string> files)
    {
        var applied = GetApplied(conn);

        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            if (applied.Contains(name))
            {
                _logger.LogDebug("Migration {Name} already applied — skipping.", name);
                continue;
            }

            var sql = File.ReadAllText(file);

            // The migration and its ledger entry commit together, so a failure
            // half way through leaves nothing behind to clean up by hand.
            using var tx = conn.BeginTransaction();
            try
            {
                using (var cmd = new NpgsqlCommand(sql, conn, tx))
                {
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new NpgsqlCommand(
                    "INSERT INTO schema_migrations (filename) VALUES (@filename)", conn, tx))
                {
                    cmd.Parameters.AddWithValue("filename", name);
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
                _logger.LogInformation("Applied migration {Name}.", name);
            }
            catch (Exception ex)
            {
                tx.Rollback();
                throw new InvalidOperationException($"Migration '{name}' failed: {ex.Message}", ex);
            }
        }
    }

    private static void AcquireLock(NpgsqlConnection conn)
    {
        using var cmd = new NpgsqlCommand("SELECT pg_advisory_lock(@key)", conn);
        cmd.Parameters.AddWithValue("key", MigrationLockKey);
        cmd.ExecuteNonQuery();
    }

    private static void ReleaseLock(NpgsqlConnection conn)
    {
        using var cmd = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", conn);
        cmd.Parameters.AddWithValue("key", MigrationLockKey);
        cmd.ExecuteNonQuery();
    }

    private static void EnsureLedger(NpgsqlConnection conn)
    {
        using var cmd = new NpgsqlCommand(
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                filename   VARCHAR(260) PRIMARY KEY,
                applied_at TIMESTAMP NOT NULL DEFAULT NOW()
            );
            """, conn);
        cmd.ExecuteNonQuery();
    }

    private static HashSet<string> GetApplied(NpgsqlConnection conn)
    {
        var applied = new HashSet<string>(StringComparer.Ordinal);
        using var cmd = new NpgsqlCommand("SELECT filename FROM schema_migrations", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            applied.Add(reader.GetString(0));
        }
        return applied;
    }
}
