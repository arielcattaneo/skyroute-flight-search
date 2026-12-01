using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Providers.Simulation;

namespace SkyRoute.Infrastructure.Providers;

/// <summary>
/// BudgetWings, a low-cost airline. Simulated in memory: its flights and base
/// fares are generated from the route, so every search returns flights and the
/// same search always returns the same ones.
/// </summary>
internal sealed class BudgetWingsProvider : IFlightProvider
{
    /// <summary>Promotional discount taken off the base fare: 10%.</summary>
    public const decimal PromotionalDiscountRate = 0.10m;

    /// <summary>The lowest price a passenger ever pays, in USD.</summary>
    public const decimal MinimumPrice = 29.99m;

    // Simulated fare model, invented: Economy costs a fixed part plus a part per
    // kilometre; other cabins and times of day scale it. Early flights are
    // cheap enough that short routes reach the minimum price.
    private const decimal FixedFare = 18.00m;
    private const decimal FarePerKm = 0.07m;

    private static readonly SimulatedTimetable Timetable = new(
        FlightNumberPrefix: "BW",
        CruiseSpeedKmh: 800,
        GroundAllowance: TimeSpan.FromMinutes(35),
        Departures:
        [
            new(new TimeOnly(6, 0), FareFactor: 0.60m),
            new(new TimeOnly(13, 20), FareFactor: 0.85m),
            new(new TimeOnly(19, 45), FareFactor: 1.00m),
        ]);

    /// <inheritdoc />
    public string Name => "BudgetWings";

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
    /// BudgetWings' pricing rule: a 10% promotional discount on the base fare,
    /// rounded to 2 decimals, and never below USD 29.99 per passenger. The order
    /// is discount, then round, then minimum. The base fare is the only money
    /// that goes in, so the discount applies to the base fare only.
    /// </summary>
    public static decimal PricePerPassenger(decimal baseFare)
    {
        var discounted = MoneyRounding.ToCents(baseFare * (1 - PromotionalDiscountRate));

        return Math.Max(discounted, MinimumPrice);
    }

    /// <summary>Simulated base fare per passenger, in whole cents.</summary>
    private static decimal BaseFare(Route route, CabinClass cabin, decimal fareFactor) =>
        MoneyRounding.ToCents((FixedFare + FarePerKm * route.DistanceKm) * CabinMultiplier(cabin) * fareFactor);

    /// <summary>Invented: how much each cabin costs compared with Economy.</summary>
    private static decimal CabinMultiplier(CabinClass cabin) => cabin switch
    {
        CabinClass.Economy => 1.0m,
        CabinClass.Business => 2.2m,
        CabinClass.FirstClass => 3.5m,
        _ => throw new ArgumentOutOfRangeException(nameof(cabin), cabin, "Unknown cabin class."),
    };
}
