using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Infrastructure.Providers;

namespace SkyRoute.Tests.Infrastructure.Providers;

public sealed class BudgetWingsProviderTests : FlightProviderContractTests
{
    protected override IFlightProvider CreateProvider() => new BudgetWingsProvider();

    public static TheoryData<decimal, decimal> PricingCases => new()
    {
        { 100.00m, 90.00m },
        { 99.99m, 89.99m },  // 89.991
        { 50.05m, 45.05m },  // 45.045 is a midpoint: away from zero; banker's rounding would give 45.04
        { 33.33m, 30.00m },  // 29.997 rounds up, just above the minimum
        { 33.32m, 29.99m },  // 29.988 rounds to exactly the minimum
        { 33.31m, 29.99m },  // 29.979 rounds to 29.98, then the minimum applies
        { 30.00m, 29.99m },  // 27.00, raised to the minimum
        { 10.00m, 29.99m },
    };

    [Theory]
    [MemberData(nameof(PricingCases))]
    public void Price_is_the_base_fare_minus_10_percent_with_a_minimum_of_29_99(decimal baseFare, decimal expected)
    {
        Assert.Equal(expected, BudgetWingsProvider.PricePerPassenger(baseFare));
    }

    [Fact]
    public async Task The_minimum_price_shows_up_on_a_short_early_flight()
    {
        var criteria = new FlightSearchCriteria(Airport("MDZ"), Airport("SCL"), Date("2026-12-15"), 2, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var firstFlight = offers.Single(offer => offer.Departure.TimeOfDay == new TimeSpan(6, 0, 0));

        // 196 km. Base fare: (18.00 + 0.07 x 196) x 0.60 for the early
        // departure = 19.032, rounded to 19.03. Discounted: 17.127, rounded to
        // 17.13, below the minimum, so 29.99 per passenger.
        Assert.Equal(29.99m, firstFlight.Price.PerPassenger);
        Assert.Equal(59.98m, firstFlight.Price.Total);

        // 35 minutes on the ground plus 196 km at 800 km/h = 49.7 minutes,
        // published as 50 minutes. Mendoza and Santiago share an offset in December.
        Assert.Equal(TimeSpan.FromMinutes(50), firstFlight.Duration);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 6, 50, 0, TimeSpan.FromHours(-3)), firstFlight.Arrival);
    }

    [Fact]
    public async Task Prices_a_long_haul_flight_above_the_minimum()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 3, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var lastFlight = offers.Single(offer => offer.Departure.TimeOfDay == new TimeSpan(19, 45, 0));

        // Base fare: 18.00 + 0.07 x 10,085 = 723.95. Discounted: 651.555, a
        // midpoint, so 651.56 per passenger.
        Assert.Equal(651.56m, lastFlight.Price.PerPassenger);
        Assert.Equal(1_954.68m, lastFlight.Price.Total);
    }

    [Fact]
    public async Task Flies_three_times_a_day()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("COR"), Date("2026-12-15"), 1, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(3, offers.Count);
        Assert.All(offers, offer => Assert.Matches("^BW[0-9]{4}$", offer.FlightNumber));
    }
}
