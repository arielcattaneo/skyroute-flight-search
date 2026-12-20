using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;
using SkyRoute.Application.Providers;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static SkyRoute.Tests.Architecture.SkyRouteArchitecture;
using InfrastructureRegistration = SkyRoute.Infrastructure.DependencyInjection;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// The provider seam, as tests: an airline is one internal class behind
/// <see cref="IFlightProvider"/> plus one line in its registration, and no other
/// code knows it by its class. That keeps each airline's pricing inside its own
/// adapter, and lets a new airline arrive without editing anything else.
/// </summary>
public sealed class ProviderSeamTests
{
    [Fact]
    public void Only_the_registration_knows_an_airline_provider_by_its_class()
    {
        var providers = Classes().That().ImplementInterface(typeof(IFlightProvider)).GetObjects(Loaded).ToList();
        Assert.NotEmpty(providers);

        foreach (var provider in providers)
        {
            Types().That().AreNot(provider).And().AreNotNestedIn(provider).And().AreNot(typeof(InfrastructureRegistration))
                .Should().NotDependOnAny(provider)
                .Because("the search reaches every airline through its port, and no airline reuses another's pricing")
                .Check(Loaded);
        }
    }

    [Fact]
    public void Every_airline_provider_is_an_internal_sealed_class_in_the_providers_namespace()
    {
        Classes().That().ImplementInterface(typeof(IFlightProvider))
            .Should().BeInternal()
            .AndShould().BeSealed()
            .AndShould().HaveNameEndingWith("Provider")
            .AndShould().ResideInNamespace("SkyRoute.Infrastructure.Providers")
            .Because("an airline is added as one internal sealed class in that folder, plus one registration line")
            .Check(Loaded);
    }
}
