using SkyRoute.Domain.Travellers;

namespace SkyRoute.Tests.Domain.Travellers;

public sealed class TravellerTests
{
    private static readonly TravelDocument Passport = TravelDocument.Create(TravelDocumentType.Passport, "AB123456");

    [Fact]
    public void Keeps_the_name_without_surrounding_spaces()
    {
        var traveller = new Traveller("  Passenger One  ", Passport);

        Assert.Equal("Passenger One", traveller.FullName);
        Assert.Same(Passport, traveller.Document);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_a_blank_name(string fullName)
    {
        Assert.Throws<ArgumentException>(() => new Traveller(fullName, Passport));
    }

    [Fact]
    public void Accepts_a_name_of_exactly_100_characters_once_trimmed()
    {
        var name = new string('A', Traveller.MaxFullNameLength);

        Assert.Equal(name, new Traveller($"  {name}  ", Passport).FullName);
    }

    [Fact]
    public void Rejects_a_name_longer_than_100_characters()
    {
        Assert.Throws<ArgumentException>(() => new Traveller(new string('A', Traveller.MaxFullNameLength + 1), Passport));
    }
}
