using ArchUnitNET.Fluent.Slices;
using ArchUnitNET.xUnit;
using SkyRoute.Application.Providers;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static SkyRoute.Tests.Architecture.SkyRouteArchitecture;
using InfrastructureRegistration = SkyRoute.Infrastructure.DependencyInjection;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// The dependency rule, as tests: source code dependencies point inwards, from
/// the API and the infrastructure towards the application and the domain.
/// ArchUnitNET reads the compiled IL of every type, so a rule fails on the first
/// type that uses something it may not, and names that type and what it used.
/// An allowed list is written as "depends on nothing outside it", over every
/// type the code refers to (<c>Types(true)</c>), because that is the form that
/// also sees types from packages and the base class library.
/// </summary>
public sealed class DependencyRuleTests
{
    [Fact]
    public void The_domain_depends_on_nothing_but_the_base_class_library()
    {
        Types().That().Are(DomainTypes)
            .Should().NotDependOnAny(Types(true).That()
                .DoNotResideInAssembly(DomainAssembly)
                .And().DoNotResideInAssemblyMatching(BaseClassLibrary)
                .As("type outside the domain and the base class library"))
            .Because("the domain holds our own concepts and rules, with no package and no framework")
            .Check(Loaded);
    }

    [Fact]
    public void The_application_depends_on_the_domain_and_a_few_abstractions_only()
    {
        Types().That().Are(ApplicationTypes)
            .Should().NotDependOnAny(Types(true).That()
                .DoNotResideInAssembly(ApplicationAssembly, DomainAssembly)
                .And().DoNotResideInAssemblyMatching(BaseClassLibrary)
                .And().DoNotResideInAssemblyMatching(
                    @"^Microsoft\.Extensions\.(DependencyInjection\.Abstractions|Logging\.Abstractions|Options),")
                .As("type outside the application, the domain, the base class library and the abstractions for logging, options and DI"))
            .Because("use cases depend on ports and abstractions, never on an implementation")
            .Check(Loaded);
    }

    [Fact]
    public void The_infrastructure_never_depends_on_the_api_or_aspnet_core()
    {
        Types().That().Are(InfrastructureTypes)
            .Should().NotDependOnAny(Types(true).That()
                .ResideInAssembly(ApiAssembly)
                .Or().ResideInAssemblyMatching(@"^Microsoft\.AspNetCore(\.[^,]+)?,")
                .As("type of the API or ASP.NET Core"))
            .Because("adapters serve the application's ports and know nothing about HTTP")
            .Check(Loaded);
    }

    [Fact]
    public void Inner_layers_never_depend_on_outer_ones()
    {
        // A project reference the other way round would be a cycle, which does
        // not compile, so this rule can only fail if the projects are rewired.
        Types().That().Are(DomainTypes)
            .Should().NotDependOnAny(Types().That().Are(ApplicationTypes).Or().Are(InfrastructureTypes).Or().Are(ApiTypes))
            .And(Types().That().Are(ApplicationTypes)
                .Should().NotDependOnAny(Types().That().Are(InfrastructureTypes).Or().Are(ApiTypes)))
            .Check(Loaded);
    }

    [Fact]
    public void The_domain_areas_never_depend_on_each_other_in_a_circle()
    {
        // Each namespace under the domain (Airports, Routes, Flights, Pricing,
        // Travellers, Bookings) is an area. Dependencies between areas may go one
        // way only, so any area can be read, tested and changed starting from
        // the ones it uses.
        var areas = SliceRuleDefinition.Slices().Matching("SkyRoute.Domain.(*)");

        // A slice rule that matches nothing passes, so first check the areas exist.
        Assert.True(areas.GetObjects(Loaded).Count() > 1, "The domain should have more than one area.");

        areas.Should().BeFreeOfCycles().Check(Loaded);
    }

    [Fact]
    public void Telemetry_packages_stay_out_of_the_layers()
    {
        // The domain and the application are already held to short lists of
        // what they may use. The infrastructure has no such list, so it is
        // checked here: telemetry is the host's business, reached through the
        // service defaults from the API alone.
        Types().That().Are(InfrastructureTypes)
            .Should().NotDependOnAny(Types(true).That()
                .ResideInAssemblyMatching(@"^OpenTelemetry(\.[^,]+)?,")
                .Or().ResideInAssembly(ServiceDefaultsAssembly)
                .As("type of OpenTelemetry or the service defaults"))
            .Because("where telemetry goes is decided by the host")
            .Check(Loaded);
    }

    [Fact]
    public void The_service_defaults_know_no_skyroute_project()
    {
        Types().That().Are(ServiceDefaultsTypes)
            .Should().NotDependOnAny(Types(true).That()
                .ResideInAssemblyMatching(@"^SkyRoute\.")
                .And().DoNotResideInAssembly(ServiceDefaultsAssembly)
                .As("type of another SkyRoute project"))
            .Because("the service defaults stay generic, and only the API references them")
            .Check(Loaded);
    }

    [Fact]
    public void The_infrastructure_exposes_nothing_but_its_registration()
    {
        Types().That().Are(InfrastructureTypes).And().AreNot(typeof(InfrastructureRegistration))
            .Should().NotBePublic()
            .Because("the rest of the system reaches an adapter only through its port")
            .Check(Loaded);
    }

    [Fact]
    public void Every_airline_provider_is_an_infrastructure_adapter()
    {
        Classes().That().ImplementInterface(typeof(IFlightProvider))
            .Should().ResideInAssembly(InfrastructureAssembly)
            .Because("an airline is an outside system, reached through an adapter")
            .Check(Loaded);
    }
}
