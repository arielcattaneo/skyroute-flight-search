using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Domain.Bookings;

/// <summary>
/// A confirmed booking: one flight offer, one traveller per passenger it was
/// priced for, and an email to reach them.
/// </summary>
/// <remarks>
/// The booking keeps no price of its own: it costs what the offer costs,
/// <see cref="FlightOffer.Price"/>, as calculated by the provider. The
/// constructor enforces the rules a booking must keep even if a caller forgot
/// to check them: as many travellers as passengers, and every traveller with
/// the document the route requires.
/// </remarks>
public sealed class Booking
{
    /// <summary>Creates a booking.</summary>
    /// <param name="reference">The code the traveller quotes to find the booking.</param>
    /// <param name="offer">The flight offer booked, priced for the travellers.</param>
    /// <param name="travellers">One per passenger the offer is priced for, in the order given.</param>
    /// <param name="contactEmail">Where to reach the travellers about the booking.</param>
    /// <param name="bookedAt">When the booking was made.</param>
    /// <exception cref="ArgumentException">
    /// The number of travellers is not the offer's passenger count, a traveller
    /// carries a document the route does not accept, or the email is blank.
    /// </exception>
    public Booking(
        BookingReference reference,
        FlightOffer offer,
        IReadOnlyList<Traveller> travellers,
        string contactEmail,
        DateTimeOffset bookedAt)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(travellers);
        ArgumentException.ThrowIfNullOrWhiteSpace(contactEmail);

        if (travellers.Count != offer.Price.Passengers)
        {
            throw new ArgumentException(
                $"The offer is priced for {offer.Price.Passengers} passengers, not {travellers.Count}.",
                nameof(travellers));
        }

        var required = offer.Route.RequiredDocument;
        if (travellers.Any(traveller => traveller.Document.Type != required))
        {
            throw new ArgumentException(
                $"Every traveller on {offer.Route} needs a {required} document.",
                nameof(travellers));
        }

        Reference = reference;
        Offer = offer;
        Travellers = travellers.ToList();
        ContactEmail = contactEmail;
        BookedAt = bookedAt;
    }

    /// <summary>The code the traveller quotes to find the booking.</summary>
    public BookingReference Reference { get; }

    /// <summary>The flight offer booked, with its price.</summary>
    public FlightOffer Offer { get; }

    /// <summary>One per passenger, in the order given.</summary>
    public IReadOnlyList<Traveller> Travellers { get; }

    /// <summary>Where to reach the travellers about the booking.</summary>
    public string ContactEmail { get; }

    /// <summary>When the booking was made.</summary>
    public DateTimeOffset BookedAt { get; }
}
