using SkyRoute.Domain.Bookings;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Domain.Travellers;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.TestDoubles;

/// <summary>Ready-made bookings for tests that only need one to exist.</summary>
public static class SampleBookings
{
    private static readonly InMemoryAirportCatalog Catalog = new();

    /// <summary>The reference parsed from <paramref name="code"/>, which must be valid.</summary>
    public static BookingReference Reference(string code) =>
        BookingReference.TryParse(code, out var reference)
            ? reference
            : throw new ArgumentException($"'{code}' is not a booking reference.", nameof(code));

    /// <summary>One passenger from Buenos Aires to Madrid, with a passport.</summary>
    public static Booking OneToMadrid(string code = "K7M2QP")
    {
        var departure = new DateTimeOffset(2026, 12, 15, 21, 30, 0, TimeSpan.FromHours(-3));
        var offer = new FlightOffer(
            "GlobalAir",
            "GA6933",
            new Route(Catalog.Find("EZE")!, Catalog.Find("MAD")!),
            departure,
            departure.AddMinutes(740),
            CabinClass.Economy,
            new OfferPrice(1526.63m, 1));

        return new Booking(
            Reference(code),
            offer,
            [new Traveller("Passenger One", TravelDocument.Create(TravelDocumentType.Passport, "AB100001"))],
            "traveller@example.com",
            new DateTimeOffset(2026, 12, 2, 1, 0, 0, TimeSpan.Zero));
    }
}
