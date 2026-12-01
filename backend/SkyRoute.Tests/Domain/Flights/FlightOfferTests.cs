using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Domain.Flights;

public sealed class FlightOfferTests
{
    private static readonly InMemoryAirportCatalog Catalog = new();
    private static readonly Route EzeMad = new(Catalog.Find("EZE")!, Catalog.Find("MAD")!);
    private static readonly DateTimeOffset Departure = new(2026, 12, 15, 21, 30, 0, TimeSpan.FromHours(-3));

    private static FlightOffer Offer(
        string provider = "GlobalAir",
        string flightNumber = "GA6933",
        DateTimeOffset? departure = null,
        CabinClass cabin = CabinClass.Economy,
        int passengers = 3)
    {
        var leaves = departure ?? Departure;

        return new FlightOffer(
            provider,
            flightNumber,
            EzeMad,
            leaves,
            leaves.AddMinutes(740),
            cabin,
            new OfferPrice(1526.63m, passengers));
    }

    [Fact]
    public void The_id_is_16_lowercase_hexadecimal_characters()
    {
        Assert.Matches("^[0-9a-f]{16}$", Offer().Id);
    }

    [Fact]
    public void The_id_is_the_start_of_a_sha256_of_provider_flight_number_and_departure_in_utc()
    {
        // printf 'GlobalAir\nGA6933\n2026-12-16T00:30:00Z' | sha256sum | cut -c1-16
        Assert.Equal("8fda0d66a43e3db0", Offer().Id);
    }

    [Fact]
    public void The_same_flight_gets_the_same_id()
    {
        Assert.Equal(Offer().Id, Offer().Id);
    }

    [Fact]
    public void The_same_instant_with_another_offset_gives_the_same_id()
    {
        Assert.Equal(Offer().Id, Offer(departure: Departure.ToUniversalTime()).Id);
    }

    [Fact]
    public void The_id_names_the_flight_not_the_cabin_or_the_passengers()
    {
        Assert.Equal(Offer().Id, Offer(cabin: CabinClass.FirstClass, passengers: 1).Id);
    }

    [Fact]
    public void Another_provider_flight_number_or_departure_gives_another_id()
    {
        var ids = new[]
        {
            Offer().Id,
            Offer(provider: "BudgetWings").Id,
            Offer(flightNumber: "GA6932").Id,
            Offer(departure: Departure.AddMinutes(1)).Id,
        };

        Assert.Equal(ids.Length, ids.Distinct().Count());
    }
}
