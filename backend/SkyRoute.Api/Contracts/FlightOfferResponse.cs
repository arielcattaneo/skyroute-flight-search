using SkyRoute.Domain.Flights;

namespace SkyRoute.Api.Contracts;

/// <summary>A bookable flight, priced for the passengers searched.</summary>
/// <param name="Provider">Name of the airline provider that offers the flight.</param>
/// <param name="FlightNumber">Flight number, for example "GA4521".</param>
/// <param name="Origin">IATA code of the departure airport.</param>
/// <param name="Destination">IATA code of the arrival airport.</param>
/// <param name="DepartureTime">Departure, in the origin airport's local time, with its UTC offset.</param>
/// <param name="ArrivalTime">Arrival, in the destination airport's local time, with its UTC offset.</param>
/// <param name="DurationMinutes">Flight duration in minutes, measured between the two instants.</param>
/// <param name="CabinClass">Cabin class the price is for.</param>
/// <param name="Price">Per-passenger and total price.</param>
public sealed record FlightOfferResponse(
    string Provider,
    string FlightNumber,
    string Origin,
    string Destination,
    DateTimeOffset DepartureTime,
    DateTimeOffset ArrivalTime,
    int DurationMinutes,
    CabinClass CabinClass,
    PriceResponse Price)
{
    /// <summary>Maps a domain offer to its API shape.</summary>
    public static FlightOfferResponse From(FlightOffer offer) =>
        new(
            offer.Provider,
            offer.FlightNumber,
            offer.Route.Origin.Code,
            offer.Route.Destination.Code,
            offer.Departure,
            offer.Arrival,
            (int)Math.Round(offer.Duration.TotalMinutes),
            offer.Cabin,
            PriceResponse.From(offer.Price));
}
