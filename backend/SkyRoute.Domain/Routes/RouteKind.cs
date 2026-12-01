namespace SkyRoute.Domain.Routes;

/// <summary>Whether a route stays inside one country or crosses a border.</summary>
public enum RouteKind
{
    /// <summary>Origin and destination are in the same country.</summary>
    Domestic,

    /// <summary>Origin and destination are in different countries.</summary>
    International,
}
