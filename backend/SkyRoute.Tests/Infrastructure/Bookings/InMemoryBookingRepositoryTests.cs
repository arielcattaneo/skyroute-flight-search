using SkyRoute.Infrastructure.Bookings;
using SkyRoute.Tests.TestDoubles;

namespace SkyRoute.Tests.Infrastructure.Bookings;

public sealed class InMemoryBookingRepositoryTests
{
    private readonly InMemoryBookingRepository repository = new();

    [Fact]
    public async Task Finds_a_booking_it_stored()
    {
        var booking = SampleBookings.OneToMadrid();

        Assert.True(await repository.TryAddAsync(booking, CancellationToken.None));
        Assert.Same(booking, await repository.FindAsync(SampleBookings.Reference("K7M2QP"), CancellationToken.None));
    }

    [Fact]
    public async Task Refuses_a_second_booking_with_the_same_reference_and_keeps_the_first()
    {
        var first = SampleBookings.OneToMadrid();
        await repository.TryAddAsync(first, CancellationToken.None);

        Assert.False(await repository.TryAddAsync(SampleBookings.OneToMadrid(), CancellationToken.None));
        Assert.Same(first, await repository.FindAsync(first.Reference, CancellationToken.None));
    }

    [Fact]
    public async Task Finds_nothing_for_an_unknown_reference()
    {
        await repository.TryAddAsync(SampleBookings.OneToMadrid(), CancellationToken.None);

        Assert.Null(await repository.FindAsync(SampleBookings.Reference("ZZZZZZ"), CancellationToken.None));
    }

    [Fact]
    public async Task Of_many_bookings_racing_for_one_reference_exactly_one_is_stored()
    {
        var bookings = Enumerable.Range(0, 50).Select(_ => SampleBookings.OneToMadrid()).ToList();

        var stored = await Task.WhenAll(bookings.Select(booking =>
            Task.Run(() => repository.TryAddAsync(booking, CancellationToken.None))));

        Assert.Single(stored, added => added);
    }
}
