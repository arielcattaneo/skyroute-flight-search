using System.Collections.Concurrent;
using SkyRoute.Application.Bookings;
using SkyRoute.Domain.Bookings;

namespace SkyRoute.Infrastructure.Bookings;

/// <summary>
/// Keeps bookings in the process's memory, so they are gone when the API
/// stops. A database would be another adapter behind the same port.
/// </summary>
internal sealed class InMemoryBookingRepository : IBookingRepository
{
    private readonly ConcurrentDictionary<BookingReference, Booking> bookings = new();

    /// <inheritdoc />
    public Task<bool> TryAddAsync(Booking booking, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Atomic: of two bookings drawing the same reference at once, one wins.
        return Task.FromResult(bookings.TryAdd(booking.Reference, booking));
    }

    /// <inheritdoc />
    public Task<Booking?> FindAsync(BookingReference reference, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(bookings.GetValueOrDefault(reference));
    }
}
