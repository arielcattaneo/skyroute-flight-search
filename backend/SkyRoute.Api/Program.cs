using System.Text.Json.Serialization;
using SkyRoute.Api.OpenApi;
using SkyRoute.Api.Validation;
using SkyRoute.Application;
using SkyRoute.Application.Search;
using SkyRoute.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Enums travel as their names ("Economy", "TimedOut"), not as numbers. MVC
// serialises responses with its own JSON options, and the OpenAPI document is
// generated from the general HTTP JSON options, so both get the converter.
builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi(options => options.AddOperationTransformer<RequiredParametersTransformer>());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FlightSearchRequestValidator>();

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

app.Run();
