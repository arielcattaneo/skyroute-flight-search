using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using SkyRoute.Application.Airports;
using SkyRoute.Domain.Pricing;
using SkyRoute.ServiceDefaults;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Assembly = System.Reflection.Assembly;
using InfrastructureRegistration = SkyRoute.Infrastructure.DependencyInjection;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// The backend as the architecture tests see it: every type compiled into the
/// four layers and the service defaults, read once from their IL by ArchUnitNET
/// and shared by every rule. The test assembly is not loaded, so its fakes are
/// not part of the system the rules judge.
/// </summary>
internal static class SkyRouteArchitecture
{
    public static readonly Assembly DomainAssembly = typeof(OfferPrice).Assembly;
    public static readonly Assembly ApplicationAssembly = typeof(IAirportCatalog).Assembly;
    public static readonly Assembly InfrastructureAssembly = typeof(InfrastructureRegistration).Assembly;
    public static readonly Assembly ApiAssembly = typeof(Program).Assembly;
    public static readonly Assembly ServiceDefaultsAssembly = typeof(ServiceDefaultsExtensions).Assembly;

    public static readonly ArchUnitNET.Domain.Architecture Loaded = new ArchLoader()
        .LoadAssemblies(DomainAssembly, ApplicationAssembly, InfrastructureAssembly, ApiAssembly, ServiceDefaultsAssembly)
        .Build();

    public static readonly IObjectProvider<IType> DomainTypes =
        Types().That().ResideInAssembly(DomainAssembly).As("domain types");

    public static readonly IObjectProvider<IType> ApplicationTypes =
        Types().That().ResideInAssembly(ApplicationAssembly).As("application types");

    public static readonly IObjectProvider<IType> InfrastructureTypes =
        Types().That().ResideInAssembly(InfrastructureAssembly).As("infrastructure types");

    public static readonly IObjectProvider<IType> ApiTypes =
        Types().That().ResideInAssembly(ApiAssembly).As("API types");

    public static readonly IObjectProvider<IType> ServiceDefaultsTypes =
        Types().That().ResideInAssembly(ServiceDefaultsAssembly).As("service defaults types");

    /// <summary>
    /// Matches the full name of a base class library assembly, such as
    /// <c>System.Private.CoreLib, Version=10.0.0.0, ...</c>. Types outside the
    /// loaded assemblies are matched by their assembly, as the compiled
    /// references name it.
    /// </summary>
    public const string BaseClassLibrary = @"^(System|System\.[^,]+|mscorlib|netstandard),";
}
