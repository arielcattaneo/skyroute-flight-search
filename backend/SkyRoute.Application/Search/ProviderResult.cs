namespace SkyRoute.Application.Search;

/// <summary>What one provider contributed to a search.</summary>
/// <param name="Provider">Display name of the provider.</param>
/// <param name="Status">Whether it answered, failed or timed out.</param>
/// <param name="OfferCount">How many of its offers are in the results.</param>
public sealed record ProviderResult(string Provider, ProviderStatus Status, int OfferCount);
