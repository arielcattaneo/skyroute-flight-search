using SkyRoute.Domain.Travellers;

namespace SkyRoute.Tests.Domain.Travellers;

public sealed class TravelDocumentTests
{
    [Theory]
    [InlineData("AB123456", "AB123456")]
    [InlineData("ab123456", "AB123456")]
    [InlineData("A12345", "A12345")] // 6, the shortest
    [InlineData("ABC123456", "ABC123456")] // 9, the longest
    [InlineData("ABCDEF", "ABCDEF")] // letters alone are fine
    [InlineData(" ab-123.456 ", "AB123456")]
    public void Accepts_a_passport_number_and_normalises_it(string number, string normalised)
    {
        var document = TravelDocument.Create(TravelDocumentType.Passport, number);

        Assert.Equal(TravelDocumentType.Passport, document.Type);
        Assert.Equal(normalised, document.Number);
    }

    [Theory]
    [InlineData("A1234")] // 5, too short
    [InlineData("ABCD123456")] // 10, too long
    [InlineData("12345678")] // digits only: that is a national ID
    [InlineData("AB12345/")]
    [InlineData("ÁB123456")] // not an ASCII letter
    [InlineData("AB_12345")]
    [InlineData("AB\t123456")] // only spaces, dots and hyphens are removed
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".-.")]
    public void Rejects_a_passport_number_in_any_other_shape(string number)
    {
        Assert.False(TravelDocument.TryCreate(TravelDocumentType.Passport, number, out var document));
        Assert.Null(document);
    }

    [Theory]
    [InlineData("1234567", "1234567")] // 7, the shortest
    [InlineData("12345678", "12345678")] // 8, the longest
    [InlineData("12.345.678", "12345678")]
    [InlineData("12 345 678", "12345678")]
    [InlineData("12-345-678", "12345678")]
    public void Accepts_a_national_id_number_and_normalises_it(string number, string normalised)
    {
        var document = TravelDocument.Create(TravelDocumentType.NationalId, number);

        Assert.Equal(TravelDocumentType.NationalId, document.Type);
        Assert.Equal(normalised, document.Number);
    }

    [Theory]
    [InlineData("123456")] // 6, too short
    [InlineData("123456789")] // 9, too long
    [InlineData("1234567A")]
    [InlineData("AB123456")] // a passport number
    [InlineData("12,345,678")] // commas are not removed
    [InlineData("")]
    public void Rejects_a_national_id_number_in_any_other_shape(string number)
    {
        Assert.False(TravelDocument.TryCreate(TravelDocumentType.NationalId, number, out var document));
        Assert.Null(document);
    }

    [Theory]
    [InlineData("AB123456")]
    [InlineData("12345678")]
    [InlineData("1234567")]
    [InlineData("A12345")]
    [InlineData("ABCDEF")]
    [InlineData("12.345.678")]
    [InlineData("123456789")]
    [InlineData("1234567A")]
    public void No_number_is_valid_for_both_types(string number)
    {
        Assert.False(
            TravelDocument.IsValid(TravelDocumentType.Passport, number)
            && TravelDocument.IsValid(TravelDocumentType.NationalId, number),
            $"'{number}' is valid as both a passport and a national ID number.");
    }

    [Fact]
    public void Rejects_a_missing_number()
    {
        Assert.False(TravelDocument.TryCreate(TravelDocumentType.Passport, null, out _));
    }

    [Fact]
    public void Create_throws_on_an_invalid_number()
    {
        Assert.Throws<ArgumentException>(() => TravelDocument.Create(TravelDocumentType.NationalId, "AB123456"));
    }

    [Fact]
    public void Rejects_an_unknown_document_type()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TravelDocument.IsValid((TravelDocumentType)99, "AB123456"));
    }

    [Fact]
    public void Documents_with_the_same_type_and_number_are_equal()
    {
        Assert.Equal(
            TravelDocument.Create(TravelDocumentType.Passport, "ab-123456"),
            TravelDocument.Create(TravelDocumentType.Passport, "AB123456"));
    }
}
