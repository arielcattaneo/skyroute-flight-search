using SkyRoute.Domain.Airports;
using SkyRoute.Domain.Routes;

namespace SkyRoute.Domain.Flights;

/// <summary>
/// What a traveller is looking for. Every provider receives the same
/// criteria, with the airports already resolved from the catalogue.
/// </summary>
public sealed class FlightSearchCriteria
{
    /// <summary>Fewest passengers a search can be for.</summary>
    public const int MinPassengers = 1;

    /// <summary>Most passengers a search can be for.</summary>
    public const int MaxPassengers = 9;

    /// <summary>
    /// How far ahead a departure date can be, counted from today at the origin
    /// airport. Checked where the current time is known, when a request is
    /// validated.
    /// </summary>
    public const int MaxDaysAhead = 365;

    /// <summary>Creates search criteria.</summary>
    /// <exception cref="ArgumentException">Origin and destination are the same airport.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The passenger count or the cabin is out of range.</exception>
    public FlightSearchCriteria(
        Airport origin,
        Airport destination,
        DateOnly departureDate,
        int passengers,
        CabinClass cabin)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(passengers, MinPassengers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(passengers, MaxPassengers);

        if (!Enum.IsDefined(cabin))
        {
            throw new ArgumentOutOfRangeException(nameof(cabin), cabin, "Unknown cabin class.");
        }

        Route = new Route(origin, destination);
        DepartureDate = departureDate;
        Passengers = passengers;
        Cabin = cabin;
    }

    /// <summary>Where the traveller flies from and to.</summary>
    public Route Route { get; }

    /// <summary>Departure date, local to the origin airport.</summary>
    public DateOnly DepartureDate { get; }

    /// <summary>How many passengers travel together.</summary>
    public int Passengers { get; }

    /// <summary>Cabin class requested.</summary>
    public CabinClass Cabin { get; }
}
