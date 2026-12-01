using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Providers.Simulation;

namespace SkyRoute.Infrastructure.Providers;

/// <summary>
/// GlobalAir, a full-service airline. Simulated in memory: its flights and base
/// fares are generated from the route, so every search returns flights and the
/// same search always returns the same ones.
/// </summary>
internal sealed class GlobalAirProvider : IFlightProvider
{
    /// <summary>Fuel surcharge added to the base fare: 15%.</summary>
    public const decimal FuelSurchargeRate = 0.15m;

    // Simulated fare model, invented: Economy costs a fixed part plus a part per
    // kilometre; other cabins and times of day scale it.
    private const decimal FixedFare = 45.00m;
    private const decimal FarePerKm = 0.11m;

    private static readonly SimulatedTimetable Timetable = new(
        FlightNumberPrefix: "GA",
        CruiseSpeedKmh: 850,
        GroundAllowance: TimeSpan.FromMinutes(30),
        Departures:
        [
            new(new TimeOnly(7, 15), FareFactor: 1.10m),
            new(new TimeOnly(11, 40), FareFactor: 0.95m),
            new(new TimeOnly(16, 5), FareFactor: 1.00m),
            new(new TimeOnly(21, 30), FareFactor: 1.15m),
        ]);

    /// <inheritdoc />
    public string Name => "GlobalAir";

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
                    PricePerPassenger(BaseFare(criteria.Route, criteria.Cabin, flight.FareFactor)),
                    criteria.Passengers)))
            .ToList();

        return Task.FromResult(offers);
    }

    /// <summary>
    /// GlobalAir's pricing rule: the base fare plus a 15% fuel surcharge,
    /// always rounded to 2 decimals.
    /// </summary>
    public static decimal PricePerPassenger(decimal baseFare) =>
        MoneyRounding.ToCents(baseFare * (1 + FuelSurchargeRate));

    /// <summary>Simulated base fare per passenger, in whole cents.</summary>
    private static decimal BaseFare(Route route, CabinClass cabin, decimal fareFactor) =>
        MoneyRounding.ToCents((FixedFare + FarePerKm * route.DistanceKm) * CabinMultiplier(cabin) * fareFactor);

    /// <summary>Invented: how much each cabin costs compared with Economy.</summary>
    private static decimal CabinMultiplier(CabinClass cabin) => cabin switch
    {
        CabinClass.Economy => 1.0m,
        CabinClass.Business => 3.2m,
        CabinClass.FirstClass => 5.5m,
        _ => throw new ArgumentOutOfRangeException(nameof(cabin), cabin, "Unknown cabin class."),
    };
}
