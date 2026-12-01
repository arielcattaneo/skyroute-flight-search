using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Infrastructure.Providers;

namespace SkyRoute.Tests.Infrastructure.Providers;

public sealed class GlobalAirProviderTests : FlightProviderContractTests
{
    protected override IFlightProvider CreateProvider() => new GlobalAirProvider();

    public static TheoryData<decimal, decimal> PricingCases => new()
    {
        { 100.00m, 115.00m },
        { 139.99m, 160.99m }, // 160.9885
        { 10.30m, 11.85m },   // 11.845 is a midpoint: away from zero; banker's rounding would give 11.84
    };

    [Theory]
    [MemberData(nameof(PricingCases))]
    public void Price_is_the_base_fare_plus_15_percent_rounded_to_cents(decimal baseFare, decimal expected)
    {
        Assert.Equal(expected, GlobalAirProvider.PricePerPassenger(baseFare));
    }

    [Fact]
    public async Task Prices_and_times_a_long_haul_flight_end_to_end()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 3, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var lastFlight = offers.Single(offer => offer.Departure.TimeOfDay == new TimeSpan(21, 30, 0));

        // 10,085 km. Base fare: (45.00 + 0.11 x 10,085) x 1.15 for the evening
        // departure = 1,327.5025, rounded to 1,327.50. With the surcharge:
        // 1,327.50 x 1.15 = 1,526.625, a midpoint, so 1,526.63 per passenger.
        Assert.Equal(1_526.63m, lastFlight.Price.PerPassenger);
        Assert.Equal(4_579.89m, lastFlight.Price.Total);

        // 30 minutes on the ground plus 10,085 km at 850 km/h = 741.9 minutes,
        // published as 12 h 20 min. Madrid is four hours ahead in December.
        Assert.Equal(new TimeSpan(12, 20, 0), lastFlight.Duration);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 21, 30, 0, TimeSpan.FromHours(-3)), lastFlight.Departure);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 13, 50, 0, TimeSpan.FromHours(1)), lastFlight.Arrival);
        Assert.Equal(TimeSpan.FromHours(-3), lastFlight.Departure.Offset);
        Assert.Equal(TimeSpan.FromHours(1), lastFlight.Arrival.Offset);
    }

    [Fact]
    public async Task Flies_four_times_a_day()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("COR"), Date("2026-12-15"), 1, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(4, offers.Count);
        Assert.All(offers, offer => Assert.Matches("^GA[0-9]{4}$", offer.FlightNumber));
    }
}
