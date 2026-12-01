using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Tests.Infrastructure.Airports;

public sealed class InMemoryAirportCatalogTests
{
    private readonly InMemoryAirportCatalog catalog = new();

    [Fact]
    public void Has_at_least_six_airports_in_at_least_two_countries()
    {
        Assert.True(catalog.All.Count >= 6);
        Assert.True(catalog.All.Select(airport => airport.CountryCode).Distinct().Count() >= 2);
    }

    [Fact]
    public void Airport_codes_are_unique()
    {
        var codes = catalog.All.Select(airport => airport.Code).ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Fact]
    public void Offers_both_domestic_and_international_routes()
    {
        var kinds = (
            from origin in catalog.All
            from destination in catalog.All
            where origin != destination
            select new Route(origin, destination).Kind).Distinct();

        Assert.Equivalent(new[] { RouteKind.Domestic, RouteKind.International }, kinds);
    }

    [Theory]
    [InlineData("EZE")]
    [InlineData("eze")]
    [InlineData("Eze")]
    public void Finds_an_airport_by_code_ignoring_case(string code)
    {
        var airport = catalog.Find(code);

        Assert.NotNull(airport);
        Assert.Equal("EZE", airport.Code);
    }

    [Fact]
    public void Returns_null_for_an_unknown_code()
    {
        Assert.Null(catalog.Find("XXX"));
    }
}
