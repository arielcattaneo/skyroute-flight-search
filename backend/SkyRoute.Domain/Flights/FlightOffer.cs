using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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

        Id = IdentityOf(provider, flightNumber, departure);
        Provider = provider;
        FlightNumber = flightNumber;
        Route = route;
        Departure = route.Origin.ToLocalTime(departure);
        Arrival = route.Destination.ToLocalTime(arrival);
        Cabin = cabin;
        Price = price;
    }

    /// <summary>
    /// Identifies the flight this offer is for: 16 lowercase hexadecimal
    /// characters, the same for the same flight in every search and every
    /// process.
    /// </summary>
    /// <remarks>
    /// Derived from the provider, the flight number and the departure instant,
    /// which together name one flight. The cabin, the passengers and the price
    /// are left out on purpose: they belong to the search and to the offer's
    /// price, which a booking checks separately. The id is a hash, so it is
    /// safe in a URL and cannot be taken apart to read a provider or a flight
    /// number from it.
    /// </remarks>
    public string Id { get; }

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

    /// <summary>
    /// The first 8 bytes of a SHA-256 hash of the provider, the flight number
    /// and the departure in UTC. Unlike <see cref="string.GetHashCode()"/>, it
    /// does not change from one process to the next, and the same instant
    /// written with another UTC offset gives the same id.
    /// </summary>
    private static string IdentityOf(string provider, string flightNumber, DateTimeOffset departure)
    {
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{provider}\n{flightNumber}\n{departure.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}");

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 8));
    }
}
