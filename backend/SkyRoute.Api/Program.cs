using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using SkyRoute.Api.OpenApi;
using SkyRoute.Api.Validation;
using SkyRoute.Application;
using SkyRoute.Application.Diagnostics;
using SkyRoute.Application.Search;
using SkyRoute.Infrastructure;
using SkyRoute.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

// OpenTelemetry logs, metrics and traces, including the use cases' own spans,
// and the health checks. Telemetry is exported only when an OTLP endpoint is
// configured (the Aspire AppHost and Docker Compose set one).
builder.AddServiceDefaults(SkyRouteTelemetry.SourceName);

// Enums travel as their names ("Economy", "TimedOut"), not as numbers. MVC
// serialises responses with its own JSON options, and the OpenAPI document is
// generated from the general HTTP JSON options, so both get the converter.
// Numbers are refused on the way in: a request body with "cabinClass": 7 would
// otherwise become a cabin that does not exist.
//
// Validation errors in a JSON body are keyed by the JSON path of the field
// ("travellers[1].documentNumber"), the names a client uses, instead of the C#
// property names.
builder.Services
    .AddControllers(options =>
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi(options => options.AddOperationTransformer<RequiredParametersTransformer>());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FlightSearchRequestValidator>();
builder.Services.AddSingleton<BookingRequestValidator>();

// The use cases, and the adapters behind their ports: the airport catalogue
// and the airline providers, registered one line each in AddInfrastructure.
builder.Services.AddApplication();
builder.Services.AddInfrastructure();

builder.Services
    .AddOptions<FlightSearchOptions>()
    .Bind(builder.Configuration.GetSection(FlightSearchOptions.SectionName))
    .Validate(options => options.ProviderTimeout > TimeSpan.Zero, "FlightSearch:ProviderTimeout must be positive.")
    .ValidateOnStart();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // OpenAPI document at /openapi/v1.json.
    app.MapOpenApi();
}

app.MapControllers();
app.MapDefaultEndpoints();

app.Run();
