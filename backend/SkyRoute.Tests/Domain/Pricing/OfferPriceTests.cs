using SkyRoute.Domain.Pricing;

namespace SkyRoute.Tests.Domain.Pricing;

public sealed class OfferPriceTests
{
    [Fact]
    public void Total_is_the_per_passenger_price_times_the_passenger_count()
    {
        var price = new OfferPrice(160.01m, 3);

        Assert.Equal(160.01m, price.PerPassenger);
        Assert.Equal(3, price.Passengers);
        Assert.Equal(480.03m, price.Total);
    }

    [Fact]
    public void With_one_passenger_the_total_equals_the_per_passenger_price()
    {
        var price = new OfferPrice(29.99m, 1);

        Assert.Equal(price.PerPassenger, price.Total);
    }

    [Fact]
    public void With_nine_passengers_the_total_stays_exact()
    {
        Assert.Equal(13_739.67m, new OfferPrice(1_526.63m, 9).Total);
    }

    [Fact]
    public void Rejects_a_per_passenger_price_that_is_not_in_whole_cents()
    {
        // Rounding the total on its own would show 160.01 per passenger and
        // 480.02 in total (160.005 x 3 = 480.015), which do not agree.
        Assert.Throws<ArgumentException>(() => new OfferPrice(160.005m, 3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_a_booking_without_passengers(int passengers)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OfferPrice(100m, passengers));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Rejects_a_price_that_is_not_positive(int perPassenger)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OfferPrice(perPassenger, 1));
    }

    [Fact]
    public void Prices_are_in_us_dollars()
    {
        Assert.Equal("USD", OfferPrice.Currency);
    }
}
