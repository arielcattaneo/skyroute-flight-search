namespace SkyRoute.Domain.Travellers;

/// <summary>The identity document a traveller shows to fly a route.</summary>
public enum TravelDocumentType
{
    /// <summary>A passport, required to cross a border.</summary>
    Passport,

    /// <summary>A national identity document, enough inside one country.</summary>
    NationalId,
}
