using System.Net;
using System.Net.Http.Json;
using FanEvents.Api.Models;

namespace FanEvents.Api.Tests;

/// <summary>GET /api/events/{id}/rsvps/count over real HTTP against a real database.</summary>
[Collection(PostgresCollection.Name)]
public class RsvpCountEndpointTests
{
    private readonly PostgresFixture _fx;

    public RsvpCountEndpointTests(PostgresFixture fx) => _fx = fx;

    private async Task<RsvpCount> GetCountAsync(int eventId)
    {
        var response = await _fx.Client.GetAsync($"/api/events/{eventId}/rsvps/count");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RsvpCount>())!;
    }

    [Fact]
    public async Task Unknown_event_returns_404()
    {
        var response = await _fx.Client.GetAsync("/api/events/9999/rsvps/count");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("9999", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Known_event_with_no_rsvps_returns_zero_not_404()
    {
        await _fx.ResetRsvpsAsync();

        var count = await GetCountAsync(1);

        Assert.Equal(1, count.EventId);
        Assert.Equal(0, count.Count);
    }

    [Fact]
    public async Task Counts_only_the_rsvps_for_the_requested_event()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(1, "Bob", "bob@example.com");
        await _fx.InsertRsvpAsync(2, "Cara", "cara@example.com");

        Assert.Equal(2, (await GetCountAsync(1)).Count);
        Assert.Equal(1, (await GetCountAsync(2)).Count);
        Assert.Equal(0, (await GetCountAsync(3)).Count);
    }

    [Fact]
    public async Task Agrees_with_the_count_reported_by_the_events_list()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");
        await _fx.InsertRsvpAsync(1, "Bob", "bob@example.com");

        var fromList = (await _fx.Client.GetFromJsonAsync<List<EventWithCount>>("/api/events"))!
            .Single(e => e.EventId == 1);

        Assert.Equal(fromList.RsvpCount, (await GetCountAsync(1)).Count);
    }

    [Fact]
    public async Task Reflects_a_newly_created_rsvp()
    {
        await _fx.ResetRsvpsAsync();
        Assert.Equal(0, (await GetCountAsync(1)).Count);

        await _fx.Client.PostAsJsonAsync("/api/rsvp",
            new { eventId = 1, fanName = "Alice", email = "alice@example.com" });

        Assert.Equal(1, (await GetCountAsync(1)).Count);
    }

    [Fact]
    public async Task Response_uses_the_camelCase_shape_the_frontend_expects()
    {
        await _fx.ResetRsvpsAsync();

        var json = await _fx.Client.GetStringAsync("/api/events/1/rsvps/count");

        Assert.Contains("\"eventId\"", json);
        Assert.Contains("\"count\"", json);
    }

    [Fact]
    public async Task A_non_numeric_id_does_not_reach_the_handler()
    {
        var response = await _fx.Client.GetAsync("/api/events/not-a-number/rsvps/count");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_count_route_does_not_shadow_the_rsvp_list_route()
    {
        await _fx.ResetRsvpsAsync();
        await _fx.InsertRsvpAsync(1, "Alice", "alice@example.com");

        var list = await _fx.Client.GetFromJsonAsync<List<Rsvp>>("/api/events/1/rsvps");

        Assert.Single(list!);
    }
}
