using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;

namespace SkyRoute.Domain.Flights;

/// <summary>
/// A bookable flight returned by a provider, already priced by that provider
/// for the requested passengers.
/// </summary>
public sealed class FlightOffer
{
    /// <summary>Creates an offer.</summary>
    /// <param name="provider">Display name of the provider that offers the flight.</param>
    /// <param name="flightNumber">Flight number, for example "GA4521".</param>
    /// <param name="route">Origin and destination airports.</param>
    /// <param name="departure">Departure instant, with any UTC offset.</param>
    /// <param name="arrival">Arrival instant, with any UTC offset.</param>
    /// <param name="cabin">Cabin class the price is for.</param>
    /// <param name="price">Per-passenger and total price, as the provider calculated them.</param>
    /// <exception cref="ArgumentException">A name is blank, or the flight does not land after it departs.</exception>
    public FlightOffer(
        string provider,
        string flightNumber,
        Route route,
        DateTimeOffset departure,
        DateTimeOffset arrival,
        CabinClass cabin,
        OfferPrice price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(flightNumber);

        if (arrival <= departure)
        {
            throw new ArgumentException("A flight lands after it departs.", nameof(arrival));
        }

        Provider = provider;
        FlightNumber = flightNumber;
        Route = route;
        Departure = route.Origin.ToLocalTime(departure);
        Arrival = route.Destination.ToLocalTime(arrival);
        Cabin = cabin;
        Price = price;
    }

    /// <summary>Display name of the provider that offers the flight.</summary>
    public string Provider { get; }

    /// <summary>Flight number, for example "GA4521".</summary>
    public string FlightNumber { get; }

    /// <summary>Origin and destination airports.</summary>
    public Route Route { get; }

    /// <summary>Departure, in the origin airport's local time.</summary>
    public DateTimeOffset Departure { get; }

    /// <summary>Arrival, in the destination airport's local time.</summary>
    public DateTimeOffset Arrival { get; }

    /// <summary>
    /// Flight duration, measured between the two instants. Subtracting the local
    /// clock times would be wrong whenever the airports are in different zones.
    /// </summary>
    public TimeSpan Duration => Arrival - Departure;

    /// <summary>Cabin class the price is for.</summary>
    public CabinClass Cabin { get; }

    /// <summary>Per-passenger and total price.</summary>
    public OfferPrice Price { get; }
}
