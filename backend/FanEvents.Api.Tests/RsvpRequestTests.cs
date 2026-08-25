using System.Text.Json;
using FanEvents.Api.Models;

namespace FanEvents.Api.Tests;

/// <summary>
/// The POST /api/rsvp body binds with nullable fields so a missing property is
/// distinguishable from a real value — these tests pin that down.
/// </summary>
public class RsvpRequestTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static RsvpRequest? Deserialize(string json) =>
        JsonSerializer.Deserialize<RsvpRequest>(json, Web);

    [Fact]
    public void Binds_a_complete_body()
    {
        var request = Deserialize("""{"eventId":1,"fanName":"Alice","email":"alice@example.com"}""");

        Assert.NotNull(request);
        Assert.Equal(1, request!.EventId);
        Assert.Equal("Alice", request.FanName);
        Assert.Equal("alice@example.com", request.Email);
    }

    [Fact]
    public void Missing_fields_arrive_as_null_not_as_defaults()
    {
        var request = Deserialize("{}");

        Assert.NotNull(request);
        // The point of int? — a missing eventId must not look like eventId 0.
        Assert.Null(request!.EventId);
        Assert.Null(request.FanName);
        Assert.Null(request.Email);
    }

    [Fact]
    public void Explicit_nulls_arrive_as_null()
    {
        var request = Deserialize("""{"eventId":null,"fanName":null,"email":null}""");

        Assert.NotNull(request);
        Assert.Null(request!.EventId);
        Assert.Null(request.FanName);
        Assert.Null(request.Email);
    }

    [Fact]
    public void A_null_body_binds_to_null()
    {
        Assert.Null(Deserialize("null"));
    }

    [Fact]
    public void Zero_is_preserved_and_distinguishable_from_missing()
    {
        var request = Deserialize("""{"eventId":0}""");

        Assert.Equal(0, request!.EventId);
        Assert.NotNull(request.EventId);
    }
}
