using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Providers.Simulation;

namespace SkyRoute.Infrastructure.Providers;

/// <summary>
/// NimbusAir, a regional airline. Simulated in memory: its flights and base
/// fares are generated from the route, so every search returns flights and the
/// same search always returns the same ones.
/// </summary>
internal sealed class NimbusAirProvider : IFlightProvider
{
    /// <summary>Service fee added per passenger on a domestic route, in USD.</summary>
    public const decimal DomesticServiceFee = 9.00m;

    /// <summary>Service fee added per passenger on an international route, in USD.</summary>
    public const decimal InternationalServiceFee = 24.00m;

    // Simulated fare model, invented: Economy costs a fixed part plus a part per
    // kilometre; other cabins and times of day scale it.
    private const decimal FixedFare = 30.00m;
    private const decimal FarePerKm = 0.09m;

    private static readonly SimulatedTimetable Timetable = new(
        FlightNumberPrefix: "NB",
        CruiseSpeedKmh: 820,
        GroundAllowance: TimeSpan.FromMinutes(25),
        Departures:
        [
            new(new TimeOnly(9, 10), FareFactor: 1.00m),
            new(new TimeOnly(18, 25), FareFactor: 1.05m),
        ]);

    /// <inheritdoc />
    public string Name => "NimbusAir";

    /// <inheritdoc />
    public Task<IReadOnlyList<FlightOffer>> SearchAsync(
        FlightSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<FlightOffer> offers = Timetable
            .FlightsOn(criteria.Route, criteria.DepartureDate)
            .Select(flight => new FlightOffer(
                Name,
                flight.FlightNumber,
                criteria.Route,
                flight.Departure,
                flight.Arrival,
                criteria.Cabin,
                new OfferPrice(
                    PricePerPassenger(
                        BaseFare(criteria.Route, criteria.Cabin, flight.FareFactor),
                        criteria.Route.Kind),
                    criteria.Passengers)))
            .ToList();

        return Task.FromResult(offers);
    }

    /// <summary>
    /// NimbusAir's pricing rule: the base fare plus a fixed service fee per
    /// passenger, USD 9.00 on a domestic route and USD 24.00 on an international
    /// one. Both terms are whole cents, so the sum needs no rounding;
    /// <see cref="OfferPrice"/> rejects any price that is not.
    /// </summary>
    public static decimal PricePerPassenger(decimal baseFare, RouteKind routeKind) =>
        baseFare + routeKind switch
        {
            RouteKind.Domestic => DomesticServiceFee,
            RouteKind.International => InternationalServiceFee,
            _ => throw new ArgumentOutOfRangeException(nameof(routeKind), routeKind, "Unknown route kind."),
        };

    /// <summary>Simulated base fare per passenger, in whole cents.</summary>
    private static decimal BaseFare(Route route, CabinClass cabin, decimal fareFactor) =>
        MoneyRounding.ToCents((FixedFare + FarePerKm * route.DistanceKm) * CabinMultiplier(cabin) * fareFactor);

    /// <summary>Invented: how much each cabin costs compared with Economy.</summary>
    private static decimal CabinMultiplier(CabinClass cabin) => cabin switch
    {
        CabinClass.Economy => 1.0m,
        CabinClass.Business => 2.8m,
        CabinClass.FirstClass => 4.5m,
        _ => throw new ArgumentOutOfRangeException(nameof(cabin), cabin, "Unknown cabin class."),
    };
}
