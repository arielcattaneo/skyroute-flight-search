using SkyRoute.Domain.Airports;

namespace SkyRoute.Api.Contracts;

/// <summary>An airport that can be used as origin or destination.</summary>
/// <param name="Code">IATA code, for example "EZE". This is the value searches use.</param>
/// <param name="Name">Name of the airport.</param>
/// <param name="City">City the airport serves.</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2 country code, for example "AR".</param>
/// <param name="CountryName">Country name, for display.</param>
public sealed record AirportResponse(
    string Code,
    string Name,
    string City,
    string CountryCode,
    string CountryName)
{
    /// <summary>Maps a catalogue airport to its API shape.</summary>
    public static AirportResponse From(Airport airport) =>
        new(airport.Code, airport.Name, airport.City, airport.CountryCode, airport.CountryName);
}
