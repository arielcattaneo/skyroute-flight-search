using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Api.Contracts;

/// <summary>A bookable flight, priced for the passengers searched.</summary>
/// <param name="Id">Identifies the flight: 16 hexadecimal characters, the same in every search. A booking names the offer it is for with it.</param>
/// <param name="Provider">Name of the airline provider that offers the flight.</param>
/// <param name="FlightNumber">Flight number, for example "GA4521".</param>
/// <param name="Origin">IATA code of the departure airport.</param>
/// <param name="Destination">IATA code of the arrival airport.</param>
/// <param name="DepartureTime">Departure, in the origin airport's local time, with its UTC offset.</param>
/// <param name="ArrivalTime">Arrival, in the destination airport's local time, with its UTC offset.</param>
/// <param name="DurationMinutes">Flight duration in minutes, measured between the two instants.</param>
/// <param name="CabinClass">Cabin class the price is for.</param>
/// <param name="Price">Per-passenger and total price.</param>
/// <param name="RequiredDocument">The document every traveller needs to book this flight: Passport on an international route, NationalId on a domestic one. Decided by the server from the route.</param>
public sealed record FlightOfferResponse(
    string Id,
    string Provider,
    string FlightNumber,
    string Origin,
    string Destination,
    DateTimeOffset DepartureTime,
    DateTimeOffset ArrivalTime,
    int DurationMinutes,
    CabinClass CabinClass,
    PriceResponse Price,
    TravelDocumentType RequiredDocument)
{
    /// <summary>Maps a domain offer to its API shape.</summary>
    public static FlightOfferResponse From(FlightOffer offer) =>
        new(
            offer.Id,
            offer.Provider,
            offer.FlightNumber,
            offer.Route.Origin.Code,
            offer.Route.Destination.Code,
            offer.Departure,
            offer.Arrival,
            (int)Math.Round(offer.Duration.TotalMinutes),
            offer.Cabin,
            PriceResponse.From(offer.Price),
            offer.Route.RequiredDocument);
}
