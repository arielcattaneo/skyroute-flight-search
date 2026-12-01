using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace SkyRoute.Domain.Bookings;

/// <summary>
/// The code a traveller quotes to find a booking, in the shape airlines use
/// for their record locators: six characters, upper-case letters and digits.
/// </summary>
/// <remarks>
/// The alphabet leaves out the characters that are easy to misread when the
/// code is read aloud or copied by hand: 0 and O, 1 and I. That leaves 32
/// symbols, so there are 32^6, about a billion, possible codes. Whether a code
/// is already taken is not decided here: the booking store rejects a
/// duplicate and a new code is drawn.
/// </remarks>
public sealed record BookingReference
{
    /// <summary>How many characters a reference has.</summary>
    public const int Length = 6;

    /// <summary>The characters a reference is made of: no 0, O, 1 or I.</summary>
    public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private BookingReference(string value) => Value = value;

    /// <summary>The code, in upper case, for example "K7M2QP".</summary>
    public string Value { get; }

    /// <summary>A new reference, drawn at random from the alphabet.</summary>
    public static BookingReference NewRandom() => new(RandomNumberGenerator.GetString(Alphabet, Length));

    /// <summary>Reads a reference typed by someone, ignoring case.</summary>
    /// <returns><see langword="true"/> when the text is a reference in the right shape.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out BookingReference? reference)
    {
        var value = text?.ToUpperInvariant();

        reference = value is { Length: Length } && value.All(Alphabet.Contains)
            ? new BookingReference(value)
            : null;

        return reference is not null;
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
