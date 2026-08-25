using FanEvents.Api.DAL;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace FanEvents.Api.Tests;

[Collection(PostgresCollection.Name)]
public class DatabaseMigratorTests
{
    private readonly PostgresFixture _fx;

    public DatabaseMigratorTests(PostgresFixture fx) => _fx = fx;

    private DatabaseMigrator NewMigrator()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _fx.ConnectionString
            })
            .Build();

        return new DatabaseMigrator(new DatabaseHelper(config), NullLogger<DatabaseMigrator>.Instance);
    }

    [Fact]
    public async Task Startup_applies_001_and_creates_the_rsvps_table()
    {
        var exists = await _fx.ScalarAsync<bool>(
            "SELECT to_regclass('public.rsvps') IS NOT NULL");

        Assert.True(exists);
    }

    [Fact]
    public async Task Applied_migrations_are_recorded_in_the_ledger()
    {
        var count = await _fx.ScalarAsync<long>(
            "SELECT COUNT(*) FROM schema_migrations WHERE filename = '001.sql'");

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Rerunning_skips_applied_files_and_preserves_data()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");

        NewMigrator().Run();

        var ledgerRows = await _fx.ScalarAsync<long>(
            "SELECT COUNT(*) FROM schema_migrations WHERE filename = '001.sql'");
        var rsvps = await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps");

        Assert.Equal(1, ledgerRows);
        Assert.Equal(1, rsvps);
    }

    [Fact]
    public async Task Concurrent_migrators_do_not_apply_the_same_file_twice()
    {
        // Rewind to a pre-migration state so the racing migrators have real work.
        await _fx.ExecuteAsync("DROP TABLE IF EXISTS rsvps");
        await _fx.ExecuteAsync("DELETE FROM schema_migrations");

        // Without the advisory lock these all read an empty ledger and collide
        // on the ledger primary key.
        var racers = Enumerable.Range(0, 4)
            .Select(_ => Task.Run(() => NewMigrator().Run()))
            .ToArray();

        var race = Record.ExceptionAsync(() => Task.WhenAll(racers));
        Assert.Null(await race);

        var ledgerRows = await _fx.ScalarAsync<long>(
            "SELECT COUNT(*) FROM schema_migrations WHERE filename = '001.sql'");
        var indexes = await _fx.ScalarAsync<long>(
            "SELECT COUNT(*) FROM pg_indexes WHERE indexname = 'ux_rsvps_event_email'");

        Assert.Equal(1, ledgerRows);
        Assert.Equal(1, indexes);
    }

    [Fact]
    public async Task Migrations_run_in_filename_order()
    {
        // 901 depends on the table 900 creates, so a wrong order fails loudly.
        var dir = Path.Combine(AppContext.BaseDirectory, "DAL", "Migrations");
        var first = Path.Combine(dir, "900_order_probe.sql");
        var second = Path.Combine(dir, "901_order_probe.sql");

        await File.WriteAllTextAsync(first,
            "CREATE TABLE order_probe (step SERIAL PRIMARY KEY, label TEXT NOT NULL);" +
            "INSERT INTO order_probe (label) VALUES ('first');");
        await File.WriteAllTextAsync(second,
            "INSERT INTO order_probe (label) VALUES ('second');");

        try
        {
            NewMigrator().Run();

            var labels = new List<string>();
            await using var conn = await _fx.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(
                "SELECT label FROM order_probe ORDER BY step", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                labels.Add(reader.GetString(0));
            }

            Assert.Equal(new[] { "first", "second" }, labels);
        }
        finally
        {
            File.Delete(first);
            File.Delete(second);
            await _fx.ExecuteAsync("DROP TABLE IF EXISTS order_probe");
            await _fx.ExecuteAsync(
                "DELETE FROM schema_migrations WHERE filename LIKE '9%_order_probe.sql'");
        }
    }

    // ─── 002: demo data ────────────────────────────────────────────────────

    /// <summary>Rewinds 002 so it runs again against the current database.</summary>
    private async Task ReapplySeedAsync()
    {
        await _fx.ExecuteAsync("DELETE FROM schema_migrations WHERE filename = '002.sql'");
        NewMigrator().Run();
    }

    [Fact]
    public async Task Seed_migration_fills_an_empty_rsvps_table()
    {
        await _fx.ResetRsvpsAsync();

        await ReapplySeedAsync();

        Assert.Equal(5, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps WHERE event_id = 1"));
        Assert.Equal(47, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps WHERE event_id = 2"));
        // Capacity 20 — the demo data deliberately sells this one out.
        Assert.Equal(20, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps WHERE event_id = 3"));
    }

    [Fact]
    public async Task Seed_migration_does_not_duplicate_the_events_from_seed_sql()
    {
        await ReapplySeedAsync();

        Assert.Equal(3, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM events"));
    }

    [Fact]
    public async Task Seed_migration_can_run_twice_without_conflicting()
    {
        await _fx.ResetRsvpsAsync();
        await ReapplySeedAsync();

        // Second pass must be a silent no-op, not a unique-violation.
        await ReapplySeedAsync();

        Assert.Equal(72, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps"));
        Assert.Equal(3, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM events"));
    }

    [Fact]
    public async Task Seed_migration_leaves_the_event_id_sequence_usable()
    {
        await ReapplySeedAsync();

        try
        {
            // Inserting explicit ids does not advance a SERIAL sequence, so
            // without the setval in 002 this collides with event_id 1.
            await _fx.ExecuteAsync(
                """
                INSERT INTO events (name, event_date, max_capacity)
                VALUES ('Sequence Probe', '2026-12-04 20:00:00', 10)
                """);

            var maxId = await _fx.ScalarAsync<int>("SELECT MAX(event_id) FROM events");
            Assert.True(maxId > 3);
        }
        finally
        {
            await _fx.ExecuteAsync("DELETE FROM events WHERE name = 'Sequence Probe'");
        }
    }

    [Fact]
    public async Task A_failing_migration_rolls_back_and_names_the_file()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "DAL", "Migrations");
        var bad = Path.Combine(dir, "950_broken_probe.sql");

        await File.WriteAllTextAsync(bad,
            "CREATE TABLE broken_probe (id INT);" +
            "THIS IS NOT VALID SQL;");

        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => NewMigrator().Run());
            Assert.Contains("950_broken_probe.sql", ex.Message);

            // The CREATE TABLE that ran before the syntax error must be gone,
            // and the file must not be recorded as applied.
            var leftover = await _fx.ScalarAsync<bool>(
                "SELECT to_regclass('public.broken_probe') IS NOT NULL");
            var recorded = await _fx.ScalarAsync<long>(
                "SELECT COUNT(*) FROM schema_migrations WHERE filename = '950_broken_probe.sql'");

            Assert.False(leftover);
            Assert.Equal(0, recorded);
        }
        finally
        {
            File.Delete(bad);
        }
    }
}
