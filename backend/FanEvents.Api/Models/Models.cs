namespace FanEvents.Api.Models;

// Provided model — represents a row from the 'events' table.
public record Event(
    int EventId,
    string Name,
    string? Description,
    DateTime EventDate,
    int MaxCapacity
);

// An event plus its live RSVP tally, returned by GET /api/events.
public record EventWithCount(
    int EventId,
    string Name,
    string? Description,
    DateTime EventDate,
    int MaxCapacity,
    int RsvpCount,
    int SpotsRemaining
);

// Incoming body for POST /api/rsvp.
// Every field is nullable so a missing or null property arrives as null and is
// rejected with a 400 by our own validation, rather than being silently bound
// to a default (0 / empty) that would look like a valid value.
public record RsvpRequest(
    int? EventId,
    string? FanName,
    string? Email
);

// A row from the 'rsvps' table, returned by GET /api/events/{id}/rsvps.
public record Rsvp(
    int RsvpId,
    int EventId,
    string FanName,
    string Email,
    DateTime CreatedAt
);

// Returned by GET /api/events/{id}/rsvps/count.
public record RsvpCount(
    int EventId,
    int Count
);
