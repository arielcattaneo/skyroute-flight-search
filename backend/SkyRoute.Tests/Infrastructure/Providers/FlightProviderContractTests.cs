using System.Globalization;
using SkyRoute.Application.Providers;
using SkyRoute.Domain.Airports;
using SkyRoute.Domain.Flights;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Infrastructure.Providers;

/// <summary>
/// What every provider must do, whatever its pricing. Each provider's test
/// class inherits these tests; a new provider gets them by deriving from this
/// class too.
/// </summary>
public abstract class FlightProviderContractTests
{
    private static readonly InMemoryAirportCatalog Catalog = new();

    protected abstract IFlightProvider CreateProvider();

    protected static Airport Airport(string code) => Catalog.Find(code)!;

    protected static DateOnly Date(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);

    /// <summary>Every ordered pair of catalogue airports, in every cabin.</summary>
    private static IEnumerable<FlightSearchCriteria> EverySearchOn(DateOnly date, int passengers = 2) =>
        from origin in Catalog.All
        from destination in Catalog.All
        where origin != destination
        from cabin in Enum.GetValues<CabinClass>()
        select new FlightSearchCriteria(origin, destination, date, passengers, cabin);

    private async Task<IEnumerable<(FlightSearchCriteria Criteria, FlightOffer Offer)>> SearchEverythingOn(string date)
    {
        var provider = CreateProvider();
        var results = new List<(FlightSearchCriteria, FlightOffer)>();

        foreach (var criteria in EverySearchOn(Date(date)))
        {
            var offers = await provider.SearchAsync(criteria, CancellationToken.None);
            results.AddRange(offers.Select(offer => (criteria, offer)));
        }

        return results;
    }

    // One date in the southern summer and one in the northern summer, so every
    // zone that observes daylight saving time is tested on both offsets.
    [Theory]
    [InlineData("2026-12-15")]
    [InlineData("2027-07-15")]
    public async Task Returns_flights_for_every_route_and_cabin(string date)
    {
        var provider = CreateProvider();

        foreach (var criteria in EverySearchOn(Date(date)))
        {
            var offers = await provider.SearchAsync(criteria, CancellationToken.None);

            Assert.NotEmpty(offers);
            Assert.All(offers, offer =>
            {
                Assert.Equal(provider.Name, offer.Provider);
                Assert.Same(criteria.Route, offer.Route);
                Assert.Equal(criteria.Cabin, offer.Cabin);
                Assert.Equal(criteria.Passengers, offer.Price.Passengers);
            });
        }
    }

    [Theory]
    [InlineData("2026-12-15")]
    [InlineData("2027-07-15")]
    public async Task Every_flight_departs_on_the_requested_date_in_origin_local_time(string date)
    {
        foreach (var (criteria, offer) in await SearchEverythingOn(date))
        {
            var origin = criteria.Route.Origin;

            Assert.Equal(criteria.DepartureDate, DateOnly.FromDateTime(offer.Departure.DateTime));
            Assert.Equal(origin.TimeZone.GetUtcOffset(offer.Departure), offer.Departure.Offset);
        }
    }

    [Theory]
    [InlineData("2026-12-15")]
    [InlineData("2027-07-15")]
    public async Task Every_flight_arrives_after_it_departs_in_destination_local_time(string date)
    {
        foreach (var (criteria, offer) in await SearchEverythingOn(date))
        {
            var destination = criteria.Route.Destination;

            Assert.True(offer.Duration > TimeSpan.Zero);
            Assert.Equal(offer.Departure + offer.Duration, offer.Arrival);
            Assert.Equal(destination.TimeZone.GetUtcOffset(offer.Arrival), offer.Arrival.Offset);
        }
    }

    [Fact]
    public async Task The_same_search_returns_the_same_flights()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 3, CabinClass.Business);

        var first = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var second = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(
            first.Select(o => (o.FlightNumber, o.Departure, o.Arrival, o.Price)),
            second.Select(o => (o.FlightNumber, o.Departure, o.Arrival, o.Price)));
    }

    [Fact]
    public async Task Flight_numbers_are_unique_within_a_search()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("COR"), Date("2026-12-15"), 1, CabinClass.Economy);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(offers.Count, offers.Select(offer => offer.FlightNumber).Distinct().Count());
    }

    [Fact]
    public async Task Offer_ids_are_unique_within_a_search_and_stable_across_searches()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 3, CabinClass.Economy);

        var first = await CreateProvider().SearchAsync(criteria, CancellationToken.None);
        var second = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.Equal(first.Count, first.Select(offer => offer.Id).Distinct().Count());
        Assert.Equal(first.Select(offer => offer.Id), second.Select(offer => offer.Id));
    }

    [Fact]
    public async Task Total_is_the_per_passenger_price_times_the_passengers()
    {
        var criteria = new FlightSearchCriteria(Airport("GRU"), Airport("JFK"), Date("2026-12-15"), 9, CabinClass.FirstClass);

        var offers = await CreateProvider().SearchAsync(criteria, CancellationToken.None);

        Assert.All(offers, offer => Assert.Equal(offer.Price.PerPassenger * 9, offer.Price.Total));
    }

    [Fact]
    public async Task Stops_when_the_search_is_cancelled()
    {
        var criteria = new FlightSearchCriteria(Airport("EZE"), Airport("MAD"), Date("2026-12-15"), 1, CabinClass.Economy);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateProvider().SearchAsync(criteria, new CancellationToken(canceled: true)));
    }
}
