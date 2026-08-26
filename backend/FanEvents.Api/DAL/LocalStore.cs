using System.Text.Json;
using FanEvents.Api.Models;

namespace FanEvents.Api.DAL;

/// <summary>
/// File-backed in-process store (replaces PostgreSQL when Docker is unavailable).
/// Data lives in data/store.json under the content root and is seeded from the
/// same three events as backend/seed.sql on first run.
/// </summary>
public class LocalStore
{
    private readonly string _filePath;
    private readonly object _gate = new();
    private StoreData _data;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public LocalStore(IHostEnvironment env)
    {
        var dataDir = Path.Combine(env.ContentRootPath, "data");
        Directory.CreateDirectory(dataDir);
        _filePath = Path.Combine(dataDir, "store.json");
        _data = LoadOrSeed();
    }

    public IReadOnlyList<EventWithCount> GetEventsWithCounts()
    {
        lock (_gate)
        {
            return _data.Events
                .Select(ToEventWithCount)
                .ToList();
        }
    }

    public CreateRsvpResult CreateRsvp(int eventId, string fanName, string email)
    {
        lock (_gate)
        {
            var evt = _data.Events.FirstOrDefault(e => e.EventId == eventId);
            if (evt is null)
                return CreateRsvpResult.Fail(CreateRsvpError.EventNotFound);

            var normalizedEmail = email.Trim();
            var alreadyRsvpd = _data.Rsvps.Any(r =>
                r.EventId == eventId &&
                r.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase));
            if (alreadyRsvpd)
                return CreateRsvpResult.Fail(CreateRsvpError.DuplicateEmail);

            var rsvpCount = _data.Rsvps.Count(r => r.EventId == eventId);
            if (rsvpCount >= evt.MaxCapacity)
                return CreateRsvpResult.Fail(CreateRsvpError.EventFull);

            var rsvp = new Rsvp(
                RsvpId: _data.Rsvps.Count == 0 ? 1 : _data.Rsvps.Max(r => r.RsvpId) + 1,
                EventId: eventId,
                FanName: fanName.Trim(),
                Email: normalizedEmail,
                CreatedAt: DateTime.UtcNow
            );

            _data.Rsvps.Add(rsvp);
            Persist(_data);
            return CreateRsvpResult.Ok(rsvp);
        }
    }

    /// <summary>
    /// Returns RSVPs for the event, newest first. Null if the event does not exist.
    /// </summary>
    public IReadOnlyList<Rsvp>? GetRsvpsForEvent(int eventId)
    {
        lock (_gate)
        {
            if (!_data.Events.Any(e => e.EventId == eventId))
                return null;

            return _data.Rsvps
                .Where(r => r.EventId == eventId)
                .OrderByDescending(r => r.CreatedAt)
                .ToList();
        }
    }

    private EventWithCount ToEventWithCount(Event evt)
    {
        var rsvpCount = _data.Rsvps.Count(r => r.EventId == evt.EventId);
        return new EventWithCount(
            evt.EventId,
            evt.Name,
            evt.Description,
            evt.EventDate,
            evt.MaxCapacity,
            rsvpCount,
            evt.MaxCapacity - rsvpCount
        );
    }

    private StoreData LoadOrSeed()
    {
        if (File.Exists(_filePath))
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<StoreData>(json, JsonOptions) ?? Seed();
        }

        var seeded = Seed();
        Persist(seeded);
        return seeded;
    }

    private void Persist(StoreData data)
    {
        var json = JsonSerializer.Serialize(data, JsonOptions);
        File.WriteAllText(_filePath, json);
    }

    private static StoreData Seed() => new()
    {
        Events =
        [
            new Event(1, "Summer Soundwave Festival",
                "An outdoor music festival across 3 stages featuring headline acts and emerging artists.",
                new DateTime(2026, 9, 15, 18, 0, 0), 200),
            new Event(2, "Acoustic Night at The Venue",
                "An intimate acoustic session followed by a fan Q&A with the artist.",
                new DateTime(2026, 9, 28, 20, 0, 0), 50),
            new Event(3, "Meet & Greet — VIP Experience",
                "Exclusive meet and greet with behind-the-scenes studio access. Very limited spots.",
                new DateTime(2026, 10, 5, 15, 0, 0), 20)
        ],
        Rsvps = []
    };

    private sealed class StoreData
    {
        public List<Event> Events { get; set; } = [];
        public List<Rsvp> Rsvps { get; set; } = [];
    }
}

public enum CreateRsvpError
{
    EventNotFound,
    EventFull,
    DuplicateEmail
}

public readonly record struct CreateRsvpResult(Rsvp? Rsvp, CreateRsvpError? Error)
{
    public static CreateRsvpResult Ok(Rsvp rsvp) => new(rsvp, null);
    public static CreateRsvpResult Fail(CreateRsvpError error) => new(null, error);
}
