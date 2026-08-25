using System.Net;
using System.Net.Http.Json;
using FanEvents.Api.Models;

namespace FanEvents.Api.Tests;

/// <summary>GET /api/events, exercised over real HTTP against a real database.</summary>
[Collection(PostgresCollection.Name)]
public class EventsEndpointTests
{
    private readonly PostgresFixture _fx;

    public EventsEndpointTests(PostgresFixture fx) => _fx = fx;

    private async Task<List<EventWithCount>> GetEventsAsync()
    {
        var response = await _fx.Client.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<EventWithCount>>())!;
    }

    [Fact]
    public async Task Returns_every_seeded_event()
    {
        await _fx.ResetRsvpsAsync();

        var events = await GetEventsAsync();

        Assert.Equal(3, events.Count);
        Assert.Contains(events, e => e.Name == "Summer Soundwave Festival");
        Assert.Contains(events, e => e.Name == "Acoustic Night at The Venue");
        Assert.Contains(events, e => e.Name == "Meet & Greet — VIP Experience");
    }

    [Fact]
    public async Task Orders_by_event_date_soonest_first()
    {
        await _fx.ResetRsvpsAsync();

        var events = await GetEventsAsync();

        Assert.Equal(events.OrderBy(e => e.EventDate).Select(e => e.EventId), events.Select(e => e.EventId));
    }

    [Fact]
    public async Task Events_with_no_rsvps_are_still_returned_with_a_zero_count()
    {
        await _fx.ResetRsvpsAsync();

        var events = await GetEventsAsync();

        // This is the LEFT JOIN doing its job — an INNER JOIN would drop these.
        Assert.All(events, e => Assert.Equal(0, e.RsvpCount));
        Assert.All(events, e => Assert.Equal(e.MaxCapacity, e.SpotsRemaining));
    }

    [Fact]
    public async Task Counts_only_the_rsvps_belonging_to_each_event()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(1, "Bob", "bob@example.com");
        await _fx.InsertRsvpAsync(2, "Cara", "cara@example.com");

        var events = await GetEventsAsync();

        Assert.Equal(2, events.Single(e => e.EventId == 1).RsvpCount);
        Assert.Equal(1, events.Single(e => e.EventId == 2).RsvpCount);
        Assert.Equal(0, events.Single(e => e.EventId == 3).RsvpCount);
    }

    [Fact]
    public async Task Spots_remaining_is_capacity_minus_rsvps()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(3, "Alice", "alice@example.com");

        var meetAndGreet = (await GetEventsAsync()).Single(e => e.EventId == 3);

        Assert.Equal(meetAndGreet.MaxCapacity - 1, meetAndGreet.SpotsRemaining);
    }

    [Fact]
    public async Task Spots_remaining_never_goes_negative_when_a_event_is_over_subscribed()
    {
        await _fx.ResetRsvpsAsync();
        var capacity = await _fx.ScalarAsync<int>("SELECT max_capacity FROM events WHERE event_id = 3");

        for (var i = 0; i < capacity + 2; i++)
        {
            await _fx.InsertRsvpAsync(3, $"Fan {i}", $"fan{i}@example.com");
        }

        var meetAndGreet = (await GetEventsAsync()).Single(e => e.EventId == 3);

        Assert.Equal(capacity + 2, meetAndGreet.RsvpCount);
        Assert.Equal(0, meetAndGreet.SpotsRemaining);
    }

    [Fact]
    public async Task Response_uses_the_camelCase_shape_the_frontend_expects()
    {
        await _fx.ResetRsvpsAsync();

        var json = await _fx.Client.GetStringAsync("/api/events");

        foreach (var field in new[]
                 {
                     "eventId", "name", "description", "eventDate",
                     "maxCapacity", "rsvpCount", "spotsRemaining"
                 })
        {
            Assert.Contains($"\"{field}\"", json);
        }
    }

    [Fact]
    public async Task Nullable_description_survives_the_round_trip()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.ExecuteAsync(
            """
            INSERT INTO events (event_id, name, description, event_date, max_capacity)
            VALUES (9002, 'No Description Probe', NULL, '2026-12-02 20:00:00', 10)
            """);

        try
        {
            var probe = (await GetEventsAsync()).Single(e => e.EventId == 9002);
            Assert.Null(probe.Description);
        }
        finally
        {
            await _fx.ExecuteAsync("DELETE FROM events WHERE event_id = 9002");
        }
    }
}
