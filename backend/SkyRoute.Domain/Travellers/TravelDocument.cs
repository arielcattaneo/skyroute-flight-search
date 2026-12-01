using System.Diagnostics.CodeAnalysis;

namespace SkyRoute.Domain.Travellers;

/// <summary>
/// A traveller's identity document: its type and its number, normalised.
/// </summary>
/// <remarks>
/// <para>
/// The formats are deliberate simplifications. Real ones vary by issuing
/// country, and neither check digits nor issuing countries are modelled.
/// </para>
/// <list type="bullet">
/// <item><description>A passport number is 6 to 9 letters or digits, with at least one letter.</description></item>
/// <item><description>A national ID number is 7 or 8 digits.</description></item>
/// </list>
/// <para>
/// The two never overlap: a passport number has a letter and a national ID
/// number has none, so a number valid for one type is always rejected for the
/// other. Before checking, spaces, dots and hyphens are removed and letters
/// are upper-cased, so "12.345.678" and " ab-123456 " are read as people
/// write them.
/// </para>
/// </remarks>
public sealed record TravelDocument
{
    /// <summary>Fewest characters in a passport number.</summary>
    public const int PassportMinLength = 6;

    /// <summary>Most characters in a passport number, as in the machine-readable zone of a passport.</summary>
    public const int PassportMaxLength = 9;

    /// <summary>Fewest digits in a national ID number.</summary>
    public const int NationalIdMinLength = 7;

    /// <summary>Most digits in a national ID number.</summary>
    public const int NationalIdMaxLength = 8;

    private TravelDocument(TravelDocumentType type, string number)
    {
        Type = type;
        Number = number;
    }

    /// <summary>Which document this is.</summary>
    public TravelDocumentType Type { get; }

    /// <summary>The document number, normalised: no spaces, dots or hyphens, letters in upper case.</summary>
    public string Number { get; }

    /// <summary>
    /// Removes the separators people type (spaces, dots, hyphens) and
    /// upper-cases letters. Nothing else is removed, so any other character
    /// still makes the number invalid.
    /// </summary>
    public static string Normalise(string number)
    {
        ArgumentNullException.ThrowIfNull(number);

        return string.Concat(number.Where(character => character is not (' ' or '.' or '-')))
            .ToUpperInvariant();
    }

    /// <summary>Whether a number, once normalised, is valid for a document type.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The document type is unknown.</exception>
    public static bool IsValid(TravelDocumentType type, string number)
    {
        var normalised = Normalise(number);

        return type switch
        {
            TravelDocumentType.Passport =>
                normalised.Length is >= PassportMinLength and <= PassportMaxLength
                && normalised.All(char.IsAsciiLetterOrDigit)
                && normalised.Any(char.IsAsciiLetter),
            TravelDocumentType.NationalId =>
                normalised.Length is >= NationalIdMinLength and <= NationalIdMaxLength
                && normalised.All(char.IsAsciiDigit),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown travel document type."),
        };
    }

    /// <summary>Creates a document when the number is valid for the type.</summary>
    /// <returns><see langword="true"/> when <paramref name="document"/> was created.</returns>
    public static bool TryCreate(
        TravelDocumentType type,
        string? number,
        [NotNullWhen(true)] out TravelDocument? document)
    {
        document = number is not null && IsValid(type, number)
            ? new TravelDocument(type, Normalise(number))
            : null;

        return document is not null;
    }

    /// <summary>Creates a document.</summary>
    /// <exception cref="ArgumentException">The number is not valid for the type.</exception>
    public static TravelDocument Create(TravelDocumentType type, string number) =>
        TryCreate(type, number, out var document)
            ? document
            : throw new ArgumentException($"'{number}' is not a valid {type} number.", nameof(number));
}
