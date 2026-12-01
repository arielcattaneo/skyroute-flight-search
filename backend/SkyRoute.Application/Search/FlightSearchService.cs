using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkyRoute.Domain.Flights;
using SkyRoute.Application.Providers;

namespace SkyRoute.Application.Search;

/// <summary>
/// Searches every registered provider at once and gathers what comes back.
/// It knows no provider by name and does not touch prices: it fans out,
/// collects and normalises.
/// </summary>
/// <remarks>
/// Every provider is treated as a remote call that can be slow or fail: each
/// one gets its own deadline, and one provider failing or timing out does not
/// fail the search. The result says which providers answered.
/// </remarks>
public sealed class FlightSearchService(
    IEnumerable<IFlightProvider> providers,
    IOptions<FlightSearchOptions> options,
    TimeProvider timeProvider,
    ILogger<FlightSearchService> logger)
{
    private readonly IReadOnlyList<IFlightProvider> providers = providers.ToList();

    /// <summary>Searches all providers in parallel.</summary>
    /// <param name="criteria">What the traveller is looking for.</param>
    /// <param name="cancellationToken">Cancelled when the caller gives up, for example when the HTTP request is aborted.</param>
    /// <exception cref="OperationCanceledException">The caller cancelled the search.</exception>
    public async Task<FlightSearchResult> SearchAsync(
        FlightSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var answers = await Task.WhenAll(providers.Select(provider => AskAsync(provider, criteria, cancellationToken)));

        // Normalisation: a search for today must not offer flights that have
        // already left.
        var now = timeProvider.GetUtcNow();
        var bookable = answers
            .Select(answer => answer with { Offers = answer.Offers.Where(offer => offer.Departure > now).ToList() })
            .ToList();

        return new FlightSearchResult(
            bookable.SelectMany(answer => answer.Offers).ToList(),
            bookable.Select(answer => new ProviderResult(answer.Provider, answer.Status, answer.Offers.Count)).ToList());
    }

    private async Task<ProviderAnswer> AskAsync(
        IFlightProvider provider,
        FlightSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var timeout = options.Value.ProviderTimeout;
        using var providerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            // WaitAsync enforces the deadline even if the provider ignores its token.
            var offers = await provider
                .SearchAsync(criteria, providerCancellation.Token)
                .WaitAsync(timeout, timeProvider, cancellationToken);

            return new ProviderAnswer(provider.Name, ProviderStatus.Succeeded, offers);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller gave up. That is not the provider's fault: let it propagate.
            throw;
        }
        catch (TimeoutException)
        {
            // Tell a cooperative provider to stop working on an answer nobody will read.
            await providerCancellation.CancelAsync();
            logger.LogWarning(
                "Provider {Provider} did not answer within {Timeout}; the search continues without it.",
                provider.Name,
                timeout);

            return new ProviderAnswer(provider.Name, ProviderStatus.TimedOut, []);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Provider {Provider} failed; the search continues without it.",
                provider.Name);

            return new ProviderAnswer(provider.Name, ProviderStatus.Failed, []);
        }
    }

    private sealed record ProviderAnswer(string Provider, ProviderStatus Status, IReadOnlyList<FlightOffer> Offers);
}
