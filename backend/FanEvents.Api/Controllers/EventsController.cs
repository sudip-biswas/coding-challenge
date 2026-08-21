using FanEvents.Api.DAL;
using FanEvents.Api.Models;
using FanEvents.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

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

    // ─── Task 1: GET /api/events ───────────────────────────────────────────
    [HttpGet("events")]
    public IActionResult GetEvents()
    {
        var results = new List<EventWithCount>();

        using var conn = _db.GetConnection();
        using var cmd = new NpgsqlCommand(@"
            SELECT
                e.event_id,
                e.name,
                e.description,
                e.event_date,
                e.max_capacity,
                COUNT(r.rsvp_id) AS rsvp_count
            FROM events e
            LEFT JOIN rsvps r ON r.event_id = e.event_id
            GROUP BY e.event_id
            ORDER BY e.event_date;", conn);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var maxCapacity = reader.GetInt32(reader.GetOrdinal("max_capacity"));
            var rsvpCount = (int)reader.GetInt64(reader.GetOrdinal("rsvp_count"));

            results.Add(new EventWithCount(
                EventId: reader.GetInt32(reader.GetOrdinal("event_id")),
                Name: reader.GetString(reader.GetOrdinal("name")),
                Description: reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString(reader.GetOrdinal("description")),
                EventDate: reader.GetDateTime(reader.GetOrdinal("event_date")),
                MaxCapacity: maxCapacity,
                RsvpCount: rsvpCount,
                SpotsRemaining: maxCapacity - rsvpCount
            ));
        }

        return Ok(results);
    }

    // ─── Task 2: POST /api/rsvp ────────────────────────────────────────────
    [HttpPost("rsvp")]
    public IActionResult CreateRsvp([FromBody] RsvpRequest body)
    {
        var validationError = RsvpRules.Validate(body);
        if (validationError != null)
            return BadRequest(new { error = validationError });

        using var conn = _db.GetConnection();
        using var tx = conn.BeginTransaction();

        int maxCapacity;
        using (var eventCmd = new NpgsqlCommand(
            "SELECT max_capacity FROM events WHERE event_id = @eventId FOR UPDATE;", conn, tx))
        {
            eventCmd.Parameters.AddWithValue("eventId", body.EventId!.Value);
            var result = eventCmd.ExecuteScalar();

            if (result == null)
                return NotFound(new { error = $"Event with id {body.EventId} does not exist." });

            maxCapacity = Convert.ToInt32(result);
        }

        long currentCount;
        using (var countCmd = new NpgsqlCommand(
            "SELECT COUNT(*) FROM rsvps WHERE event_id = @eventId;", conn, tx))
        {
            countCmd.Parameters.AddWithValue("eventId", body.EventId!.Value);
            currentCount = (long)countCmd.ExecuteScalar()!;
        }

        if (RsvpRules.IsEventFull(currentCount, maxCapacity))
            return Conflict(new { error = "This event has reached max capacity" });

        try
        {
            using var insertCmd = new NpgsqlCommand(@"
                INSERT INTO rsvps (event_id, fan_name, email)
                VALUES (@eventId, @fanName, @email)
                RETURNING rsvp_id, event_id, fan_name, email, created_at;", conn, tx);

            insertCmd.Parameters.AddWithValue("eventId", body.EventId!.Value);
            insertCmd.Parameters.AddWithValue("fanName", body.FanName!.Trim());
            insertCmd.Parameters.AddWithValue("email", body.Email!.Trim().ToLowerInvariant());

            Rsvp created;
            using (var reader = insertCmd.ExecuteReader())
            {
                reader.Read();
                created = new Rsvp(
                    RsvpId: reader.GetInt32(reader.GetOrdinal("rsvp_id")),
                    EventId: reader.GetInt32(reader.GetOrdinal("event_id")),
                    FanName: reader.GetString(reader.GetOrdinal("fan_name")),
                    Email: reader.GetString(reader.GetOrdinal("email")),
                    CreatedAt: reader.GetDateTime(reader.GetOrdinal("created_at"))
                );
            }

            tx.Commit();
            return StatusCode(201, created);
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            return Conflict(new { error = "This email has already RSVPed to this event" });
        }
    }

    // ─── Task 3: GET /api/events/{id}/rsvps ────────────────────────────────
    [HttpGet("events/{id:int}/rsvps")]
    public IActionResult GetRsvps(int id)
    {
        using var conn = _db.GetConnection();

        using (var checkCmd = new NpgsqlCommand(
            "SELECT 1 FROM events WHERE event_id = @id;", conn))
        {
            checkCmd.Parameters.AddWithValue("id", id);
            if (checkCmd.ExecuteScalar() == null)
                return NotFound(new { error = $"Event with id {id} does not exist." });
        }

        var rsvps = new List<Rsvp>();

        using var cmd = new NpgsqlCommand(@"
            SELECT rsvp_id, event_id, fan_name, email, created_at
            FROM rsvps
            WHERE event_id = @id
            ORDER BY created_at DESC, rsvp_id DESC;", conn);

        cmd.Parameters.AddWithValue("id", id);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rsvps.Add(new Rsvp(
                RsvpId: reader.GetInt32(reader.GetOrdinal("rsvp_id")),
                EventId: reader.GetInt32(reader.GetOrdinal("event_id")),
                FanName: reader.GetString(reader.GetOrdinal("fan_name")),
                Email: reader.GetString(reader.GetOrdinal("email")),
                CreatedAt: reader.GetDateTime(reader.GetOrdinal("created_at"))
            ));
        }

        return Ok(rsvps);
    }
}
