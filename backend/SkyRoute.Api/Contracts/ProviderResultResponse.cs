using SkyRoute.Application.Search;

namespace SkyRoute.Api.Contracts;

/// <summary>What one airline provider contributed to a search.</summary>
/// <param name="Provider">Name of the provider.</param>
/// <param name="Status">Succeeded, Failed or TimedOut. Only Succeeded providers contributed offers.</param>
/// <param name="OfferCount">How many of its offers are in the results.</param>
public sealed record ProviderResultResponse(string Provider, ProviderStatus Status, int OfferCount)
{
    /// <summary>Maps a domain provider result to its API shape.</summary>
    public static ProviderResultResponse From(ProviderResult result) =>
        new(result.Provider, result.Status, result.OfferCount);
}
