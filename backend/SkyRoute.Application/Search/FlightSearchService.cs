using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkyRoute.Application.Diagnostics;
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
/// <para>
/// Each search is traced as a span, and each provider call as a child span of
/// its own with the provider's name, its status and the number of offers it
/// returned, so a trace shows the providers being asked side by side.
/// </para>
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
        using var activity = SkyRouteTelemetry.Source.StartActivity("search flights");
        activity?.SetTag("skyroute.origin", criteria.Route.Origin.Code);
        activity?.SetTag("skyroute.destination", criteria.Route.Destination.Code);
        activity?.SetTag("skyroute.departure_date", criteria.DepartureDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        activity?.SetTag("skyroute.passengers", criteria.Passengers);
        activity?.SetTag("skyroute.cabin", criteria.Cabin.ToString());

        var answers = await Task.WhenAll(providers.Select(provider => AskAsync(provider, criteria, cancellationToken)));

        // Normalisation: a search for today must not offer flights that have
        // already left.
        var now = timeProvider.GetUtcNow();
        var bookable = answers
            .Select(answer => answer with { Offers = answer.Offers.Where(offer => offer.Departure > now).ToList() })
            .ToList();

        var result = new FlightSearchResult(
            bookable.SelectMany(answer => answer.Offers).ToList(),
            bookable.Select(answer => new ProviderResult(answer.Provider, answer.Status, answer.Offers.Count)).ToList());

        activity?.SetTag("skyroute.offer_count", result.Offers.Count);

        // What was asked and how each provider answered. Nothing about the
        // traveller: a search carries no personal data.
        logger.LogInformation(
            "Flight search {Origin}-{Destination} on {DepartureDate}, {Cabin}, passengers: {Passengers}, offers: {OfferCount}, providers: {ProviderOutcomes}.",
            criteria.Route.Origin.Code,
            criteria.Route.Destination.Code,
            criteria.DepartureDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            criteria.Cabin,
            criteria.Passengers,
            result.Offers.Count,
            string.Join(", ", result.Providers.Select(provider => $"{provider.Provider} {provider.Status} ({provider.OfferCount})")));

        return result;
    }

    private async Task<ProviderAnswer> AskAsync(
        IFlightProvider provider,
        FlightSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var timeout = options.Value.ProviderTimeout;
        using var providerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // A child of the search span. The display name carries the provider's
        // name so each call reads on its own in a trace view.
        using var activity = SkyRouteTelemetry.Source.StartActivity("search provider");
        if (activity is not null)
        {
            activity.DisplayName = $"search {provider.Name}";
            activity.SetTag("skyroute.provider", provider.Name);
        }

        try
        {
            // WaitAsync enforces the deadline even if the provider ignores its token.
            var offers = await provider
                .SearchAsync(criteria, providerCancellation.Token)
                .WaitAsync(timeout, timeProvider, cancellationToken);

            Record(activity, ProviderStatus.Succeeded, offers.Count);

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
            Record(activity, ProviderStatus.TimedOut, 0, $"No answer within {timeout}.");

            return new ProviderAnswer(provider.Name, ProviderStatus.TimedOut, []);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "Provider {Provider} failed; the search continues without it.",
                provider.Name);
            activity?.AddException(exception);
            Record(activity, ProviderStatus.Failed, 0, exception.Message);

            return new ProviderAnswer(provider.Name, ProviderStatus.Failed, []);
        }
    }

    /// <summary>
    /// Records how a provider call ended. A provider that failed or timed out
    /// marks its span as an error; the search span is not, because the search
    /// itself still answers.
    /// </summary>
    private static void Record(Activity? activity, ProviderStatus status, int offerCount, string? error = null)
    {
        if (activity is null)
        {
            return;
        }

        activity.SetTag("skyroute.provider.status", status.ToString());
        activity.SetTag("skyroute.provider.offer_count", offerCount);

        if (status != ProviderStatus.Succeeded)
        {
            activity.SetStatus(ActivityStatusCode.Error, error);
        }
    }

    private sealed record ProviderAnswer(string Provider, ProviderStatus Status, IReadOnlyList<FlightOffer> Offers);
}
