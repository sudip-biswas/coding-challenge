using System.Net.Mail;
using FanEvents.Api.DAL;
using FanEvents.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace FanEvents.Api.Controllers;

[ApiController]
[Route("api")]
public class EventsController : ControllerBase
{
    // Mirrors the column widths in DAL/Migrations/001.sql, so an over-long
    // value comes back as a 400 rather than a database error.
    private const int MaxFanNameLength = 200;
    private const int MaxEmailLength = 320;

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
        const string sql = """
            SELECT e.event_id,
                   e.name,
                   e.description,
                   e.event_date,
                   e.max_capacity,
                   COUNT(r.rsvp_id)                                   AS rsvp_count,
                   GREATEST(e.max_capacity - COUNT(r.rsvp_id), 0)     AS spots_remaining
            FROM events e
            LEFT JOIN rsvps r ON r.event_id = e.event_id
            GROUP BY e.event_id
            ORDER BY e.event_date
            """;

        var events = new List<EventWithCount>();

        using var conn = _db.GetConnection();
        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            events.Add(new EventWithCount(
                EventId: reader.GetInt32(0),
                Name: reader.GetString(1),
                Description: reader.IsDBNull(2) ? null : reader.GetString(2),
                EventDate: reader.GetDateTime(3),
                MaxCapacity: reader.GetInt32(4),
                RsvpCount: (int)reader.GetInt64(5),
                SpotsRemaining: (int)reader.GetInt64(6)
            ));
        }

        return Ok(events);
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
    public IActionResult CreateRsvp([FromBody] RsvpRequest? request)
    {
        if (request?.EventId is not int eventId || eventId <= 0)
        {
            return BadRequest(new { message = "eventId is required and must be a positive number." });
        }

        var fanName = request.FanName?.Trim();
        if (string.IsNullOrWhiteSpace(fanName))
        {
            return BadRequest(new { message = "fanName is required." });
        }

        if (fanName.Length > MaxFanNameLength)
        {
            return BadRequest(new { message = $"fanName must be {MaxFanNameLength} characters or fewer." });
        }

        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest(new { message = "email is required." });
        }

        if (email.Length > MaxEmailLength || !IsValidEmail(email))
        {
            return BadRequest(new { message = "email must be a valid email address." });
        }

        using var conn = _db.GetConnection();
        using var tx = conn.BeginTransaction();

        // FOR UPDATE locks the event row for the life of the transaction, so two
        // fans racing for the last spot are serialised here — the second one
        // reads the first one's committed count and gets a 409, instead of both
        // seeing 19/20 and both being let in.
        var capacity = GetCapacityForUpdate(conn, tx, eventId);
        if (capacity is null)
        {
            return NotFound(new { message = $"Event {eventId} was not found." });
        }

        var taken = CountRsvps(conn, tx, eventId);
        if (taken >= capacity)
        {
            return Conflict(new { message = $"Event {eventId} is at capacity." });
        }

        const string insert = """
            INSERT INTO rsvps (event_id, fan_name, email)
            VALUES (@eventId, @fanName, @email)
            RETURNING rsvp_id, event_id, fan_name, email, created_at
            """;

        Rsvp created;
        try
        {
            using var cmd = new NpgsqlCommand(insert, conn, tx);
            cmd.Parameters.AddWithValue("eventId", eventId);
            cmd.Parameters.AddWithValue("fanName", fanName);
            cmd.Parameters.AddWithValue("email", email);

            using var reader = cmd.ExecuteReader();
            reader.Read();
            created = new Rsvp(
                RsvpId: reader.GetInt32(0),
                EventId: reader.GetInt32(1),
                FanName: reader.GetString(2),
                Email: reader.GetString(3),
                CreatedAt: reader.GetDateTime(4)
            );
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // The unique index is the last word on double signups — it also
            // catches two identical requests racing past the check above.
            return Conflict(new { message = "This email has already RSVP'd to this event." });
        }

        tx.Commit();

        return CreatedAtAction(nameof(GetRsvps), new { id = eventId }, created);
    }

    // ─── Task 3 ────────────────────────────────────────────────────────────
    // GET /api/events/{id}/rsvps
    // Return all RSVPs for the given event, ordered by sign-up time (newest first).
    //
    // Return 404 if the event does not exist.
    [HttpGet("events/{id:int}/rsvps")]
    public IActionResult GetRsvps(int id)
    {
        using var conn = _db.GetConnection();

        // Existence check and read share one transaction, so a concurrent
        // delete cannot turn a found event into an empty list mid-request.
        using var tx = conn.BeginTransaction();

        if (!EventExists(conn, tx, id))
        {
            return NotFound(new { message = $"Event {id} was not found." });
        }

        const string sql = """
            SELECT rsvp_id, event_id, fan_name, email, created_at
            FROM rsvps
            WHERE event_id = @eventId
            ORDER BY created_at DESC, rsvp_id DESC
            """;

        var rsvps = new List<Rsvp>();

        using (var cmd = new NpgsqlCommand(sql, conn, tx))
        {
            cmd.Parameters.AddWithValue("eventId", id);
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                rsvps.Add(new Rsvp(
                    RsvpId: reader.GetInt32(0),
                    EventId: reader.GetInt32(1),
                    FanName: reader.GetString(2),
                    Email: reader.GetString(3),
                    CreatedAt: reader.GetDateTime(4)
                ));
            }
        }

        tx.Commit();
        return Ok(rsvps);
    }

    // ─── GET /api/events/{id}/rsvps/count ──────────────────────────────────
    // How many fans have signed up, without shipping the whole list.
    // Returns 404 if the event does not exist.
    [HttpGet("events/{id:int}/rsvps/count")]
    public IActionResult GetRsvpCount(int id)
    {
        // One statement, so it already sees a single consistent snapshot —
        // no transaction needed to keep the check and the count in step.
        const string sql = """
            SELECT e.event_id, COUNT(r.rsvp_id)
            FROM events e
            LEFT JOIN rsvps r ON r.event_id = e.event_id
            WHERE e.event_id = @eventId
            GROUP BY e.event_id
            """;

        using var conn = _db.GetConnection();
        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("eventId", id);
        using var reader = cmd.ExecuteReader();

        // No row means no such event — the LEFT JOIN guarantees a row with a
        // count of 0 for an event that simply has no RSVPs.
        if (!reader.Read())
        {
            return NotFound(new { message = $"Event {id} was not found." });
        }

        return Ok(new RsvpCount(
            EventId: reader.GetInt32(0),
            Count: (int)reader.GetInt64(1)
        ));
    }

    private static bool EventExists(NpgsqlConnection conn, NpgsqlTransaction tx, int eventId)
    {
        using var cmd = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM events WHERE event_id = @eventId)", conn, tx);
        cmd.Parameters.AddWithValue("eventId", eventId);
        return (bool)cmd.ExecuteScalar()!;
    }

    /// <summary>Capacity of the event, or null if it does not exist. Locks the row.</summary>
    private static int? GetCapacityForUpdate(NpgsqlConnection conn, NpgsqlTransaction tx, int eventId)
    {
        using var cmd = new NpgsqlCommand(
            "SELECT max_capacity FROM events WHERE event_id = @eventId FOR UPDATE", conn, tx);
        cmd.Parameters.AddWithValue("eventId", eventId);
        return cmd.ExecuteScalar() is int capacity ? capacity : null;
    }

    private static long CountRsvps(NpgsqlConnection conn, NpgsqlTransaction tx, int eventId)
    {
        using var cmd = new NpgsqlCommand(
            "SELECT COUNT(*) FROM rsvps WHERE event_id = @eventId", conn, tx);
        cmd.Parameters.AddWithValue("eventId", eventId);
        return (long)cmd.ExecuteScalar()!;
    }

    private static bool IsValidEmail(string email)
    {
        if (!MailAddress.TryCreate(email, out var parsed))
        {
            return false;
        }

        // MailAddress is lenient: it accepts display-name forms like
        // "Alice <a@b.com>" and dotless hosts like "alice@localhost".
        return parsed.Address == email
            && parsed.Host.Contains('.')
            && !parsed.Host.StartsWith('.')
            && !parsed.Host.EndsWith('.');
    }
}
