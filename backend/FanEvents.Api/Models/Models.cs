namespace FanEvents.Api.Models;

// Provided model — represents a row from the 'events' table.
public record Event(
    int EventId,
    string Name,
    string? Description,
    DateTime EventDate,
    int MaxCapacity
);


public record EventWithCount(
    int EventId,
    string Name,
    string? Description,
    DateTime EventDate,
    int MaxCapacity,
    int RsvpCount,
    int SpotsRemaining
);


public record RsvpRequest(
    int? EventId,
    string? FanName,
    string? Email
);

public record Rsvp(
    int RsvpId,
    int EventId,
    string FanName,
    string Email,
    DateTime CreatedAt
);
