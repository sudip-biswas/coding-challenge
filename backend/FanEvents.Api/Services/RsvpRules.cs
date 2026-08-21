using System.Text.RegularExpressions;
using FanEvents.Api.Models;

namespace FanEvents.Api.Services;

public static class RsvpRules
{
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public static string? Validate(RsvpRequest? request)
    {
        if (request?.EventId is null || request.EventId <= 0)
            return "eventId is required and must be a positive integer";

        if (string.IsNullOrWhiteSpace(request.FanName))
            return "fanName is required";

        if (string.IsNullOrWhiteSpace(request.Email) || !EmailRegex.IsMatch(request.Email.Trim()))
            return "a valid email is required";

        return null;
    }

    public static bool IsEventFull(long rsvpCount, int maxCapacity) => rsvpCount >= maxCapacity;
}
