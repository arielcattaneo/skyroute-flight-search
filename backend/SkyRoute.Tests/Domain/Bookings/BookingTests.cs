using SkyRoute.Domain.Bookings;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Domain.Travellers;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Domain.Bookings;

public sealed class BookingTests
{
    private static readonly InMemoryAirportCatalog Catalog = new();
    private static readonly DateTimeOffset Departure = new(2026, 12, 15, 21, 30, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset BookedAt = new(2026, 12, 2, 1, 0, 0, TimeSpan.Zero);

    private static FlightOffer Offer(string origin, string destination, int passengers) =>
        new(
            "GlobalAir",
            "GA6933",
            new Route(Catalog.Find(origin)!, Catalog.Find(destination)!),
            Departure,
            Departure.AddHours(2),
            CabinClass.Economy,
            new OfferPrice(1526.63m, passengers));

    private static BookingReference Reference()
    {
        BookingReference.TryParse("K7M2QP", out var reference);
        return reference!;
    }

    private static Traveller WithPassport(string name, string number) =>
        new(name, TravelDocument.Create(TravelDocumentType.Passport, number));

    private static Traveller WithNationalId(string name, string number) =>
        new(name, TravelDocument.Create(TravelDocumentType.NationalId, number));

    private static List<Traveller> ThreeWithPassports() =>
    [
        WithPassport("Passenger One", "AB100001"),
        WithPassport("Passenger Two", "AB100002"),
        WithPassport("Passenger Three", "AB100003"),
    ];

    [Fact]
    public void Keeps_the_travellers_in_order_and_costs_what_the_offer_costs()
    {
        var offer = Offer("EZE", "MAD", 3);
        var travellers = ThreeWithPassports();

        var booking = new Booking(Reference(), offer, travellers, "traveller@example.com", BookedAt);

        Assert.Equal(["Passenger One", "Passenger Two", "Passenger Three"], booking.Travellers.Select(t => t.FullName));
        Assert.Same(offer, booking.Offer);
        Assert.Equal(4579.89m, booking.Offer.Price.Total);
        Assert.Equal(Reference(), booking.Reference);
        Assert.Equal("traveller@example.com", booking.ContactEmail);
        Assert.Equal(BookedAt, booking.BookedAt);
    }

    [Fact]
    public void Keeps_its_own_copy_of_the_travellers()
    {
        var travellers = ThreeWithPassports();
        var booking = new Booking(Reference(), Offer("EZE", "MAD", 3), travellers, "traveller@example.com", BookedAt);

        travellers.Clear();

        Assert.Equal(3, booking.Travellers.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Rejects_a_number_of_travellers_other_than_the_passengers_priced(int count)
    {
        var travellers = Enumerable.Range(1, count)
            .Select(index => WithPassport($"Passenger {index}", $"AB10000{index}"))
            .ToList();

        Assert.Throws<ArgumentException>(() =>
            new Booking(Reference(), Offer("EZE", "MAD", 3), travellers, "traveller@example.com", BookedAt));
    }

    [Fact]
    public void Rejects_a_passport_on_a_domestic_route()
    {
        Traveller[] travellers = [WithNationalId("Passenger One", "12345678"), WithPassport("Passenger Two", "AB100002")];

        Assert.Throws<ArgumentException>(() =>
            new Booking(Reference(), Offer("EZE", "COR", 2), travellers, "traveller@example.com", BookedAt));
    }

    [Fact]
    public void Rejects_a_national_id_on_an_international_route()
    {
        Traveller[] travellers = [WithNationalId("Passenger One", "12345678")];

        Assert.Throws<ArgumentException>(() =>
            new Booking(Reference(), Offer("EZE", "MAD", 1), travellers, "traveller@example.com", BookedAt));
    }

    [Fact]
    public void Accepts_national_ids_on_a_domestic_route()
    {
        Traveller[] travellers = [WithNationalId("Passenger One", "12345678"), WithNationalId("Passenger Two", "7654321")];

        var booking = new Booking(Reference(), Offer("EZE", "COR", 2), travellers, "traveller@example.com", BookedAt);

        Assert.All(booking.Travellers, t => Assert.Equal(TravelDocumentType.NationalId, t.Document.Type));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Rejects_a_blank_contact_email(string email)
    {
        Assert.Throws<ArgumentException>(() =>
            new Booking(Reference(), Offer("EZE", "MAD", 3), ThreeWithPassports(), email, BookedAt));
    }
}
