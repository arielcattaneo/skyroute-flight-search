using SkyRoute.Domain.Bookings;

namespace SkyRoute.Application.Bookings;

/// <summary>
/// Port: where bookings are kept. The implementation is an adapter in the
/// infrastructure layer; today an in-memory store, a database tomorrow.
/// Async because a real store is a remote call.
/// </summary>
public interface IBookingRepository
{
    /// <summary>Stores a booking, unless its reference is already taken.</summary>
    /// <returns>
    /// <see langword="true"/> when the booking was stored; <see langword="false"/>
    /// when another booking already has its reference, in which case nothing
    /// was stored.
    /// </returns>
    Task<bool> TryAddAsync(Booking booking, CancellationToken cancellationToken);

    /// <summary>Finds a booking by its reference.</summary>
    /// <returns>The booking, or <see langword="null"/> when no booking has that reference.</returns>
    Task<Booking?> FindAsync(BookingReference reference, CancellationToken cancellationToken);
}
