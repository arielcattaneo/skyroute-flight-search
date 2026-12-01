namespace SkyRoute.Domain.Pricing;

/// <summary>
/// The one place where money is rounded. Every currency amount that needs
/// rounding goes through <see cref="ToCents"/>, so the precision and the
/// midpoint rule are defined once.
/// </summary>
public static class MoneyRounding
{
    /// <summary>Digits kept after the decimal point: whole cents.</summary>
    public const int Decimals = 2;

    /// <summary>
    /// The midpoint rule: half a cent rounds away from zero (0.125 becomes
    /// 0.13), the commercial convention. .NET's default would be banker's
    /// rounding (0.125 becomes 0.12), which is a surprise on a price.
    /// </summary>
    public const MidpointRounding Midpoint = MidpointRounding.AwayFromZero;

    /// <summary>Rounds an amount to whole cents, half a cent away from zero.</summary>
    public static decimal ToCents(decimal amount) => Math.Round(amount, Decimals, Midpoint);

    /// <summary>Whether an amount is already in whole cents, so rounding would not change it.</summary>
    public static bool IsWholeCents(decimal amount) => ToCents(amount) == amount;
}
