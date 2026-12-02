using SkyRoute.Domain.Bookings;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Api.Contracts;

/// <summary>A confirmed booking.</summary>
/// <param name="Reference">The code to quote to find the booking: six upper-case letters and digits.</param>
/// <param name="Offer">The flight booked, with the price the booking costs.</param>
/// <param name="Travellers">One per passenger, in the order given.</param>
/// <param name="ContactEmail">Where to reach the travellers about the booking.</param>
/// <param name="BookedAt">When the booking was made, in UTC.</param>
public sealed record BookingResponse(
    string Reference,
    FlightOfferResponse Offer,
    IReadOnlyList<TravellerResponse> Travellers,
    string ContactEmail,
    DateTimeOffset BookedAt)
{
    /// <summary>Maps a domain booking to its API shape.</summary>
    public static BookingResponse From(Booking booking) =>
        new(
            booking.Reference.Value,
            FlightOfferResponse.From(booking.Offer),
            booking.Travellers.Select(TravellerResponse.From).ToList(),
            booking.ContactEmail,
            booking.BookedAt);
}

/// <summary>One person flying on a booking.</summary>
/// <param name="FullName">The name as given, trimmed.</param>
/// <param name="DocumentType">The document the traveller flies with.</param>
/// <param name="DocumentNumber">The document number, normalised: no spaces, dots or hyphens, letters in upper case.</param>
public sealed record TravellerResponse(string FullName, TravelDocumentType DocumentType, string DocumentNumber)
{
    /// <summary>Maps a domain traveller to its API shape.</summary>
    public static TravellerResponse From(Traveller traveller) =>
        new(traveller.FullName, traveller.Document.Type, traveller.Document.Number);
}
