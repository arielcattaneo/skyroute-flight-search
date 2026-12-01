using SkyRoute.Domain.Flights;

namespace SkyRoute.Application.Providers;

/// <summary>
/// Port: an airline the platform searches. Each provider returns its own
/// flights and prices them with its own rules; nothing outside the provider
/// knows those rules. Implementations are adapters in the infrastructure layer.
/// </summary>
/// <remarks>
/// Adding an airline means one class that implements this interface and one
/// registration line in <c>AddInfrastructure</c>. The search is async and
/// cancellable because a real provider is a remote call that can be slow or
/// fail.
/// </remarks>
public interface IFlightProvider
{
    /// <summary>Name shown to travellers, for example "GlobalAir".</summary>
    string Name { get; }

    /// <summary>Returns this provider's priced offers for the criteria.</summary>
    /// <param name="criteria">What the traveller is looking for.</param>
    /// <param name="cancellationToken">Cancelled when the search gives up on this provider.</param>
    Task<IReadOnlyList<FlightOffer>> SearchAsync(FlightSearchCriteria criteria, CancellationToken cancellationToken);
}
