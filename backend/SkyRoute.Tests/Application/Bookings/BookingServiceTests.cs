using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkyRoute.Application.Bookings;
using SkyRoute.Application.Providers;
using SkyRoute.Application.Search;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Travellers;
using SkyRoute.Infrastructure.Airports;
using SkyRoute.Tests.TestDoubles;

namespace SkyRoute.Tests.Application.Bookings;

public sealed class BookingServiceTests
{
    private static readonly InMemoryAirportCatalog Catalog = new();

    // Noon in Buenos Aires on 1 December 2026.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Tomorrow = Now.AddDays(1);

    private static readonly FlightSearchCriteria Criteria =
        new(Catalog.Find("EZE")!, Catalog.Find("MAD")!, new DateOnly(2026, 12, 2), 2, CabinClass.Economy);

    private static readonly Traveller[] TwoTravellers =
    [
        new("Passenger One", TravelDocument.Create(TravelDocumentType.Passport, "AB100001")),
        new("Passenger Two", TravelDocument.Create(TravelDocumentType.Passport, "AB100002")),
    ];

    private static BookingService Service(
        IBookingRepository repository,
        DateTimeOffset now,
        params IFlightProvider[] providers)
    {
        var clock = new FixedTimeProvider(now);
        var search = new FlightSearchService(
            providers,
            Options.Create(new FlightSearchOptions { ProviderTimeout = TimeSpan.FromMilliseconds(200) }),
            clock,
            NullLogger<FlightSearchService>.Instance);

        return new BookingService(search, repository, clock, NullLogger<BookingService>.Instance);
    }

    private static BookingService Service(IBookingRepository repository, params IFlightProvider[] providers) =>
        Service(repository, Now, providers);

    /// <summary>The offers a traveller saw in a first search, at <see cref="Now"/>.</summary>
    private static async Task<IReadOnlyList<FlightOffer>> OffersSeen(params IFlightProvider[] providers)
    {
        var search = new FlightSearchService(
            providers,
            Options.Create(new FlightSearchOptions { ProviderTimeout = TimeSpan.FromSeconds(1) }),
            new FixedTimeProvider(Now),
            NullLogger<FlightSearchService>.Instance);

        return (await search.SearchAsync(Criteria, CancellationToken.None)).Offers;
    }

    private static async Task<FlightOffer> FirstOffer(params IFlightProvider[] providers) =>
        (await OffersSeen(providers))[0];

    [Fact]
    public async Task Finds_the_offer_again_by_its_id()
    {
        var providers = new IFlightProvider[]
        {
            new AnsweringProvider("Alpha", Tomorrow, Tomorrow.AddHours(3)),
            new AnsweringProvider("Beta", Tomorrow.AddHours(1)),
        };
        var wanted = (await OffersSeen(providers))[2];

        var found = await Service(new RecordingBookingRepository(), providers)
            .FindOfferAsync(Criteria, wanted.Id, CancellationToken.None);

        Assert.NotNull(found);
        Assert.Equal((wanted.Id, wanted.Provider, wanted.FlightNumber), (found.Id, found.Provider, found.FlightNumber));
        Assert.Equal(wanted.Price, found.Price);
    }

    [Fact]
    public async Task Finds_nothing_once_the_flight_has_departed()
    {
        var provider = new AnsweringProvider("Alpha", Tomorrow);
        var offer = await FirstOffer(provider);

        var found = await Service(new RecordingBookingRepository(), Tomorrow.AddMinutes(1), provider)
            .FindOfferAsync(Criteria, offer.Id, CancellationToken.None);

        Assert.Null(found);
    }

    [Fact]
    public async Task Finds_nothing_when_its_provider_fails_or_does_not_answer()
    {
        var offer = await FirstOffer(new AnsweringProvider("Alpha", Tomorrow));

        Assert.Null(await Service(new RecordingBookingRepository(), new FailingProvider("Alpha"))
            .FindOfferAsync(Criteria, offer.Id, CancellationToken.None));
        Assert.Null(await Service(new RecordingBookingRepository(), new SilentProvider("Alpha"))
            .FindOfferAsync(Criteria, offer.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Finds_nothing_for_an_id_no_offer_has()
    {
        var found = await Service(new RecordingBookingRepository(), new AnsweringProvider("Alpha", Tomorrow))
            .FindOfferAsync(Criteria, "0000000000000000", CancellationToken.None);

        Assert.Null(found);
    }

    [Fact]
    public async Task Books_at_the_offer_price_and_can_find_the_booking_again()
    {
        var provider = new AnsweringProvider("Alpha", Tomorrow);
        var offer = await FirstOffer(provider);
        var repository = new RecordingBookingRepository();
        var service = Service(repository, provider);

        var booking = await service.BookAsync(
            offer, offer.Price.Total, TwoTravellers, "traveller@example.com", CancellationToken.None);

        Assert.Same(offer, booking.Offer);
        Assert.Equal(Now, booking.BookedAt);
        Assert.Equal(["Passenger One", "Passenger Two"], booking.Travellers.Select(t => t.FullName));
        Assert.Same(booking, Assert.Single(repository.Added));
        Assert.Same(booking, await service.FindAsync(booking.Reference, CancellationToken.None));
    }

    [Fact]
    public async Task Draws_another_reference_when_the_first_is_taken()
    {
        var offer = await FirstOffer(new AnsweringProvider("Alpha", Tomorrow));
        var repository = new RecordingBookingRepository(referencesTaken: 1);

        var booking = await Service(repository).BookAsync(
            offer, offer.Price.Total, TwoTravellers, "traveller@example.com", CancellationToken.None);

        Assert.Equal(2, repository.Attempts);
        Assert.Same(booking, Assert.Single(repository.Added));
    }

    [Fact]
    public async Task Gives_up_when_every_reference_drawn_is_taken()
    {
        var offer = await FirstOffer(new AnsweringProvider("Alpha", Tomorrow));
        var repository = new RecordingBookingRepository(referencesTaken: BookingService.MaxReferenceAttempts);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(repository).BookAsync(
            offer, offer.Price.Total, TwoTravellers, "traveller@example.com", CancellationToken.None));
        Assert.Equal(BookingService.MaxReferenceAttempts, repository.Attempts);
        Assert.Empty(repository.Added);
    }

    [Fact]
    public async Task Refuses_a_total_the_traveller_did_not_agree_to_without_storing_anything()
    {
        var offer = await FirstOffer(new AnsweringProvider("Alpha", Tomorrow));
        var repository = new RecordingBookingRepository();

        // The per-passenger price is not the total: two passengers at 100.00 cost 200.00.
        await Assert.ThrowsAsync<ArgumentException>(() => Service(repository).BookAsync(
            offer, offer.Price.PerPassenger, TwoTravellers, "traveller@example.com", CancellationToken.None));
        Assert.Equal(0, repository.Attempts);
    }
}
