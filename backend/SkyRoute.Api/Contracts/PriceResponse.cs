using SkyRoute.Domain.Pricing;

namespace SkyRoute.Api.Contracts;

/// <summary>
/// The price of an offer. The total for all passengers and the price per
/// passenger are different values in different fields; clients display them,
/// they do not calculate one from the other.
/// </summary>
/// <param name="PerPassenger">What one passenger pays, in whole cents.</param>
/// <param name="Passengers">How many passengers the price is for.</param>
/// <param name="Total">What the whole booking costs: exactly PerPassenger times Passengers.</param>
/// <param name="Currency">ISO 4217 currency code. Always "USD".</param>
public sealed record PriceResponse(decimal PerPassenger, int Passengers, decimal Total, string Currency)
{
    /// <summary>Maps a domain price to its API shape.</summary>
    public static PriceResponse From(OfferPrice price) =>
        new(price.PerPassenger, price.Passengers, price.Total, OfferPrice.Currency);
}
