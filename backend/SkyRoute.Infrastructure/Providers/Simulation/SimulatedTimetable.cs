using System.Globalization;
using SkyRoute.Domain.Routes;

namespace SkyRoute.Infrastructure.Providers.Simulation;

/// <summary>
/// Generates a simulated airline's flights for any route and date, without
/// randomness: the same route and date always give the same flights. It knows
/// no airline; each provider passes its own figures and prices the flights
/// itself.
/// </summary>
/// <param name="FlightNumberPrefix">Airline code that starts every flight number, for example "GA".</param>
/// <param name="CruiseSpeedKmh">Average speed in the air, in km/h.</param>
/// <param name="GroundAllowance">Fixed time added to every flight for taxi, climb and descent.</param>
/// <param name="Departures">Daily departures, at most ten.</param>
internal sealed record SimulatedTimetable(
    string FlightNumberPrefix,
    int CruiseSpeedKmh,
    TimeSpan GroundAllowance,
    IReadOnlyList<ScheduledDeparture> Departures)
{
    /// <summary>Every scheduled flight on the route, departing on the given local date.</summary>
    public IReadOnlyList<SimulatedFlight> FlightsOn(Route route, DateOnly date)
    {
        if (Departures.Count > 10)
        {
            throw new InvalidOperationException("Flight numbers leave room for ten departures a day.");
        }

        var duration = BlockTime(route.DistanceKm);
        var routeNumber = RouteNumber(route);

        return Departures
            .Select((scheduled, index) =>
            {
                var departure = route.Origin.AtLocalTime(date, scheduled.LocalTime);

                return new SimulatedFlight(
                    string.Create(CultureInfo.InvariantCulture, $"{FlightNumberPrefix}{routeNumber * 10 + index}"),
                    departure,
                    departure + duration,
                    scheduled.FareFactor);
            })
            .ToList();
    }

    /// <summary>
    /// Gate-to-gate time: the distance at cruise speed plus the ground
    /// allowance, rounded to five minutes as published timetables are.
    /// </summary>
    private TimeSpan BlockTime(int distanceKm)
    {
        var minutes = GroundAllowance.TotalMinutes + distanceKm * 60.0 / CruiseSpeedKmh;

        return TimeSpan.FromMinutes(Math.Round(minutes / 5, MidpointRounding.AwayFromZero) * 5);
    }

    /// <summary>
    /// A number from 100 to 899 for the airline and route, so flight numbers look
    /// like real ones (GA4521) and stay the same across runs. It uses FNV-1a
    /// because <see cref="string.GetHashCode()"/> changes with every process.
    /// </summary>
    private int RouteNumber(Route route)
    {
        var hash = 2166136261u;
        foreach (var character in FlightNumberPrefix + route.Origin.Code + route.Destination.Code)
        {
            hash = unchecked((hash ^ character) * 16777619u);
        }

        return 100 + (int)(hash % 800);
    }
}
