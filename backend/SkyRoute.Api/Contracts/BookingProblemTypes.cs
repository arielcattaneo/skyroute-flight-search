namespace SkyRoute.Api.Contracts;

/// <summary>
/// The <c>type</c> of each problem a booking can answer with 409 Conflict, so a
/// client can tell them apart without reading the title. They are identifiers
/// under the reserved <c>.example</c> top-level domain (RFC 2606), so they never
/// resolve to a page.
/// </summary>
public static class BookingProblemTypes
{
    /// <summary>The offer is no longer in the search: the flight departed, or its airline did not answer.</summary>
    public const string OfferUnavailable = "https://skyroute.example/problems/offer-unavailable";

    /// <summary>The offer now costs something other than the total the traveller confirmed.</summary>
    public const string PriceChanged = "https://skyroute.example/problems/price-changed";
}
