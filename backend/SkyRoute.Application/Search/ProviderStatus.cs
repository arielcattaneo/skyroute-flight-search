namespace SkyRoute.Application.Search;

/// <summary>How a provider's part of a search ended.</summary>
public enum ProviderStatus
{
    /// <summary>The provider answered in time. It may still have had no flights.</summary>
    Succeeded,

    /// <summary>The provider raised an error. Its flights are missing from the results.</summary>
    Failed,

    /// <summary>The provider did not answer in time. Its flights are missing from the results.</summary>
    TimedOut,
}
