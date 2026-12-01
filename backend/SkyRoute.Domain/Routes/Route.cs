using SkyRoute.Domain.Airports;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Domain.Routes;

/// <summary>A pair of airports: where a flight leaves from and where it lands.</summary>
public sealed class Route
{
    /// <summary>Mean Earth radius in kilometres (IUGG).</summary>
    private const double EarthRadiusKm = 6371.0088;

    /// <summary>Creates a route between two different airports.</summary>
    /// <exception cref="ArgumentException">Origin and destination are the same airport.</exception>
    public Route(Airport origin, Airport destination)
    {
        if (origin.Code == destination.Code)
        {
            throw new ArgumentException("A route needs two different airports.", nameof(destination));
        }

        Origin = origin;
        Destination = destination;
        DistanceKm = GreatCircleKm(origin, destination);
    }

    /// <summary>Departure airport.</summary>
    public Airport Origin { get; }

    /// <summary>Arrival airport.</summary>
    public Airport Destination { get; }

    /// <summary>
    /// Domestic when both airports are in the same country, international
    /// otherwise. This is the only place that decides it.
    /// </summary>
    public RouteKind Kind =>
        Origin.CountryCode == Destination.CountryCode ? RouteKind.Domestic : RouteKind.International;

    /// <summary>
    /// The document every traveller needs on this route: a passport to cross a
    /// border, a national ID inside one country. Derived from <see cref="Kind"/>;
    /// this is the only place that decides it, and nothing a client sends can
    /// change it.
    /// </summary>
    public TravelDocumentType RequiredDocument => Kind switch
    {
        RouteKind.Domestic => TravelDocumentType.NationalId,
        RouteKind.International => TravelDocumentType.Passport,
        _ => throw new InvalidOperationException($"Unknown route kind {Kind}."),
    };

    /// <summary>
    /// Great-circle distance between the airports, rounded to whole kilometres
    /// so that anything derived from it is exactly reproducible.
    /// </summary>
    public int DistanceKm { get; }

    /// <inheritdoc />
    public override string ToString() => $"{Origin.Code}-{Destination.Code}";

    /// <summary>Haversine formula on a spherical Earth.</summary>
    private static int GreatCircleKm(Airport from, Airport to)
    {
        static double Radians(double degrees) => degrees * Math.PI / 180;

        var deltaLatitude = Radians(to.Latitude - from.Latitude);
        var deltaLongitude = Radians(to.Longitude - from.Longitude);
        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2)
              + Math.Cos(Radians(from.Latitude)) * Math.Cos(Radians(to.Latitude))
              * Math.Pow(Math.Sin(deltaLongitude / 2), 2);

        return (int)Math.Round(2 * EarthRadiusKm * Math.Asin(Math.Sqrt(a)), MidpointRounding.AwayFromZero);
    }
}
