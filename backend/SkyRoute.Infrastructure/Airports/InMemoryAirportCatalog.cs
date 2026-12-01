using SkyRoute.Application.Airports;
using SkyRoute.Domain.Airports;

namespace SkyRoute.Infrastructure.Airports;

/// <summary>
/// The airports travellers can choose from, as a fixed in-memory dataset: there
/// is no live airport service. The server's catalogue, not the client, decides
/// which country an airport is in.
/// </summary>
internal sealed class InMemoryAirportCatalog : IAirportCatalog
{
    private readonly Dictionary<string, Airport> byCode;

    /// <summary>Creates the catalogue and resolves every airport's time zone.</summary>
    public InMemoryAirportCatalog()
    {
        All =
        [
            new("EZE", "Ministro Pistarini International Airport", "Buenos Aires", "AR", "Argentina",
                "America/Argentina/Buenos_Aires", -34.8222, -58.5358),
            new("COR", "Ingeniero Ambrosio Taravella International Airport", "Córdoba", "AR", "Argentina",
                "America/Argentina/Cordoba", -31.3236, -64.2080),
            new("MDZ", "El Plumerillo International Airport", "Mendoza", "AR", "Argentina",
                "America/Argentina/Mendoza", -32.8317, -68.7929),
            new("USH", "Malvinas Argentinas International Airport", "Ushuaia", "AR", "Argentina",
                "America/Argentina/Ushuaia", -54.8433, -68.2958),
            new("GRU", "São Paulo/Guarulhos International Airport", "São Paulo", "BR", "Brazil",
                "America/Sao_Paulo", -23.4356, -46.4731),
            new("SCL", "Arturo Merino Benítez International Airport", "Santiago", "CL", "Chile",
                "America/Santiago", -33.3930, -70.7858),
            new("MAD", "Adolfo Suárez Madrid-Barajas Airport", "Madrid", "ES", "Spain",
                "Europe/Madrid", 40.4719, -3.5626),
            new("JFK", "John F. Kennedy International Airport", "New York", "US", "United States",
                "America/New_York", 40.6413, -73.7781),
        ];

        byCode = All.ToDictionary(airport => airport.Code, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IReadOnlyList<Airport> All { get; }

    /// <inheritdoc />
    public Airport? Find(string code) => byCode.GetValueOrDefault(code);
}
