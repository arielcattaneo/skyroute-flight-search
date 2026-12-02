using Microsoft.Extensions.Logging;
using SkyRoute.Application.Search;
using SkyRoute.Domain.Bookings;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Application.Bookings;

/// <summary>
/// Books a flight offer. The offer is never taken from the client: it is found
/// again by running the search it came from, so the route, the times and the
/// price are always the providers' own.
/// </summary>
/// <remarks>
/// Each step answers one question, and the caller turns each answer into its
/// own response. <see cref="FindOfferAsync"/> says whether the offer is still
/// there; the caller compares its total with the one the traveller agreed to;
/// <see cref="BookAsync"/> books it. The guards inside throw only when a caller
/// skipped one of those checks, which is a programming error.
/// </remarks>
public sealed class BookingService(
    FlightSearchService search,
    IBookingRepository repository,
    TimeProvider timeProvider,
    ILogger<BookingService> logger)
{
    /// <summary>How many references are drawn before giving up, if each one is already taken.</summary>
    public const int MaxReferenceAttempts = 5;

    /// <summary>Runs the search again and finds the offer with the given id in it.</summary>
    /// <param name="criteria">The search the offer came from.</param>
    /// <param name="offerId">The offer's <see cref="FlightOffer.Id"/>.</param>
    /// <param name="cancellationToken">Cancelled when the caller gives up.</param>
    /// <returns>
    /// The offer, priced now by its provider, or <see langword="null"/> when it
    /// is no longer offered: the flight has departed, its provider failed or did
    /// not answer in time, or no offer ever had that id.
    /// </returns>
    public async Task<FlightOffer?> FindOfferAsync(
        FlightSearchCriteria criteria,
        string offerId,
        CancellationToken cancellationToken)
    {
        var result = await search.SearchAsync(criteria, cancellationToken);

        // The whole id is compared, and nothing else: no provider is named.
        return result.Offers.FirstOrDefault(offer => offer.Id == offerId);
    }

    /// <summary>Books an offer for the travellers, at the offer's price.</summary>
    /// <param name="offer">An offer found by <see cref="FindOfferAsync"/>.</param>
    /// <param name="agreedTotal">The total the traveller saw and confirmed; it must be the offer's total.</param>
    /// <param name="travellers">One per passenger the offer is priced for.</param>
    /// <param name="contactEmail">Where to reach the travellers.</param>
    /// <param name="cancellationToken">Cancelled when the caller gives up.</param>
    /// <returns>The booking, stored, with a reference no other booking has.</returns>
    /// <exception cref="ArgumentException">
    /// The agreed total is not the offer's total, or the travellers break a
    /// booking rule (see <see cref="Booking"/>).
    /// </exception>
    /// <exception cref="InvalidOperationException">No free reference was found.</exception>
    public async Task<Booking> BookAsync(
        FlightOffer offer,
        decimal agreedTotal,
        IReadOnlyList<Traveller> travellers,
        string contactEmail,
        CancellationToken cancellationToken)
    {
        if (agreedTotal != offer.Price.Total)
        {
            throw new ArgumentException(
                $"The traveller agreed to {agreedTotal}, but the offer costs {offer.Price.Total}.",
                nameof(agreedTotal));
        }

        var bookedAt = timeProvider.GetUtcNow();

        for (var attempt = 0; attempt < MaxReferenceAttempts; attempt++)
        {
            var booking = new Booking(BookingReference.NewRandom(), offer, travellers, contactEmail, bookedAt);

            if (await repository.TryAddAsync(booking, cancellationToken))
            {
                // The booking and the flight, never the travellers: no name,
                // no document number, no email address.
                logger.LogInformation(
                    "Booked {Reference}: offer {OfferId}, {Provider} {FlightNumber}, passengers: {Passengers}, total: {Total} {Currency}.",
                    booking.Reference.Value,
                    offer.Id,
                    offer.Provider,
                    offer.FlightNumber,
                    offer.Price.Passengers,
                    offer.Price.Total,
                    OfferPrice.Currency);

                return booking;
            }
        }

        throw new InvalidOperationException(
            $"No free booking reference was found in {MaxReferenceAttempts} attempts.");
    }

    /// <summary>Finds a booking by its reference.</summary>
    /// <returns>The booking, or <see langword="null"/> when no booking has that reference.</returns>
    public Task<Booking?> FindAsync(BookingReference reference, CancellationToken cancellationToken) =>
        repository.FindAsync(reference, cancellationToken);
}
