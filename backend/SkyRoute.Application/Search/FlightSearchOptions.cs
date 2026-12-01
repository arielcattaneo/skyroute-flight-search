namespace SkyRoute.Application.Search;

/// <summary>Settings of the flight search, bound from the "FlightSearch" configuration section.</summary>
public sealed class FlightSearchOptions
{
    /// <summary>Configuration section the options are read from.</summary>
    public const string SectionName = "FlightSearch";

    /// <summary>
    /// How long each provider has to answer. A provider that takes longer is
    /// reported as timed out and the search returns without it.
    /// </summary>
    public TimeSpan ProviderTimeout { get; set; } = TimeSpan.FromSeconds(3);
}
