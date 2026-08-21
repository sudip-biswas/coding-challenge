namespace FanEvents.Api.Models;

// Provided model — represents a row from the 'events' table.
public record Event(
    int EventId,
    string Name,
    string? Description,
    DateTime EventDate,
    int MaxCapacity
);

// TODO: add the models you need, for example:
//
// public record EventWithCount(...);   // event + rsvp_count + spots_remaining
// public record RsvpRequest(...);      // incoming POST body
// public record Rsvp(...);             // a row from the rsvps table
