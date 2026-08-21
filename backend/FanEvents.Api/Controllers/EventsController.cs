using FanEvents.Api.DAL;
using Microsoft.AspNetCore.Mvc;

namespace FanEvents.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    private readonly DatabaseHelper _db;

    public EventsController(DatabaseHelper db)
    {
        _db = db;
    }

    // ─── Task 1 ────────────────────────────────────────────────────────────
    // GET /api/events
    // Return all events with their current RSVP count and remaining spots.
    //
    // Expected response shape (array):
    // [
    //   {
    //     "eventId": 1,
    //     "name": "Summer Soundwave Festival",
    //     "description": "...",
    //     "eventDate": "2026-09-15T18:00:00",
    //     "maxCapacity": 200,
    //     "rsvpCount": 12,
    //     "spotsRemaining": 188
    //   },
    //   ...
    // ]
    [HttpGet("events")]
    public IActionResult GetEvents()
    {
        throw new NotImplementedException();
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
    public IActionResult CreateRsvp([FromBody] object body)
    {
        throw new NotImplementedException();
    }

    // ─── Task 3 ────────────────────────────────────────────────────────────
    // GET /api/events/{id}/rsvps
    // Return all RSVPs for the given event, ordered by sign-up time (newest first).
    //
    // Return 404 if the event does not exist.
    [HttpGet("events/{id:int}/rsvps")]
    public IActionResult GetRsvps(int id)
    {
        throw new NotImplementedException();
    }
}
