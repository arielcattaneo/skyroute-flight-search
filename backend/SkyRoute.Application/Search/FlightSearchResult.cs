using SkyRoute.Domain.Flights;

namespace SkyRoute.Application.Search;

/// <summary>The outcome of searching every provider.</summary>
/// <param name="Offers">Offers from every provider that answered, in no particular order.</param>
/// <param name="Providers">One entry per provider, including those that failed or timed out.</param>
public sealed record FlightSearchResult(IReadOnlyList<FlightOffer> Offers, IReadOnlyList<ProviderResult> Providers);
