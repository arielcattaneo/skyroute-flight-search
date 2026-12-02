using Microsoft.Extensions.DependencyInjection;
using SkyRoute.Application.Bookings;
using SkyRoute.Application.Search;

namespace SkyRoute.Application;

/// <summary>Registers the application's use cases.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the use cases. Their ports are implemented elsewhere, by
    /// <c>AddInfrastructure</c>; their options are bound by the host.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<FlightSearchService>();
        services.AddSingleton<BookingService>();

        return services;
    }
}
