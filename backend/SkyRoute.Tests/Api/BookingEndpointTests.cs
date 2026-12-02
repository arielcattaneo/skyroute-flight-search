using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SkyRoute.Api.Contracts;
using SkyRoute.Api.Controllers;
using SkyRoute.Application.Bookings;
using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Travellers;
using SkyRoute.Infrastructure.Airports;
using SkyRoute.Infrastructure.Providers;
using SkyRoute.Tests.TestDoubles;

namespace SkyRoute.Tests.Api;

public sealed class BookingEndpointTests(SkyRouteApiFactory factory) : IClassFixture<SkyRouteApiFactory>
{
    private const string Reference = "^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{6}$";

    // GlobalAir GA6933, EZE 21:30 to MAD on 15 December 2026, three passengers
    // in Economy: 1,526.63 each, 4,579.89 in total (FlightSearchEndpointTests).
    private const string Ga6933Id = "8fda0d66a43e3db0";

    private static JsonObject Search(
        string origin = "EZE",
        string destination = "MAD",
        string date = "2026-12-15",
        int passengers = 3) =>
        new()
        {
            ["origin"] = origin,
            ["destination"] = destination,
            ["departureDate"] = date,
            ["passengers"] = passengers,
            ["cabinClass"] = "Economy",
        };

    private static JsonObject Traveller(string fullName, string documentNumber) =>
        new() { ["fullName"] = fullName, ["documentNumber"] = documentNumber };

    /// <summary>A valid booking of GA6933 for three passengers with passports.</summary>
    private static JsonObject ToMadrid() =>
        new()
        {
            ["search"] = Search(),
            ["offerId"] = Ga6933Id,
            ["expectedTotal"] = 4579.89m,
            ["travellers"] = new JsonArray(
                Traveller("  Passenger One ", " ab-100.001 "),
                Traveller("Passenger Two", "AB100002"),
                Traveller("Passenger Three", "AB100003")),
            ["contactEmail"] = "traveller@example.com",
        };

    private async Task<HttpResponseMessage> Post(JsonNode body, WebApplicationFactoryLike? host = null)
    {
        using var client = (host?.CreateClient()) ?? factory.CreateClient();
        return await client.PostAsync(
            "/api/bookings",
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
    }

    private static async Task<IDictionary<string, string[]>> Errors(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return JsonSerializer.Deserialize<ValidationProblemDetails>(
            await response.Content.ReadAsStringAsync(), ApiJson.Options)!.Errors;
    }

    private static async Task<ProblemDetails> Problem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return JsonSerializer.Deserialize<ProblemDetails>(await response.Content.ReadAsStringAsync(), ApiJson.Options)!;
    }

    [Fact]
    public async Task Books_an_international_flight_at_the_server_price_with_passports()
    {
        using var response = await Post(ToMadrid());
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = JsonSerializer.Deserialize<BookingResponse>(body, ApiJson.Options)!;
        Assert.Matches(Reference, booking.Reference);
        Assert.Equal($"/api/bookings/{booking.Reference}", response.Headers.Location?.AbsolutePath);

        Assert.Contains(
            "\"price\":{\"perPassenger\":1526.63,\"passengers\":3,\"total\":4579.89,\"currency\":\"USD\"}," +
            "\"requiredDocument\":\"Passport\"",
            body);
        Assert.Equal(Ga6933Id, booking.Offer.Id);
        Assert.Equal(("GlobalAir", "GA6933"), (booking.Offer.Provider, booking.Offer.FlightNumber));
        Assert.Equal(
            [
                new TravellerResponse("Passenger One", TravelDocumentType.Passport, "AB100001"),
                new TravellerResponse("Passenger Two", TravelDocumentType.Passport, "AB100002"),
                new TravellerResponse("Passenger Three", TravelDocumentType.Passport, "AB100003"),
            ],
            booking.Travellers);
        Assert.Equal("traveller@example.com", booking.ContactEmail);
        Assert.Contains("\"bookedAt\":\"2026-12-02T01:00:00+00:00\"", body);
    }

    [Fact]
    public async Task Books_a_domestic_flight_with_national_ids()
    {
        var body = new JsonObject
        {
            ["search"] = Search(destination: "COR", passengers: 2),
            ["offerId"] = await FirstOfferId("EZE", "COR", passengers: 2),
            ["expectedTotal"] = await FirstOfferTotal("EZE", "COR", passengers: 2),
            ["travellers"] = new JsonArray(Traveller("Passenger One", "12.345.678"), Traveller("Passenger Two", "7 654 321")),
            ["contactEmail"] = "traveller@example.com",
        };

        using var response = await Post(body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = (await response.Content.ReadFromJsonAsync<BookingResponse>(ApiJson.Options))!;
        Assert.Equal(TravelDocumentType.NationalId, booking.Offer.RequiredDocument);
        Assert.Equal(["12345678", "7654321"], booking.Travellers.Select(t => t.DocumentNumber));
        Assert.All(booking.Travellers, t => Assert.Equal(TravelDocumentType.NationalId, t.DocumentType));
    }

    [Fact]
    public async Task A_booking_can_be_read_back_from_its_location_in_any_case()
    {
        using var created = await Post(ToMadrid());
        var createdBody = await created.Content.ReadAsStringAsync();
        var reference = JsonSerializer.Deserialize<BookingResponse>(createdBody, ApiJson.Options)!.Reference;
        using var client = factory.CreateClient();

        using var read = await client.GetAsync(created.Headers.Location);
        using var readLower = await client.GetAsync($"/api/bookings/{reference.ToLowerInvariant()}");

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(createdBody, await read.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, readLower.StatusCode);
    }

    [Theory]
    [InlineData("ZZZZZZ")]
    [InlineData("not-a-reference")]
    public async Task An_unknown_or_malformed_reference_is_not_found(string reference)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/bookings/{reference}");

        Assert.Equal("Booking not found.", (await Problem(response, HttpStatusCode.NotFound)).Title);
    }

    [Fact]
    public async Task Every_post_is_a_new_booking()
    {
        using var first = await Post(ToMadrid());
        using var second = await Post(ToMadrid());

        Assert.NotEqual(first.Headers.Location, second.Headers.Location);
    }

    [Fact]
    public async Task A_passport_number_on_a_domestic_route_is_rejected_under_its_traveller()
    {
        var body = new JsonObject
        {
            ["search"] = Search(destination: "COR", passengers: 2),
            ["offerId"] = await FirstOfferId("EZE", "COR", passengers: 2),
            ["expectedTotal"] = await FirstOfferTotal("EZE", "COR", passengers: 2),
            ["travellers"] = new JsonArray(Traveller("Passenger One", "12345678"), Traveller("Passenger Two", "AB100002")),
            ["contactEmail"] = "traveller@example.com",
        };

        using var response = await Post(body);
        var errors = await Errors(response);

        Assert.Equal(["travellers[1].documentNumber"], errors.Keys);
        Assert.Contains("national ID number", Assert.Single(errors["travellers[1].documentNumber"]));
    }

    [Fact]
    public async Task A_national_id_number_on_an_international_route_is_rejected_under_its_traveller()
    {
        var body = ToMadrid();
        body["travellers"]![0]!["documentNumber"] = "12345678";

        using var response = await Post(body);
        var errors = await Errors(response);

        Assert.Equal(["travellers[0].documentNumber"], errors.Keys);
        Assert.Contains("passport number", Assert.Single(errors["travellers[0].documentNumber"]));
    }

    public static TheoryData<string, string> InvalidBookings => new()
    {
        { "one traveller too few", "travellers" },
        { "ten travellers", "travellers" },
        { "blank name", "travellers[0].fullName" },
        { "101-character name", "travellers[0].fullName" },
        { "no document number", "travellers[2].documentNumber" },
        { "email without a dot", "contactEmail" },
        { "email with a space", "contactEmail" },
        { "no email", "contactEmail" },
        { "no offer id", "offerId" },
        { "no expected total", "expectedTotal" },
        { "no search", "search" },
        { "no passengers", "search.passengers" },
        { "unknown origin", "search.origin" },
        { "date in the past at the origin", "search.departureDate" },
        { "no cabin", "search.cabinClass" },
    };

    [Theory]
    [MemberData(nameof(InvalidBookings))]
    public async Task Each_invalid_field_gets_one_message_under_its_own_key(string mistake, string key)
    {
        var body = ToMadrid();
        var travellers = body["travellers"]!.AsArray();
        var search = body["search"]!.AsObject();

        switch (mistake)
        {
            case "one traveller too few": travellers.RemoveAt(2); break;
            case "ten travellers":
                while (travellers.Count < 10) travellers.Add(Traveller("Passenger", "AB100009"));
                break;
            case "blank name": travellers[0]!["fullName"] = "   "; break;
            case "101-character name": travellers[0]!["fullName"] = new string('A', 101); break;
            case "no document number": travellers[2]!.AsObject().Remove("documentNumber"); break;
            case "email without a dot": body["contactEmail"] = "traveller@example"; break;
            case "email with a space": body["contactEmail"] = "traveller one@example.com"; break;
            case "no email": body.Remove("contactEmail"); break;
            case "no offer id": body.Remove("offerId"); break;
            case "no expected total": body.Remove("expectedTotal"); break;
            case "no search": body.Remove("search"); break;
            case "no passengers": search["passengers"] = 0; break;
            case "unknown origin": search["origin"] = "XXX"; break;
            case "date in the past at the origin":
                // At the fixed clock it is already 2 December in Madrid.
                search["origin"] = "MAD";
                search["destination"] = "EZE";
                search["departureDate"] = "2026-12-01";
                break;
            case "no cabin": search.Remove("cabinClass"); break;
            default: throw new ArgumentException(mistake);
        }

        using var response = await Post(body);
        var errors = await Errors(response);

        Assert.Equal([key], errors.Keys);
        Assert.Single(errors[key]);
    }

    [Fact]
    public async Task A_missing_traveller_entry_is_reported_under_its_index()
    {
        var body = ToMadrid();
        body["travellers"]![0] = null;

        using var response = await Post(body);

        Assert.Equal(["travellers[0]"], (await Errors(response)).Keys);
    }

    [Theory]
    [InlineData("{\"search\":{\"origin\":\"EZE\",\"destination\":\"MAD\",\"departureDate\":\"2026-12-15\",\"passengers\":3,\"cabinClass\":7}}")]
    [InlineData("{\"search\":{\"origin\":\"EZE\",\"destination\":\"MAD\",\"departureDate\":\"2026-12-15\",\"passengers\":3,\"cabinClass\":\"7\"}}")]
    [InlineData("this is not JSON")]
    [InlineData("")]
    public async Task A_malformed_body_is_a_bad_request_not_a_server_error(string body)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            "/api/bookings",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_flight_that_has_departed_cannot_be_booked()
    {
        // At the fixed clock it is 22:00 on 1 December in Buenos Aires, so
        // GlobalAir's 21:30 departure that day has left.
        var catalog = new InMemoryAirportCatalog();
        var criteria = new FlightSearchCriteria(
            catalog.Find("EZE")!, catalog.Find("MAD")!, new DateOnly(2026, 12, 1), 1, CabinClass.Economy);
        var departed = (await new GlobalAirProvider().SearchAsync(criteria, CancellationToken.None))
            .Single(offer => offer.Departure.Hour == 21);

        var body = ToMadrid();
        body["search"] = Search(date: "2026-12-01", passengers: 1);
        body["offerId"] = departed.Id;
        body["expectedTotal"] = departed.Price.Total;
        body["travellers"] = new JsonArray(Traveller("Passenger One", "AB100001"));

        using var response = await Post(body);

        Assert.Equal(BookingProblemTypes.OfferUnavailable, (await Problem(response, HttpStatusCode.Conflict)).Type);
    }

    [Fact]
    public async Task An_offer_id_the_search_does_not_return_cannot_be_booked()
    {
        var body = ToMadrid();
        body["offerId"] = "0000000000000000";

        using var response = await Post(body);

        Assert.Equal(BookingProblemTypes.OfferUnavailable, (await Problem(response, HttpStatusCode.Conflict)).Type);
    }

    [Theory]
    [InlineData("4579.88")] // one cent less than the total
    [InlineData("1526.63")] // the per-passenger price sent as if it were the total
    public async Task A_total_other_than_the_server_total_books_nothing(string expectedTotal)
    {
        var repository = new RecordingBookingRepository();
        await using var host = WithServices(services =>
        {
            services.RemoveAll<IBookingRepository>();
            services.AddSingleton<IBookingRepository>(repository);
        });
        var body = ToMadrid();
        body["expectedTotal"] = decimal.Parse(expectedTotal, System.Globalization.CultureInfo.InvariantCulture);

        using var response = await Post(body, host);
        var problem = await Problem(response, HttpStatusCode.Conflict);

        Assert.Equal(BookingProblemTypes.PriceChanged, problem.Type);
        Assert.Contains("USD 4,579.89", problem.Detail);
        Assert.Empty(repository.Added);
    }

    [Fact]
    public async Task An_offer_from_any_registered_airline_can_be_booked()
    {
        var departure = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.FromHours(-3));
        await using var host = WithServices(services =>
            services.AddSingleton<IFlightProvider>(new AnsweringProvider("Test Air", departure)));
        using var client = host.CreateClient();
        var search = (await client.GetFromJsonAsync<FlightSearchResponse>(
            "/api/flights/search?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy",
            ApiJson.Options))!;
        var offer = search.Offers.Single(o => o.Provider == "Test Air");

        var body = ToMadrid();
        body["offerId"] = offer.Id;
        body["expectedTotal"] = offer.Price.Total;

        using var response = await Post(body, host);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Test Air", (await response.Content.ReadFromJsonAsync<BookingResponse>(ApiJson.Options))!.Offer.Provider);
    }

    [Fact]
    public async Task A_booking_is_logged_by_its_reference_without_any_personal_data()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);

        using var response = await Post(ToMadrid(), host);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reference = (await response.Content.ReadFromJsonAsync<BookingResponse>(ApiJson.Options))!.Reference;
        var booked = Assert.Single(logs.Entries, entry => entry.Category == typeof(BookingService).FullName);
        Assert.Equal(
            $"Booked {reference}: offer {Ga6933Id}, GlobalAir GA6933, passengers: 3, total: 4579.89 USD.",
            booked.Message);

        // Everything the travellers typed, as sent and as normalised.
        string[] personal =
        [
            "Passenger One", "Passenger Two", "Passenger Three",
            "ab-100.001", "AB100001", "AB100002", "AB100003",
            "traveller@example.com",
        ];
        Assert.All(logs.Entries, entry =>
            Assert.All(personal, value => Assert.DoesNotContain(value, entry.AllText, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task A_refused_booking_is_logged_with_its_reason()
    {
        var logs = new CapturingLoggerProvider();
        await using var host = WithLogs(logs);
        var perPassengerAsTotal = ToMadrid();
        perPassengerAsTotal["expectedTotal"] = 1526.63m;
        var unknownOffer = ToMadrid();
        unknownOffer["offerId"] = "0000000000000000";

        using (var response = await Post(perPassengerAsTotal, host))
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        using (var response = await Post(unknownOffer, host))
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        Assert.Equal(
            [
                $"Offer {Ga6933Id} now costs 4579.89 USD in total, not the 1526.63 the traveller confirmed; nothing was booked.",
                "Offer 0000000000000000 is no longer available on EZE-MAD on 2026-12-15; nothing was booked.",
            ],
            logs.Entries
                .Where(entry => entry.Category == typeof(BookingsController).FullName)
                .Select(entry => entry.Message));
    }

    /// <summary>
    /// A host whose logs are captured: the framework's at the levels the API
    /// configures, ours at every level, so a detail logged only at Debug is
    /// caught too.
    /// </summary>
    private WebApplicationFactoryLike WithLogs(CapturingLoggerProvider logs) =>
        new(factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging
            .AddProvider(logs)
            .AddFilter("SkyRoute", LogLevel.Trace))));

    private WebApplicationFactoryLike WithServices(Action<IServiceCollection> configure) =>
        new(factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(configure)));

    private async Task<FlightOfferResponse> FirstOffer(string origin, string destination, int passengers)
    {
        using var client = factory.CreateClient();
        var search = await client.GetFromJsonAsync<FlightSearchResponse>(
            $"/api/flights/search?origin={origin}&destination={destination}&departureDate=2026-12-15" +
            $"&passengers={passengers}&cabinClass=Economy",
            ApiJson.Options);

        return search!.Offers[0];
    }

    private async Task<string> FirstOfferId(string origin, string destination, int passengers) =>
        (await FirstOffer(origin, destination, passengers)).Id;

    private async Task<decimal> FirstOfferTotal(string origin, string destination, int passengers) =>
        (await FirstOffer(origin, destination, passengers)).Price.Total;

    /// <summary>A derived host, disposed with the test.</summary>
    private sealed class WebApplicationFactoryLike(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> inner) : IAsyncDisposable
    {
        public HttpClient CreateClient() => inner.CreateClient();

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
