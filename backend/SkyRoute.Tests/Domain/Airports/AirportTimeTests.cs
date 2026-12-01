using System.Globalization;
using SkyRoute.Domain.Airports;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Domain.Airports;

/// <summary>
/// Local times at airports. The expected offsets are the published rules of
/// each zone, so these tests also check that the operating system resolves
/// the IANA zones correctly. The airports come from the real catalogue.
/// </summary>
public sealed class AirportTimeTests
{
    private readonly InMemoryAirportCatalog catalog = new();

    private Airport Airport(string code) => catalog.Find(code)!;

    [Theory]
    [InlineData("EZE", "2027-01-15", -3)]
    [InlineData("EZE", "2027-07-15", -3)]
    [InlineData("SCL", "2027-01-15", -3)]
    [InlineData("SCL", "2027-07-15", -4)]
    [InlineData("MAD", "2027-01-15", 1)]
    [InlineData("MAD", "2027-07-15", 2)]
    [InlineData("JFK", "2027-01-15", -5)]
    [InlineData("JFK", "2027-07-15", -4)]
    public void Local_time_carries_the_offset_in_force_on_that_date(string code, string date, int expectedOffsetHours)
    {
        var departure = Airport(code).AtLocalTime(
            DateOnly.Parse(date, CultureInfo.InvariantCulture), new TimeOnly(10, 0));

        Assert.Equal(TimeSpan.FromHours(expectedOffsetHours), departure.Offset);
        Assert.Equal(new TimeOnly(10, 0), TimeOnly.FromDateTime(departure.DateTime));
    }

    [Fact]
    public void A_time_skipped_by_the_clocks_moving_forward_lands_after_the_jump()
    {
        // New York moves from 02:00 EST to 03:00 EDT on 14 March 2027.
        var departure = Airport("JFK").AtLocalTime(new DateOnly(2027, 3, 14), new TimeOnly(2, 30));

        Assert.Equal(new DateTimeOffset(2027, 3, 14, 3, 30, 0, TimeSpan.FromHours(-4)), departure);
        Assert.Equal(TimeSpan.FromHours(-4), departure.Offset);
    }

    [Fact]
    public void A_time_shown_twice_when_the_clocks_move_back_resolves_to_the_first_one()
    {
        // New York moves from 02:00 EDT back to 01:00 EST on 7 November 2027,
        // so 01:30 happens twice: first at -04:00, then at -05:00.
        var departure = Airport("JFK").AtLocalTime(new DateOnly(2027, 11, 7), new TimeOnly(1, 30));

        Assert.Equal(TimeSpan.FromHours(-4), departure.Offset);
        Assert.Equal(new DateTimeOffset(2027, 11, 7, 5, 30, 0, TimeSpan.Zero), departure.ToUniversalTime());
    }

    [Fact]
    public void The_local_date_depends_on_the_airport()
    {
        // 01:00 UTC is still the previous evening in Buenos Aires, and already
        // the next morning in Madrid.
        var instant = new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 1), Airport("EZE").LocalDate(instant));
        Assert.Equal(new DateOnly(2026, 12, 2), Airport("MAD").LocalDate(instant));
    }

    [Theory]
    [InlineData("EZ")]
    [InlineData("EZEE")]
    [InlineData("eze")]
    public void Rejects_a_malformed_code(string code)
    {
        Assert.Throws<ArgumentException>(() =>
            new Airport(code, "Name", "City", "AR", "Argentina", "America/Argentina/Buenos_Aires", 0, 0));
    }
}
