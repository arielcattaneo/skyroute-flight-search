using SkyRoute.Domain.Pricing;

namespace SkyRoute.Tests.Domain.Pricing;

public sealed class MoneyRoundingTests
{
    public static TheoryData<decimal, decimal> Midpoints => new()
    {
        // Banker's rounding, .NET's default, would give 0.12, 2.66, 11.84 and -0.12.
        { 0.125m, 0.13m },
        { 2.665m, 2.67m },
        { 11.845m, 11.85m },
        { -0.125m, -0.13m },
    };

    [Theory]
    [MemberData(nameof(Midpoints))]
    public void Half_a_cent_rounds_away_from_zero(decimal amount, decimal expected)
    {
        Assert.Equal(expected, MoneyRounding.ToCents(amount));
    }

    public static TheoryData<decimal, decimal> NotMidpoints => new()
    {
        { 160.9885m, 160.99m },
        { 89.991m, 89.99m },
        { 115.0000m, 115.00m },
    };

    [Theory]
    [MemberData(nameof(NotMidpoints))]
    public void Other_amounts_round_to_the_nearest_cent(decimal amount, decimal expected)
    {
        Assert.Equal(expected, MoneyRounding.ToCents(amount));
    }

    [Fact]
    public void Recognises_whole_cents_whatever_the_trailing_zeros()
    {
        Assert.True(MoneyRounding.IsWholeCents(160.01m));
        Assert.True(MoneyRounding.IsWholeCents(160.0100m));
        Assert.True(MoneyRounding.IsWholeCents(160m));
        Assert.False(MoneyRounding.IsWholeCents(160.005m));
    }
}
