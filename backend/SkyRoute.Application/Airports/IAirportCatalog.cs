using SkyRoute.Domain.Airports;

namespace SkyRoute.Application.Airports;

/// <summary>
/// Port: the airports travellers can choose from. The implementation is an
/// adapter in the infrastructure layer; today a fixed in-memory dataset.
/// </summary>
public interface IAirportCatalog
{
    /// <summary>Every airport, in display order.</summary>
    IReadOnlyList<Airport> All { get; }

    /// <summary>Finds an airport by IATA code, ignoring case.</summary>
    /// <returns>The airport, or <see langword="null"/> when the code is not in the catalogue.</returns>
    Airport? Find(string code);
}
