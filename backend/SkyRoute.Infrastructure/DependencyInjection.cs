using Microsoft.Extensions.DependencyInjection;
using SkyRoute.Application.Airports;
using SkyRoute.Infrastructure.Airports;

namespace SkyRoute.Infrastructure;

/// <summary>
/// Registers the adapters behind the application's ports. The only public type
/// in this assembly: everything else is internal, so the rest of the system
/// reaches an adapter only through its port.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Adds the airport catalogue.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAirportCatalog, InMemoryAirportCatalog>();

        return services;
    }
}
