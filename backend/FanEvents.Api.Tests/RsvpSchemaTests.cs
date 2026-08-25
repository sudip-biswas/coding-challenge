using Npgsql;

namespace FanEvents.Api.Tests;

/// <summary>Constraints from 001.sql, exercised against the real database.</summary>
[Collection(PostgresCollection.Name)]
public class RsvpSchemaTests
{
    private readonly PostgresFixture _fx;

    public RsvpSchemaTests(PostgresFixture fx) => _fx = fx;

    [Fact]
    public async Task Created_at_defaults_to_now()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");

        var age = await _fx.ScalarAsync<double>(
            "SELECT EXTRACT(EPOCH FROM (NOW() - created_at)) FROM rsvps");

        Assert.InRange(age, -5, 60);
    }

    [Fact]
    public async Task Same_email_cannot_rsvp_twice_to_one_event()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");

        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => _fx.InsertRsvpAsync(1, "Alice Again", "alice@example.com"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, ex.SqlState);
        Assert.Equal("ux_rsvps_event_email", ex.ConstraintName);
    }

    [Fact]
    public async Task Same_email_can_rsvp_to_different_events()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(2, "Alice", "alice@example.com");

        var count = await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps");

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Duplicate_email_in_different_case_is_allowed_by_design()
    {
        // Documents a deliberate choice: the index is on the raw email, so
        // Alice@ and alice@ are two fans. Switch to lower(email) in 001.sql
        // (and update this test) if that is not what you want.
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(1, "Alice", "ALICE@example.com");

        var count = await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps");

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Rsvp_for_an_unknown_event_is_rejected()
    {
        await _fx.ResetRsvpsAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => _fx.InsertRsvpAsync(9999, "Nobody", "nobody@example.com"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ex.SqlState);
    }

    [Fact]
    public async Task Deleting_an_event_cascades_to_its_rsvps()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.ExecuteAsync(
            """
            INSERT INTO events (event_id, name, event_date, max_capacity)
            VALUES (9001, 'Cascade Probe', '2026-12-01 20:00:00', 10)
            """);
        await _fx.InsertRsvpAsync(9001, "Alice", "alice@example.com");

        await _fx.ExecuteAsync("DELETE FROM events WHERE event_id = 9001");

        var orphans = await _fx.ScalarAsync<long>(
            "SELECT COUNT(*) FROM rsvps WHERE event_id = 9001");

        Assert.Equal(0, orphans);
    }

    [Theory]
    [InlineData("fan_name")]
    [InlineData("email")]
    public async Task Required_columns_reject_null(string column)
    {
        await _fx.ResetRsvpsAsync();

        var fanName = column == "fan_name" ? "NULL" : "'Alice'";
        var email = column == "email" ? "NULL" : "'alice@example.com'";

        var ex = await Assert.ThrowsAsync<PostgresException>(() => _fx.ExecuteAsync(
            $"INSERT INTO rsvps (event_id, fan_name, email) VALUES (1, {fanName}, {email})"));

        Assert.Equal(PostgresErrorCodes.NotNullViolation, ex.SqlState);
    }
}
