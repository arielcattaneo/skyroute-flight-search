using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkyRoute.Application.Providers;
using SkyRoute.Application.Search;
using SkyRoute.Domain.Flights;
using SkyRoute.Infrastructure.Airports;
using SkyRoute.Tests.TestDoubles;

namespace SkyRoute.Tests.Application.Search;

public sealed class FlightSearchServiceTests
{
    private static readonly InMemoryAirportCatalog Catalog = new();

    // Noon in Buenos Aires on 1 December 2026.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Tomorrow = Now.AddDays(1);

    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(200);

    private static readonly FlightSearchCriteria Criteria =
        new(Catalog.Find("EZE")!, Catalog.Find("MAD")!, new DateOnly(2026, 12, 2), 2, CabinClass.Economy);

    private static FlightSearchService Service(params IFlightProvider[] providers) =>
        Service(ShortTimeout, providers);

    private static FlightSearchService Service(TimeSpan providerTimeout, params IFlightProvider[] providers) =>
        new(
            providers,
            Options.Create(new FlightSearchOptions { ProviderTimeout = providerTimeout }),
            new FixedTimeProvider(Now),
            NullLogger<FlightSearchService>.Instance);

    [Fact]
    public async Task Collects_the_offers_of_every_provider()
    {
        var service = Service(
            new AnsweringProvider("Alpha", Tomorrow, Tomorrow.AddHours(3)),
            new AnsweringProvider("Beta", Tomorrow.AddHours(1)));

        var result = await service.SearchAsync(Criteria, CancellationToken.None);

        Assert.Equal(3, result.Offers.Count);
        Assert.Equal(
            [
                new ProviderResult("Alpha", ProviderStatus.Succeeded, 2),
                new ProviderResult("Beta", ProviderStatus.Succeeded, 1),
            ],
            result.Providers);
    }

    [Fact]
    public async Task A_provider_that_fails_does_not_fail_the_search()
    {
        var service = Service(new FailingProvider("Broken"), new AnsweringProvider("Alpha", Tomorrow));

        var result = await service.SearchAsync(Criteria, CancellationToken.None);

        Assert.Equal("Alpha", Assert.Single(result.Offers).Provider);
        Assert.Contains(new ProviderResult("Broken", ProviderStatus.Failed, 0), result.Providers);
        Assert.Contains(new ProviderResult("Alpha", ProviderStatus.Succeeded, 1), result.Providers);
    }

    [Fact]
    public async Task A_provider_that_never_answers_times_out_even_if_it_ignores_cancellation()
    {
        var service = Service(new SilentProvider("Silent"), new AnsweringProvider("Alpha", Tomorrow));

        var result = await service.SearchAsync(Criteria, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("Alpha", Assert.Single(result.Offers).Provider);
        Assert.Contains(new ProviderResult("Silent", ProviderStatus.TimedOut, 0), result.Providers);
    }

    [Fact]
    public async Task A_provider_that_times_out_is_told_to_stop()
    {
        var slow = new CooperativeSlowProvider("Slow");

        var result = await Service(slow).SearchAsync(Criteria, CancellationToken.None);

        Assert.Equal(ProviderStatus.TimedOut, Assert.Single(result.Providers).Status);
        await slow.Cancelled.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Every_provider_failing_still_returns_a_result()
    {
        var service = Service(new FailingProvider("Broken"), new SilentProvider("Silent"));

        var result = await service.SearchAsync(Criteria, CancellationToken.None);

        Assert.Empty(result.Offers);
        Assert.Equal(
            [ProviderStatus.Failed, ProviderStatus.TimedOut],
            result.Providers.Select(provider => provider.Status));
    }

    [Fact]
    public async Task The_caller_cancelling_cancels_the_search()
    {
        using var caller = new CancellationTokenSource();
        var search = Service(new SilentProvider("Silent")).SearchAsync(Criteria, caller.Token);

        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);
    }

    [Fact]
    public async Task Flights_that_have_already_departed_are_left_out()
    {
        var service = Service(new AnsweringProvider("Alpha", Now.AddHours(-1), Now, Now.AddMinutes(1)));

        var result = await service.SearchAsync(Criteria, CancellationToken.None);

        Assert.Equal(Now.AddMinutes(1), Assert.Single(result.Offers).Departure);
        Assert.Equal(1, Assert.Single(result.Providers).OfferCount);
    }

    [Fact]
    public async Task Each_provider_call_is_a_span_of_its_own_under_the_search()
    {
        using var spans = new RecordedSpans();
        var service = Service(
            new AnsweringProvider("Alpha", Tomorrow, Tomorrow.AddHours(3)),
            new FailingProvider("Broken"),
            new SilentProvider("Silent"));

        await service.SearchAsync(Criteria, CancellationToken.None);

        var search = Assert.Single(spans.Named("search flights"));
        Assert.Equal("EZE", search.GetTagItem("skyroute.origin"));
        Assert.Equal("MAD", search.GetTagItem("skyroute.destination"));
        Assert.Equal("2026-12-02", search.GetTagItem("skyroute.departure_date"));
        Assert.Equal(2, search.GetTagItem("skyroute.passengers"));
        Assert.Equal("Economy", search.GetTagItem("skyroute.cabin"));
        Assert.Equal(2, search.GetTagItem("skyroute.offer_count"));
        Assert.Equal(ActivityStatusCode.Unset, search.Status);

        var calls = spans.Named("search provider")
            .OrderBy(call => (string?)call.GetTagItem("skyroute.provider"), StringComparer.Ordinal)
            .ToList();
        Assert.All(calls, call => Assert.Equal(search.SpanId, call.ParentSpanId));
        Assert.Equal(
            [
                ("search Alpha", "Alpha", "Succeeded", 2, ActivityStatusCode.Unset),
                ("search Broken", "Broken", "Failed", 0, ActivityStatusCode.Error),
                ("search Silent", "Silent", "TimedOut", 0, ActivityStatusCode.Error),
            ],
            calls.Select(call => (
                call.DisplayName,
                (string?)call.GetTagItem("skyroute.provider"),
                (string?)call.GetTagItem("skyroute.provider.status"),
                (int?)call.GetTagItem("skyroute.provider.offer_count"),
                call.Status)));
    }

    [Fact]
    public async Task Each_search_is_logged_with_what_was_asked_and_how_each_provider_answered()
    {
        var logs = new CapturingLoggerProvider();
        var service = new FlightSearchService(
            [new AnsweringProvider("Alpha", Tomorrow), new FailingProvider("Broken")],
            Options.Create(new FlightSearchOptions { ProviderTimeout = ShortTimeout }),
            new FixedTimeProvider(Now),
            logs.LoggerFor<FlightSearchService>());

        await service.SearchAsync(Criteria, CancellationToken.None);

        var entry = Assert.Single(logs.Entries, entry => entry.Level == LogLevel.Information);
        Assert.Equal(
            "Flight search EZE-MAD on 2026-12-02, Economy, passengers: 2, offers: 1, providers: Alpha Succeeded (1), Broken Failed (0).",
            entry.Message);
    }

    [Fact]
    public async Task A_failed_provider_call_carries_its_exception_on_its_span()
    {
        using var spans = new RecordedSpans();

        await Service(new FailingProvider("Broken")).SearchAsync(Criteria, CancellationToken.None);

        var call = Assert.Single(spans.Named("search provider"));
        Assert.Contains(call.Events, activityEvent => activityEvent.Name == "exception");
    }

    [Fact]
    public async Task Providers_are_asked_in_parallel()
    {
        // Three silent providers with a 500 ms deadline each: in sequence this
        // would take at least 1.5 s, in parallel about 0.5 s. The deadline is
        // longer than elsewhere so a busy machine still leaves a wide margin.
        var timeout = TimeSpan.FromMilliseconds(500);
        var service = Service(timeout, new SilentProvider("A"), new SilentProvider("B"), new SilentProvider("C"));
        var started = TimeProvider.System.GetTimestamp();

        await service.SearchAsync(Criteria, CancellationToken.None);

        Assert.True(TimeProvider.System.GetElapsedTime(started) < timeout * 3);
    }
}
