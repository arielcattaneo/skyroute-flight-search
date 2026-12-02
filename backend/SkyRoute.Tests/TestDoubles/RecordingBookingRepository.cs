using SkyRoute.Application.Bookings;
using SkyRoute.Domain.Bookings;

namespace SkyRoute.Tests.TestDoubles;

/// <summary>
/// Keeps bookings in a list and counts every attempt to store one. It can
/// pretend that the first few references drawn are already taken.
/// </summary>
public sealed class RecordingBookingRepository(int referencesTaken = 0) : IBookingRepository
{
    private int rejectionsLeft = referencesTaken;

    /// <summary>Every booking stored, in order.</summary>
    public List<Booking> Added { get; } = [];

    /// <summary>How many times a booking was offered to the store, stored or not.</summary>
    public int Attempts { get; private set; }

    public Task<bool> TryAddAsync(Booking booking, CancellationToken cancellationToken)
    {
        Attempts++;

        if (rejectionsLeft > 0)
        {
            rejectionsLeft--;
            return Task.FromResult(false);
        }

        Added.Add(booking);
        return Task.FromResult(true);
    }

    public Task<Booking?> FindAsync(BookingReference reference, CancellationToken cancellationToken) =>
        Task.FromResult(Added.FirstOrDefault(booking => booking.Reference == reference));
}
