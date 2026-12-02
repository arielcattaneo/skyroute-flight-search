using System.Text.Json;

namespace SkyRoute.Tests.Api;

/// <summary>The published contract says what the API actually does.</summary>
public sealed class OpenApiDocumentTests(SkyRouteApiFactory factory) : IClassFixture<SkyRouteApiFactory>
{
    private async Task<JsonElement> Document()
    {
        using var client = factory.CreateClient();
        await using var stream = await client.GetStreamAsync("/openapi/v1.json");
        using var document = await JsonDocument.ParseAsync(stream);

        return document.RootElement.Clone();
    }

    [Fact]
    public async Task Every_search_parameter_is_required_and_described()
    {
        var parameters = (await Document())
            .GetProperty("paths").GetProperty("/api/flights/search").GetProperty("get").GetProperty("parameters")
            .EnumerateArray()
            .ToList();

        Assert.Equal(
            ["origin", "destination", "departureDate", "passengers", "cabinClass"],
            parameters.Select(parameter => parameter.GetProperty("name").GetString()));
        Assert.All(parameters, parameter =>
        {
            Assert.True(parameter.GetProperty("required").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(parameter.GetProperty("description").GetString()));
        });
    }

    [Theory]
    [InlineData("CabinClass", new[] { "Economy", "Business", "FirstClass" })]
    [InlineData("ProviderStatus", new[] { "Succeeded", "Failed", "TimedOut" })]
    [InlineData("TravelDocumentType", new[] { "Passport", "NationalId" })]
    public async Task Enums_are_documented_by_name(string schema, string[] names)
    {
        var values = (await Document())
            .GetProperty("components").GetProperty("schemas").GetProperty(schema).GetProperty("enum")
            .EnumerateArray()
            .Select(value => value.GetString());

        Assert.Equal(names, values);
    }

    [Fact]
    public async Task Contracts_carry_their_xml_documentation()
    {
        var price = (await Document()).GetProperty("components").GetProperty("schemas").GetProperty("PriceResponse");

        Assert.StartsWith("What one passenger pays", price.GetProperty("properties").GetProperty("perPassenger")
            .GetProperty("description").GetString());
        Assert.StartsWith("What the whole booking costs", price.GetProperty("properties").GetProperty("total")
            .GetProperty("description").GetString());
    }

    [Fact]
    public async Task The_booking_endpoints_document_their_body_and_every_answer()
    {
        var paths = (await Document()).GetProperty("paths");
        var create = paths.GetProperty("/api/bookings").GetProperty("post");
        var read = paths.GetProperty("/api/bookings/{reference}").GetProperty("get");

        Assert.Equal(
            "#/components/schemas/BookingRequest",
            create.GetProperty("requestBody").GetProperty("content").GetProperty("application/json")
                .GetProperty("schema").GetProperty("$ref").GetString());
        Assert.Equal(["201", "400", "409"], create.GetProperty("responses").EnumerateObject().Select(r => r.Name));
        Assert.Equal(["200", "404"], read.GetProperty("responses").EnumerateObject().Select(r => r.Name));
    }

    [Fact]
    public async Task The_booking_request_lists_its_required_fields_and_the_email_shape()
    {
        var schemas = (await Document()).GetProperty("components").GetProperty("schemas");
        var booking = schemas.GetProperty("BookingRequest");

        Assert.Equal(
            ["search", "offerId", "expectedTotal", "travellers", "contactEmail"],
            booking.GetProperty("required").EnumerateArray().Select(name => name.GetString()));
        Assert.Equal(
            SkyRoute.Api.Contracts.BookingRequest.EmailPattern,
            booking.GetProperty("properties").GetProperty("contactEmail").GetProperty("pattern").GetString());
        Assert.Equal(
            ["fullName", "documentNumber"],
            schemas.GetProperty("TravellerRequest").GetProperty("required").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task The_offer_id_and_required_document_are_described()
    {
        var offer = (await Document()).GetProperty("components").GetProperty("schemas")
            .GetProperty("FlightOfferResponse").GetProperty("properties");

        Assert.StartsWith("Identifies the flight", offer.GetProperty("id").GetProperty("description").GetString());
        Assert.StartsWith("The document every traveller needs", offer.GetProperty("requiredDocument")
            .GetProperty("description").GetString());
    }
}
