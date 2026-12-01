namespace SkyRoute.Domain.Travellers;

/// <summary>One person flying on a booking, with the document they travel with.</summary>
public sealed class Traveller
{
    /// <summary>Longest full name accepted, once trimmed.</summary>
    public const int MaxFullNameLength = 100;

    /// <summary>Creates a traveller.</summary>
    /// <param name="fullName">The name as it appears on the document. Surrounding spaces are removed.</param>
    /// <param name="document">The document the traveller flies with.</param>
    /// <exception cref="ArgumentException">The name is blank or longer than <see cref="MaxFullNameLength"/>.</exception>
    public Traveller(string fullName, TravelDocument document)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        ArgumentNullException.ThrowIfNull(document);

        var trimmed = fullName.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("A traveller needs a name.", nameof(fullName));
        }

        if (trimmed.Length > MaxFullNameLength)
        {
            throw new ArgumentException(
                $"A full name has at most {MaxFullNameLength} characters.",
                nameof(fullName));
        }

        FullName = trimmed;
        Document = document;
    }

    /// <summary>The name as it appears on the document, trimmed.</summary>
    public string FullName { get; }

    /// <summary>The document the traveller flies with.</summary>
    public TravelDocument Document { get; }
}
