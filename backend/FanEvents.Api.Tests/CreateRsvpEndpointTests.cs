using System.Net;
using System.Net.Http.Json;
using System.Text;
using FanEvents.Api.Models;

namespace FanEvents.Api.Tests;

/// <summary>POST /api/rsvp over real HTTP against a real database.</summary>
[Collection(PostgresCollection.Name)]
public class CreateRsvpEndpointTests
{
    private const int MeetAndGreetId = 3; // capacity 20 — the smallest seeded event

    private readonly PostgresFixture _fx;

    public CreateRsvpEndpointTests(PostgresFixture fx) => _fx = fx;

    private Task<HttpResponseMessage> PostAsync(object body) =>
        _fx.Client.PostAsJsonAsync("/api/rsvp", body);

    private Task<HttpResponseMessage> PostRawAsync(string json) =>
        _fx.Client.PostAsync("/api/rsvp", new StringContent(json, Encoding.UTF8, "application/json"));

    // ─── Happy path ────────────────────────────────────────────────────────

    [Fact]
    public async Task Valid_rsvp_returns_201_with_the_created_row()
    {
        await _fx.ResetRsvpsAsync();

        var response = await PostAsync(new { eventId = 1, fanName = "Alice", email = "alice@example.com" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<Rsvp>();
        Assert.NotNull(created);
        Assert.True(created!.RsvpId > 0);
        Assert.Equal(1, created.EventId);
        Assert.Equal("Alice", created.FanName);
        Assert.Equal("alice@example.com", created.Email);
        Assert.NotEqual(default, created.CreatedAt);
    }

    [Fact]
    public async Task Valid_rsvp_is_persisted_and_visible_from_the_list_endpoint()
    {
        await _fx.ResetRsvpsAsync();

        await PostAsync(new { eventId = 1, fanName = "Alice", email = "alice@example.com" });

        var rows = await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps WHERE event_id = 1");
        var listed = await _fx.Client.GetFromJsonAsync<List<Rsvp>>("/api/events/1/rsvps");

        Assert.Equal(1, rows);
        Assert.Equal("Alice", Assert.Single(listed!).FanName);
    }

    [Fact]
    public async Task Location_header_points_at_the_event_rsvp_list()
    {
        await _fx.ResetRsvpsAsync();

        var response = await PostAsync(new { eventId = 2, fanName = "Alice", email = "alice@example.com" });

        Assert.Equal("/api/events/2/rsvps", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Surrounding_whitespace_is_trimmed()
    {
        await _fx.ResetRsvpsAsync();

        var response = await PostAsync(new { eventId = 1, fanName = "  Alice  ", email = " alice@example.com " });
        var created = await response.Content.ReadFromJsonAsync<Rsvp>();

        Assert.Equal("Alice", created!.FanName);
        Assert.Equal("alice@example.com", created.Email);
    }

    [Fact]
    public async Task The_last_spot_can_be_taken()
    {
        await _fx.ResetRsvpsAsync();
        await FillAsync(MeetAndGreetId, 19);

        var response = await PostAsync(new { eventId = MeetAndGreetId, fanName = "Last", email = "last@example.com" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ─── 400 — missing or invalid input ────────────────────────────────────

    [Theory]
    [InlineData(@"{}")]
    [InlineData(@"{""fanName"":""Alice"",""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":null,""fanName"":""Alice"",""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":0,""fanName"":""Alice"",""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":-1,""fanName"":""Alice"",""email"":""alice@example.com""}")]
    public async Task Missing_or_invalid_eventId_returns_400(string json)
    {
        var response = await PostRawAsync(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(@"{""eventId"":1,""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":1,""fanName"":null,""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":1,""fanName"":"""",""email"":""alice@example.com""}")]
    [InlineData(@"{""eventId"":1,""fanName"":""   "",""email"":""alice@example.com""}")]
    public async Task Missing_or_blank_fanName_returns_400(string json)
    {
        var response = await PostRawAsync(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("alice@")]
    [InlineData("@example.com")]
    [InlineData("alice@localhost")]
    [InlineData("alice example@test.com")]
    [InlineData("Alice <alice@example.com>")]
    public async Task Missing_or_invalid_email_returns_400(string? email)
    {
        var response = await PostAsync(new { eventId = 1, fanName = "Alice", email });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Over_long_values_return_400_rather_than_a_database_error()
    {
        var longName = await PostAsync(new
        {
            eventId = 1,
            fanName = new string('a', 201),
            email = "alice@example.com"
        });
        var longEmail = await PostAsync(new
        {
            eventId = 1,
            fanName = "Alice",
            email = new string('a', 320) + "@example.com"
        });

        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longEmail.StatusCode);
    }

    [Fact]
    public async Task A_rejected_request_writes_nothing()
    {
        await _fx.ResetRsvpsAsync();

        await PostAsync(new { eventId = 1, fanName = "Alice", email = "nope" });

        Assert.Equal(0, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData(@"{""eventId"":""abc"",""fanName"":""Alice"",""email"":""alice@example.com""}")]
    public async Task Unparseable_bodies_return_400(string json)
    {
        var response = await PostRawAsync(json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ─── 404 / 409 ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Unknown_event_returns_404()
    {
        var response = await PostAsync(new { eventId = 9999, fanName = "Alice", email = "alice@example.com" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_full_event_returns_409()
    {
        await _fx.ResetRsvpsAsync();
        await FillAsync(MeetAndGreetId, 20);

        var response = await PostAsync(new { eventId = MeetAndGreetId, fanName = "Late", email = "late@example.com" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(20, await _fx.ScalarAsync<long>(
            $"SELECT COUNT(*) FROM rsvps WHERE event_id = {MeetAndGreetId}"));
    }

    [Fact]
    public async Task Rsvping_twice_to_the_same_event_returns_409()
    {
        await _fx.ResetRsvpsAsync();
        var body = new { eventId = 1, fanName = "Alice", email = "alice@example.com" };

        var first = await PostAsync(body);
        var second = await PostAsync(body);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(1, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps"));
    }

    [Fact]
    public async Task The_same_fan_can_rsvp_to_a_different_event()
    {
        await _fx.ResetRsvpsAsync();

        var first = await PostAsync(new { eventId = 1, fanName = "Alice", email = "alice@example.com" });
        var second = await PostAsync(new { eventId = 2, fanName = "Alice", email = "alice@example.com" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
    }

    // ─── Concurrency ───────────────────────────────────────────────────────

    [Fact]
    public async Task Concurrent_requests_for_the_last_spots_never_oversell_the_event()
    {
        await _fx.ResetRsvpsAsync();
        await FillAsync(MeetAndGreetId, 18); // 2 spots left, 10 fans want them

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            PostAsync(new { eventId = MeetAndGreetId, fanName = $"Racer {i}", email = $"racer{i}@example.com" })));

        var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
        var stored = await _fx.ScalarAsync<long>(
            $"SELECT COUNT(*) FROM rsvps WHERE event_id = {MeetAndGreetId}");

        // Without FOR UPDATE on the event row, several racers read the same
        // count of 18 and all get let in.
        Assert.Equal(2, created);
        Assert.Equal(8, conflicts);
        Assert.Equal(20, stored);
    }

    [Fact]
    public async Task Concurrent_duplicate_requests_create_exactly_one_rsvp()
    {
        await _fx.ResetRsvpsAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            PostAsync(new { eventId = 1, fanName = "Alice", email = "alice@example.com" })));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, await _fx.ScalarAsync<long>("SELECT COUNT(*) FROM rsvps"));
    }

    private async Task FillAsync(int eventId, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await _fx.InsertRsvpAsync(eventId, $"Filler {i}", $"filler{i}@example.com");
        }
    }
}
