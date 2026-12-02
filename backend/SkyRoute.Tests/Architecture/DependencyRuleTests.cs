using System.Reflection;
using SkyRoute.Application.Airports;
using SkyRoute.Application.Providers;
using SkyRoute.Domain.Pricing;
using SkyRoute.ServiceDefaults;
using InfrastructureRegistration = SkyRoute.Infrastructure.DependencyInjection;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// The dependency rule, as tests: source code dependencies point inwards, from
/// the API and the infrastructure towards the application and the domain. They
/// read each assembly's references, which list what its compiled code actually
/// uses, so an unused project reference does not count but a single use does.
/// </summary>
public sealed class DependencyRuleTests
{
    private static readonly Assembly Domain = typeof(OfferPrice).Assembly;
    private static readonly Assembly Application = typeof(IAirportCatalog).Assembly;
    private static readonly Assembly Infrastructure = typeof(InfrastructureRegistration).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;
    private static readonly Assembly ServiceDefaults = typeof(ServiceDefaultsExtensions).Assembly;

    private static string Name(Assembly assembly) => assembly.GetName().Name!;

    private static List<string> ReferencesOf(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(reference => reference.Name!).ToList();

    private static bool IsBaseClassLibrary(string name) =>
        name is "System" or "mscorlib" or "netstandard" || name.StartsWith("System.", StringComparison.Ordinal);

    private static bool IsAspNetCore(string name) =>
        name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal);

    private static bool IsOpenTelemetry(string name) =>
        name.StartsWith("OpenTelemetry", StringComparison.Ordinal);

    private static bool IsSkyRoute(string name) =>
        name.StartsWith("SkyRoute.", StringComparison.Ordinal);

    [Fact]
    public void The_domain_depends_on_nothing_but_the_base_class_library()
    {
        Assert.All(ReferencesOf(Domain), name =>
            Assert.True(IsBaseClassLibrary(name), $"The domain references {name}."));
    }

    [Fact]
    public void The_application_depends_on_the_domain_and_a_few_abstractions_only()
    {
        string[] allowed =
        [
            Name(Domain),
            "Microsoft.Extensions.DependencyInjection.Abstractions",
            "Microsoft.Extensions.Logging.Abstractions",
            "Microsoft.Extensions.Options",
        ];

        Assert.All(ReferencesOf(Application), name =>
            Assert.True(IsBaseClassLibrary(name) || allowed.Contains(name), $"The application references {name}."));
    }

    [Fact]
    public void The_infrastructure_never_depends_on_the_api_or_aspnet_core()
    {
        var references = ReferencesOf(Infrastructure);

        Assert.DoesNotContain(Name(Api), references);
        Assert.DoesNotContain(references, IsAspNetCore);
    }

    [Fact]
    public void Inner_layers_never_depend_on_outer_ones()
    {
        Assert.DoesNotContain(Name(Application), ReferencesOf(Domain));
        Assert.DoesNotContain(Name(Infrastructure), ReferencesOf(Application));
        Assert.DoesNotContain(Name(Api), ReferencesOf(Application));
    }

    [Fact]
    public void Telemetry_packages_stay_out_of_the_layers()
    {
        // The domain and the application are already held to short lists of
        // what they may reference. The infrastructure has no such list, so it
        // is checked here: telemetry is the host's business, reached through
        // the service defaults from the API alone.
        var references = ReferencesOf(Infrastructure);

        Assert.DoesNotContain(references, IsOpenTelemetry);
        Assert.DoesNotContain(Name(ServiceDefaults), references);
    }

    [Fact]
    public void The_service_defaults_know_no_skyroute_project()
    {
        Assert.DoesNotContain(ReferencesOf(ServiceDefaults), IsSkyRoute);
    }

    [Fact]
    public void The_infrastructure_exposes_nothing_but_its_registration()
    {
        Assert.Equal([typeof(InfrastructureRegistration)], Infrastructure.GetExportedTypes());
    }

    [Fact]
    public void Every_airline_provider_is_an_infrastructure_adapter()
    {
        var providers = new[] { Domain, Application, Infrastructure, Api }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IFlightProvider)))
            .ToList();

        Assert.NotEmpty(providers);
        Assert.All(providers, provider => Assert.Same(Infrastructure, provider.Assembly));
    }
}
