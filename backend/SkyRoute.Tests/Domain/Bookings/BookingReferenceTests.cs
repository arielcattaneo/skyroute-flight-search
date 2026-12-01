using SkyRoute.Domain.Bookings;

namespace SkyRoute.Tests.Domain.Bookings;

public sealed class BookingReferenceTests
{
    [Fact]
    public void The_alphabet_has_32_distinct_symbols_and_none_that_look_alike()
    {
        Assert.Equal(32, BookingReference.Alphabet.Distinct().Count());
        Assert.Equal(BookingReference.Alphabet.Length, BookingReference.Alphabet.Distinct().Count());
        Assert.DoesNotContain('0', BookingReference.Alphabet);
        Assert.DoesNotContain('O', BookingReference.Alphabet);
        Assert.DoesNotContain('1', BookingReference.Alphabet);
        Assert.DoesNotContain('I', BookingReference.Alphabet);
    }

    [Fact]
    public void New_references_have_six_characters_from_the_alphabet_and_use_all_of_it()
    {
        var references = Enumerable.Range(0, 1_000).Select(_ => BookingReference.NewRandom().Value).ToList();

        Assert.All(references, value =>
        {
            Assert.Equal(BookingReference.Length, value.Length);
            Assert.All(value, character => Assert.Contains(character, BookingReference.Alphabet));
        });

        // 6,000 draws from 32 symbols: missing one by chance has odds below 1 in 10^80.
        Assert.Equal(
            BookingReference.Alphabet.Order(),
            references.SelectMany(value => value).Distinct().Order());
    }

    [Theory]
    [InlineData("K7M2QP", "K7M2QP")]
    [InlineData("k7m2qp", "K7M2QP")]
    public void Reads_a_reference_in_any_case(string text, string value)
    {
        Assert.True(BookingReference.TryParse(text, out var reference));
        Assert.Equal(value, reference.Value);
        Assert.Equal(value, reference.ToString());
    }

    [Theory]
    [InlineData("K7M2Q")] // five characters
    [InlineData("K7M2QPX")] // seven
    [InlineData("K7M2Q0")] // zero
    [InlineData("K7M2QO")] // the letter O
    [InlineData("K7M2Q1")] // one
    [InlineData("K7M2QI")] // the letter I
    [InlineData("K7M-QP")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_text_that_is_not_a_reference(string? text)
    {
        Assert.False(BookingReference.TryParse(text, out var reference));
        Assert.Null(reference);
    }

    [Fact]
    public void References_with_the_same_code_are_equal()
    {
        BookingReference.TryParse("K7M2QP", out var upper);
        BookingReference.TryParse("k7m2qp", out var lower);

        Assert.Equal(upper, lower);
    }
}
