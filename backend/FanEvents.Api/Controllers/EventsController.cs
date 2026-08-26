using FanEvents.Api.DAL;
using FanEvents.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace FanEvents.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    private readonly LocalStore _store;

    public EventsController(LocalStore store)
    {
        _store = store;
    }

    // ─── Task 1 ────────────────────────────────────────────────────────────
    // GET /api/events
    // Return all events with their current RSVP count and remaining spots.
    [HttpGet("events")]
    public IActionResult GetEvents()
    {
        return Ok(_store.GetEventsWithCounts());
    }

    // ─── Task 2 ────────────────────────────────────────────────────────────
    // POST /api/rsvp
    // Accept a JSON body: { "eventId": 1, "fanName": "Alice", "email": "alice@example.com" }
    //
    // Rules:
    //   - Return 400 if any field is missing or invalid.
    //   - Return 409 if the event has reached max capacity.
    //   - Return 201 with the created RSVP on success.
    //
    // Hint: you will need to create the 'rsvps' table yourself.
    [HttpPost("rsvp")]
    public IActionResult CreateRsvp([FromBody] RsvpRequest request)
    {
        if (request.EventId is null or <= 0
            || string.IsNullOrWhiteSpace(request.FanName)
            || string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new { message = "eventId, fanName, and a valid email are required." });
        }

        var result = _store.CreateRsvp(
            request.EventId.Value,
            request.FanName,
            request.Email);

        return result.Error switch
        {
            CreateRsvpError.EventNotFound => NotFound(new { message = "Event not found." }),
            CreateRsvpError.EventFull => Conflict(new { message = "This event is full." }),
            CreateRsvpError.DuplicateEmail => Conflict(new { message = "This email has already RSVP'd to this event." }),
            _ => StatusCode(StatusCodes.Status201Created, result.Rsvp)
        };
    }

    // ─── Task 3 ────────────────────────────────────────────────────────────
    // GET /api/events/{id}/rsvps
    // Return all RSVPs for the given event, ordered by sign-up time (newest first).
    //
    // Return 404 if the event does not exist.
    [HttpGet("events/{id:int}/rsvps")]
    public IActionResult GetRsvps(int id)
    {
        var rsvps = _store.GetRsvpsForEvent(id);
        if (rsvps is null)
            return NotFound(new { message = "Event not found." });

        return Ok(rsvps);
    }
}
