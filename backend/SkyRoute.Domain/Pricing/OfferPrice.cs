namespace SkyRoute.Domain.Pricing;

/// <summary>
/// The price of one flight offer for a group: what each passenger pays and
/// what the whole booking costs. Two different values, kept in two different
/// properties.
/// </summary>
/// <remarks>
/// The per-passenger price must already be in whole cents, and the total is
/// derived from it. That makes "round the per-passenger price, then multiply"
/// hold by construction: the total is always exactly the displayed
/// per-passenger price times the passenger count, and never needs rounding of
/// its own.
/// </remarks>
public sealed record OfferPrice
{
    /// <summary>The only currency: every price is in US dollars.</summary>
    public const string Currency = "USD";

    /// <summary>Creates the price of an offer.</summary>
    /// <param name="perPassenger">What one passenger pays, in whole cents.</param>
    /// <param name="passengers">How many passengers the booking is for.</param>
    /// <exception cref="ArgumentException">The per-passenger price has fractions of a cent.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The price is not positive, or there are no passengers.</exception>
    public OfferPrice(decimal perPassenger, int passengers)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(perPassenger);
        ArgumentOutOfRangeException.ThrowIfLessThan(passengers, 1);

        if (!MoneyRounding.IsWholeCents(perPassenger))
        {
            throw new ArgumentException(
                $"The per-passenger price must already be rounded to cents with {nameof(MoneyRounding)}.",
                nameof(perPassenger));
        }

        PerPassenger = perPassenger;
        Passengers = passengers;
    }

    /// <summary>What one passenger pays.</summary>
    public decimal PerPassenger { get; }

    /// <summary>How many passengers the booking is for.</summary>
    public int Passengers { get; }

    /// <summary>
    /// What the whole booking costs: the per-passenger price times the
    /// passenger count. Exact, because a whole-cent amount times an integer is
    /// still in whole cents.
    /// </summary>
    public decimal Total => PerPassenger * Passengers;
}
