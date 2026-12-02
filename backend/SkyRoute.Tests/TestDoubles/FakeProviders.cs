using SkyRoute.Application.Providers;
using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Pricing;

namespace SkyRoute.Tests.TestDoubles;

/// <summary>Answers at once with offers departing at the given instants.</summary>
public sealed class AnsweringProvider(string name, params DateTimeOffset[] departures) : IFlightProvider
{
    public string Name => name;

    public Task<IReadOnlyList<FlightOffer>> SearchAsync(FlightSearchCriteria criteria, CancellationToken cancellationToken)
    {
        IReadOnlyList<FlightOffer> offers = departures
            .Select((departure, index) => new FlightOffer(
                name,
                $"{name}{index}",
                criteria.Route,
                departure,
                departure.AddHours(2),
                criteria.Cabin,
                new OfferPrice(100m, criteria.Passengers)))
            .ToList();

        return Task.FromResult(offers);
    }
}

/// <summary>Fails every search.</summary>
public sealed class FailingProvider(string name) : IFlightProvider
{
    public string Name => name;

    public Task<IReadOnlyList<FlightOffer>> SearchAsync(FlightSearchCriteria criteria, CancellationToken cancellationToken) =>
        Task.FromException<IReadOnlyList<FlightOffer>>(new InvalidOperationException("The airline is down."));
}

/// <summary>Never answers and ignores its cancellation token: the worst case for a deadline.</summary>
public sealed class SilentProvider(string name) : IFlightProvider
{
    public string Name => name;

    public Task<IReadOnlyList<FlightOffer>> SearchAsync(FlightSearchCriteria criteria, CancellationToken cancellationToken) =>
        new TaskCompletionSource<IReadOnlyList<FlightOffer>>().Task;
}

/// <summary>Never answers on its own, but stops as soon as its token is cancelled.</summary>
public sealed class CooperativeSlowProvider(string name) : IFlightProvider
{
    private readonly TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public string Name => name;

    /// <summary>Completes when the provider's token is cancelled.</summary>
    public Task Cancelled => cancelled.Task;

    public async Task<IReadOnlyList<FlightOffer>> SearchAsync(FlightSearchCriteria criteria, CancellationToken cancellationToken)
    {
        // Observe the cancellation where the work stops, not through a separate
        // registration on the token. Such a registration is disposed when this
        // method ends, and the delay's own callback can end it first, so the
        // registration's callback might never run.
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            cancelled.TrySetResult();
            throw;
        }

        return [];
    }
}
