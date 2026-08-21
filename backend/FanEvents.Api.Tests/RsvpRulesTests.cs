using FanEvents.Api.Models;
using FanEvents.Api.Services;
using Xunit;

namespace FanEvents.Api.Tests;

public class RsvpRulesTests
{
    [Theory]
    [InlineData(0, 10, false)]
    [InlineData(9, 10, false)]
    [InlineData(10, 10, true)]
    [InlineData(11, 10, true)]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    public void IsEventFull_ComparesRsvpCountAgainstCapacity(long rsvpCount, int maxCapacity, bool expected)
    {
        Assert.Equal(expected, RsvpRules.IsEventFull(rsvpCount, maxCapacity));
    }

    [Fact]
    public void Validate_ReturnsNull_ForValidRequest()
    {
        Assert.Null(RsvpRules.Validate(new RsvpRequest(1, "Alice", "alice@example.com")));
    }

    [Fact]
    public void Validate_RejectsNullRequest()
    {
        Assert.NotNull(RsvpRules.Validate(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_RejectsMissingOrNonPositiveEventId(int? eventId)
    {
        Assert.NotNull(RsvpRules.Validate(new RsvpRequest(eventId, "Alice", "alice@example.com")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RejectsMissingFanName(string? fanName)
    {
        Assert.NotNull(RsvpRules.Validate(new RsvpRequest(1, fanName, "alice@example.com")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing@tld")]
    [InlineData("@example.com")]
    [InlineData("spaces in@example.com")]
    public void Validate_RejectsMissingOrInvalidEmail(string? email)
    {
        Assert.NotNull(RsvpRules.Validate(new RsvpRequest(1, "Alice", email)));
    }
}
