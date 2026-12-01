using SkyRoute.Application.Search;

namespace SkyRoute.Api.Contracts;

/// <summary>
/// The result of a flight search. Returned whenever the request is valid, even
/// if some providers failed: <see cref="Providers"/> tells "no flights" apart
/// from "an airline did not answer".
/// </summary>
/// <param name="Offers">Offers from every provider that answered, in no particular order. Sorting is up to the client.</param>
/// <param name="Providers">One entry per airline provider, including those that failed or timed out.</param>
public sealed record FlightSearchResponse(
    IReadOnlyList<FlightOfferResponse> Offers,
    IReadOnlyList<ProviderResultResponse> Providers)
{
    /// <summary>Maps a domain search result to its API shape.</summary>
    public static FlightSearchResponse From(FlightSearchResult result) =>
        new(
            result.Offers.Select(FlightOfferResponse.From).ToList(),
            result.Providers.Select(ProviderResultResponse.From).ToList());
}
