using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Providers;

namespace SkyRoute.Tests.Infrastructure.Providers;

public sealed class NimbusAirProviderTests : FlightProviderContractTests
{
    protected override IFlightProvider CreateProvider() => new NimbusAirProvider();

    public static TheoryData<decimal, RouteKind, decimal> PricingCases => new()
    {
        { 100.00m, RouteKind.Domestic, 109.00m },
        { 100.00m, RouteKind.International, 124.00m },
        { 29.99m, RouteKind.Domestic, 38.99m },
        { 1_526.63m, RouteKind.International, 1_550.63m },
    };

    [Theory]
    [MemberData(nameof(PricingCases))]
    public void Price_is_the_base_fare_plus_a_service_fee_that_depends_on_the_route(
        decimal baseFare,
        RouteKind routeKind,
        decimal expected)
    {
        Assert.Equal(expected, NimbusAirProvider.PricePerPassenger(baseFare, routeKind));
    }

    [Fact]
    public async Task Prices_a_domestic_flight_with_the_domestic_fee()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("COR"), Date("2026-12-15"), 2, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var morningFlight = offers.Single(offer => offer.Departure.TimeOfDay == new TimeSpan(9, 10, 0));

        // 656 km. Base fare: 30.00 + 0.09 x 656 = 89.04. With the domestic fee:
        // 89.04 + 9.00 = 98.04 per passenger.
        Assert.Equal(98.04m, morningFlight.Price.PerPassenger);
        Assert.Equal(196.08m, morningFlight.Price.Total);
    }

    [Fact]
    public async Task Prices_an_international_flight_with_the_international_fee()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 3, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var eveningFlight = offers.Single(offer => offer.Departure.TimeOfDay == new TimeSpan(18, 25, 0));

        // 10,085 km. Base fare: (30.00 + 0.09 x 10,085) x 1.05 for the evening
        // departure = 984.5325, rounded to 984.53. With the international fee:
        // 984.53 + 24.00 = 1,008.53 per passenger.
        Assert.Equal(1_008.53m, eveningFlight.Price.PerPassenger);
        Assert.Equal(3_025.59m, eveningFlight.Price.Total);
    }

    [Fact]
    public async Task Flies_twice_a_day()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("COR"), Date("2026-12-15"), 1, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(2, offers.Count);
        Assert.All(offers, offer => Assert.Matches("^NB[0-9]{4}$", offer.FlightNumber));
    }
}
