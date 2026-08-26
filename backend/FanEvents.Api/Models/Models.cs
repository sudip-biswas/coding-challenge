using System.ComponentModel.DataAnnotations;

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

public record Rsvp(
    int RsvpId,
    int EventId,
    string FanName,
    string Email,
    DateTime CreatedAt
);

public class RsvpRequest
{
    [Required]
    public int? EventId { get; set; }

    [Required]
    public string FanName { get; set; } = "";

    [Required]
    [EmailAddress]
    public string Email { get; set; } = "";
}
