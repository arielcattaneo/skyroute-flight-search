using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SkyRoute.Api.Contracts;
using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Application.Search;

namespace SkyRoute.Tests.Api;

public sealed class FlightSearchEndpointTests(SkyRouteApiFactory factory) : IClassFixture<SkyRouteApiFactory>
{
    private const string ValidQuery =
        "origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy";

    private async Task<(HttpStatusCode Status, string Body)> Search(string query)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync($"/api/flights/search?{query}");

        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<FlightSearchResponse> SearchOk(string query)
    {
        var (status, body) = await Search(query);

        Assert.Equal(HttpStatusCode.OK, status);
        return JsonSerializer.Deserialize<FlightSearchResponse>(body, ApiJson.Options)!;
    }

    [Fact]
    public async Task Returns_offers_from_every_provider_with_their_outcome()
    {
        var registered = factory.Services.GetServices<IFlightProvider>().Select(provider => provider.Name).ToList();

        var result = await SearchOk(ValidQuery);

        // The airlines come from the registrations, so adding one changes no
        // test here; how many flights each one has is pinned in its own tests.
        // Removing one of the airlines the system ships with still fails.
        Assert.Equal(registered, result.Providers.Select(provider => provider.Provider));
        Assert.Contains("GlobalAir", registered);
        Assert.Contains("BudgetWings", registered);
        Assert.All(result.Providers, provider =>
        {
            Assert.Equal(ProviderStatus.Succeeded, provider.Status);
            Assert.True(provider.OfferCount > 0, $"{provider.Provider} returned no offers.");
            Assert.Equal(provider.OfferCount, result.Offers.Count(offer => offer.Provider == provider.Provider));
        });
        Assert.Equal(result.Providers.Sum(provider => provider.OfferCount), result.Offers.Count);
    }

    [Fact]
    public async Task Every_offer_carries_a_total_that_is_the_per_passenger_price_times_the_passengers()
    {
        var result = await SearchOk(ValidQuery);

        Assert.All(result.Offers, offer =>
        {
            Assert.Equal(3, offer.Price.Passengers);
            Assert.Equal(offer.Price.PerPassenger * 3, offer.Price.Total);
            Assert.Equal("USD", offer.Price.Currency);
            Assert.Equal(CabinClass.Economy, offer.CabinClass);
        });
    }

    [Fact]
    public async Task Times_are_local_to_each_airport_and_the_duration_comes_from_the_instants()
    {
        var result = await SearchOk(ValidQuery);

        Assert.All(result.Offers, offer =>
        {
            Assert.Equal(TimeSpan.FromHours(-3), offer.DepartureTime.Offset);
            Assert.Equal(TimeSpan.FromHours(1), offer.ArrivalTime.Offset);
            Assert.Equal((offer.ArrivalTime - offer.DepartureTime).TotalMinutes, offer.DurationMinutes);
        });
    }

    [Fact]
    public async Task Money_and_enums_travel_as_exact_numbers_and_names()
    {
        var (_, body) = await Search(ValidQuery);

        // GlobalAir's 21:30 departure: 1,526.63 per passenger, 4,579.89 for three.
        Assert.Contains(
            "\"departureTime\":\"2026-12-15T21:30:00-03:00\",\"arrivalTime\":\"2026-12-16T13:50:00+01:00\"," +
            "\"durationMinutes\":740,\"cabinClass\":\"Economy\"," +
            "\"price\":{\"perPassenger\":1526.63,\"passengers\":3,\"total\":4579.89,\"currency\":\"USD\"}",
            body);
        Assert.Contains("\"status\":\"Succeeded\"", body);
    }

    [Fact]
    public async Task Every_offer_carries_its_own_stable_id()
    {
        var (_, body) = await Search(ValidQuery);
        var result = JsonSerializer.Deserialize<FlightSearchResponse>(body, ApiJson.Options)!;

        // GlobalAir GA6933 at 21:30 in Buenos Aires: see FlightOfferTests.
        Assert.Contains("{\"id\":\"8fda0d66a43e3db0\",\"provider\":\"GlobalAir\",\"flightNumber\":\"GA6933\"", body);
        Assert.All(result.Offers, offer => Assert.Matches("^[0-9a-f]{16}$", offer.Id));
        Assert.Equal(result.Offers.Count, result.Offers.Select(offer => offer.Id).Distinct().Count());
        Assert.Equal(result.Offers.Select(offer => offer.Id), (await SearchOk(ValidQuery)).Offers.Select(offer => offer.Id));
    }

    [Theory]
    [InlineData("EZE", "MAD", "Passport")]
    [InlineData("MDZ", "SCL", "Passport")]
    [InlineData("EZE", "COR", "NationalId")]
    public async Task Every_offer_says_which_document_its_route_requires(
        string origin, string destination, string document)
    {
        var (_, body) = await Search(
            $"origin={origin}&destination={destination}&departureDate=2026-12-15&passengers=1&cabinClass=Economy");
        var offers = JsonDocument.Parse(body).RootElement.GetProperty("offers").EnumerateArray().ToList();

        Assert.NotEmpty(offers);
        Assert.All(offers, offer => Assert.Equal(document, offer.GetProperty("requiredDocument").GetString()));
    }

    [Fact]
    public async Task Airport_codes_are_accepted_in_any_case()
    {
        var result = await SearchOk("origin=eze&destination=Mad&departureDate=2026-12-15&passengers=1&cabinClass=economy");

        Assert.All(result.Offers, offer => Assert.Equal(("EZE", "MAD"), (offer.Origin, offer.Destination)));
    }

    [Fact]
    public async Task Today_is_judged_at_the_origin_airport()
    {
        // At the fixed clock it is still 1 December in Buenos Aires, at 22:00,
        // after every departure of the day: valid, with no flights left.
        var fromBuenosAires = await SearchOk(
            "origin=EZE&destination=MAD&departureDate=2026-12-01&passengers=1&cabinClass=Economy");

        Assert.Empty(fromBuenosAires.Offers);
        Assert.All(fromBuenosAires.Providers, provider =>
            Assert.Equal((ProviderStatus.Succeeded, 0), (provider.Status, provider.OfferCount)));

        // In Madrid it is already 2 December, so 1 December is in the past.
        var (status, body) = await Search(
            "origin=MAD&destination=EZE&departureDate=2026-12-01&passengers=1&cabinClass=Economy");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("departureDate", Errors(body).Keys);
    }

    [Fact]
    public async Task Accepts_a_departure_date_up_to_365_days_ahead()
    {
        // Today is 1 December 2026 in Buenos Aires.
        await SearchOk("origin=EZE&destination=COR&departureDate=2027-12-01&passengers=1&cabinClass=Economy");
    }

    [Theory]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=0&cabinClass=Economy", "passengers")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=10&cabinClass=Economy", "passengers")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=two&cabinClass=Economy", "passengers")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&cabinClass=Economy", "passengers")]
    [InlineData("origin=XXX&destination=MAD&departureDate=2026-12-15&passengers=1&cabinClass=Economy", "origin")]
    [InlineData("destination=MAD&departureDate=2026-12-15&passengers=1&cabinClass=Economy", "origin")]
    [InlineData("origin=EZE&destination=XXX&departureDate=2026-12-15&passengers=1&cabinClass=Economy", "destination")]
    [InlineData("origin=EZE&destination=eze&departureDate=2026-12-15&passengers=1&cabinClass=Economy", "destination")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-11-30&passengers=1&cabinClass=Economy", "departureDate")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2027-12-02&passengers=1&cabinClass=Economy", "departureDate")]
    [InlineData("origin=EZE&destination=MAD&departureDate=someday&passengers=1&cabinClass=Economy", "departureDate")]
    [InlineData("origin=EZE&destination=MAD&passengers=1&cabinClass=Economy", "departureDate")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=1&cabinClass=Premium", "cabinClass")]
    [InlineData("origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=1", "cabinClass")]
    public async Task Rejects_an_invalid_search_with_one_message_for_the_parameter_at_fault(string query, string parameter)
    {
        var (status, body) = await Search(query);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        var errors = Errors(body);
        Assert.Equal([parameter], errors.Keys);
        Assert.Single(errors[parameter]);
    }

    [Fact]
    public async Task An_invalid_search_is_answered_with_problem_details()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(
            "/api/flights/search?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=0&cabinClass=Economy");

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(400, problem?.Status);
    }

    private static IDictionary<string, string[]> Errors(string body) =>
        JsonSerializer.Deserialize<ValidationProblemDetails>(body, ApiJson.Options)!.Errors;
}
