using System.Net;
using System.Net.Http.Json;
using FanEvents.Api.Models;

namespace FanEvents.Api.Tests;

/// <summary>GET /api/events/{id}/rsvps over real HTTP against a real database.</summary>
[Collection(PostgresCollection.Name)]
public class RsvpsEndpointTests
{
    private readonly PostgresFixture _fx;

    public RsvpsEndpointTests(PostgresFixture fx) => _fx = fx;

    private async Task<List<Rsvp>> GetRsvpsAsync(int eventId)
    {
        var response = await _fx.Client.GetAsync($"/api/events/{eventId}/rsvps");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<Rsvp>>())!;
    }

    /// <summary>Inserts with an explicit created_at so ordering is deterministic.</summary>
    private Task InsertAtAsync(int eventId, string fanName, string email, string createdAt) =>
        _fx.ExecuteAsync(
            $"""
             INSERT INTO rsvps (event_id, fan_name, email, created_at)
             VALUES ({eventId}, '{fanName}', '{email}', TIMESTAMP '{createdAt}')
             """);

    [Fact]
    public async Task Unknown_event_returns_404()
    {
        var response = await _fx.Client.GetAsync("/api/events/9999/rsvps");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("9999", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Known_event_with_no_rsvps_returns_an_empty_list_not_404()
    {
        await _fx.ResetRsvpsAsync();

        var rsvps = await GetRsvpsAsync(1);

        Assert.Empty(rsvps);
    }

    [Fact]
    public async Task Returns_only_the_rsvps_for_the_requested_event()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(1, "Bob", "bob@example.com");
        await _fx.InsertRsvpAsync(2, "Cara", "cara@example.com");

        var rsvps = await GetRsvpsAsync(1);

        Assert.Equal(2, rsvps.Count);
        Assert.All(rsvps, r => Assert.Equal(1, r.EventId));
        Assert.Equal(new[] { "Alice", "Bob" }, rsvps.Select(r => r.FanName).Order());
    }

    [Fact]
    public async Task Orders_by_signup_time_newest_first()
    {
        await _fx.ResetRsvpsAsync();
        await InsertAtAsync(1, "Oldest", "oldest@example.com", "2026-01-01 09:00:00");
        await InsertAtAsync(1, "Newest", "newest@example.com", "2026-03-01 09:00:00");
        await InsertAtAsync(1, "Middle", "middle@example.com", "2026-02-01 09:00:00");

        var rsvps = await GetRsvpsAsync(1);

        Assert.Equal(new[] { "Newest", "Middle", "Oldest" }, rsvps.Select(r => r.FanName));
    }

    [Fact]
    public async Task Rsvps_sharing_a_timestamp_fall_back_to_newest_id_first()
    {
        await _fx.ResetRsvpsAsync();
        await InsertAtAsync(1, "First", "first@example.com", "2026-01-01 09:00:00");
        await InsertAtAsync(1, "Second", "second@example.com", "2026-01-01 09:00:00");

        var rsvps = await GetRsvpsAsync(1);

        // Without the rsvp_id tie-break, this order would be arbitrary.
        Assert.Equal(new[] { "Second", "First" }, rsvps.Select(r => r.FanName));
    }

    [Fact]
    public async Task Returns_every_column_of_the_rsvp()
    {
        await _fx.ResetRsvpsAsync();
        await InsertAtAsync(1, "Alice", "alice@example.com", "2026-01-01 09:00:00");

        var rsvp = Assert.Single(await GetRsvpsAsync(1));

        Assert.True(rsvp.RsvpId > 0);
        Assert.Equal(1, rsvp.EventId);
        Assert.Equal("Alice", rsvp.FanName);
        Assert.Equal("alice@example.com", rsvp.Email);
        Assert.Equal(new DateTime(2026, 1, 1, 9, 0, 0), rsvp.CreatedAt);
    }

    [Fact]
    public async Task Response_uses_the_camelCase_shape_the_frontend_expects()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");

        var json = await _fx.Client.GetStringAsync("/api/events/1/rsvps");

        foreach (var field in new[] { "rsvpId", "eventId", "fanName", "email", "createdAt" })
        {
            Assert.Contains($"\"{field}\"", json);
        }
    }

    [Fact]
    public async Task A_non_numeric_id_does_not_reach_the_handler()
    {
        var response = await _fx.Client.GetAsync("/api/events/not-a-number/rsvps");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_the_event_removes_its_rsvps_from_the_response()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.ExecuteAsync(
            """
            INSERT INTO events (event_id, name, event_date, max_capacity)
            VALUES (9003, 'Doomed Event', '2026-12-03 20:00:00', 10)
            """);
        await _fx.InsertRsvpAsync(9003, "Alice", "alice@example.com");
        Assert.Single(await GetRsvpsAsync(9003));

        await _fx.ExecuteAsync("DELETE FROM events WHERE event_id = 9003");

        var response = await _fx.Client.GetAsync("/api/events/9003/rsvps");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
