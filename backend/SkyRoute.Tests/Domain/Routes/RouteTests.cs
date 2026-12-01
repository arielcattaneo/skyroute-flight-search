using SkyRoute.Domain.Routes;
using SkyRoute.Domain.Travellers;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Domain.Routes;

public sealed class RouteTests
{
    private readonly InMemoryAirportCatalog catalog = new();

    private Route Route(string origin, string destination) =>
        new(catalog.Find(origin)!, catalog.Find(destination)!);

    [Theory]
    [InlineData("EZE", "COR")]
    [InlineData("COR", "USH")]
    [InlineData("MDZ", "EZE")]
    public void Airports_in_the_same_country_make_a_domestic_route(string origin, string destination)
    {
        Assert.Equal(RouteKind.Domestic, Route(origin, destination).Kind);
    }

    [Theory]
    [InlineData("EZE", "MAD")]
    [InlineData("GRU", "JFK")]
    [InlineData("MDZ", "SCL")] // under 200 km, and still international
    public void Airports_in_different_countries_make_an_international_route(string origin, string destination)
    {
        Assert.Equal(RouteKind.International, Route(origin, destination).Kind);
    }

    [Theory]
    [InlineData("EZE", "COR")]
    [InlineData("COR", "USH")]
    [InlineData("MDZ", "EZE")]
    public void A_domestic_route_requires_a_national_id(string origin, string destination)
    {
        Assert.Equal(TravelDocumentType.NationalId, Route(origin, destination).RequiredDocument);
    }

    [Theory]
    [InlineData("EZE", "MAD")]
    [InlineData("GRU", "JFK")]
    [InlineData("MDZ", "SCL")]
    public void An_international_route_requires_a_passport(string origin, string destination)
    {
        Assert.Equal(TravelDocumentType.Passport, Route(origin, destination).RequiredDocument);
    }

    [Theory]
    [InlineData("EZE", "MAD", 10_085)]
    [InlineData("MAD", "JFK", 5_762)]
    [InlineData("EZE", "COR", 656)]
    [InlineData("MDZ", "SCL", 196)]
    public void Distance_is_the_great_circle_distance_in_whole_kilometres(
        string origin, string destination, int expectedKm)
    {
        Assert.Equal(expectedKm, Route(origin, destination).DistanceKm);
    }

    [Fact]
    public void Distance_is_the_same_in_both_directions()
    {
        Assert.Equal(Route("EZE", "JFK").DistanceKm, Route("JFK", "EZE").DistanceKm);
    }

    [Fact]
    public void Rejects_a_route_from_an_airport_to_itself()
    {
        var airport = catalog.Find("EZE")!;

        Assert.Throws<ArgumentException>(() => new Route(airport, airport));
    }
}
