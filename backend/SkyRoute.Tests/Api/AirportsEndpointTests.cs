using System.Net;
using System.Net.Http.Json;
using SkyRoute.Api.Contracts;

namespace SkyRoute.Tests.Api;

public sealed class AirportsEndpointTests(SkyRouteApiFactory factory) : IClassFixture<SkyRouteApiFactory>
{
    [Fact]
    public async Task Lists_at_least_six_airports_in_at_least_two_countries()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/airports");
        var airports = await response.Content.ReadFromJsonAsync<List<AirportResponse>>(ApiJson.Options);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(airports);
        Assert.True(airports.Count >= 6);
        Assert.True(airports.Select(airport => airport.CountryCode).Distinct().Count() >= 2);
        Assert.Contains(new AirportResponse(
            "EZE", "Ministro Pistarini International Airport", "Buenos Aires", "AR", "Argentina"), airports);
    }
}
