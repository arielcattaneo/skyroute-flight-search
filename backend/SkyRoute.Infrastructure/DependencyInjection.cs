using Microsoft.Extensions.DependencyInjection;
using SkyRoute.Application.Airports;
using SkyRoute.Application.Providers;
using SkyRoute.Infrastructure.Airports;
using SkyRoute.Infrastructure.Providers;

namespace SkyRoute.Infrastructure;

/// <summary>
/// Registers the adapters behind the application's ports. The only public type
/// in this assembly: everything else is internal, so the rest of the system
/// reaches an adapter only through its port.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Adds the airport catalogue and every airline provider.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAirportCatalog, InMemoryAirportCatalog>();

        // Airline providers, one line each. The search service receives every
        // registered IFlightProvider and knows none of them by name.
        services.AddSingleton<IFlightProvider, GlobalAirProvider>();
        services.AddSingleton<IFlightProvider, BudgetWingsProvider>();

        return services;
    }
}
