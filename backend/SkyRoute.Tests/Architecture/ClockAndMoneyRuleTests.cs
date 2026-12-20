using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.xUnit;
using SkyRoute.Domain.Airports;
using SkyRoute.Domain.Routes;
using SkyRoute.Infrastructure.Providers.Simulation;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static SkyRoute.Tests.Architecture.SkyRouteArchitecture;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// Two rules about values every layer handles. The current time comes from a
/// <see cref="TimeProvider"/>, so tests can fix it. Money is <c>decimal</c>:
/// floating point appears only where the code measures the earth.
/// </summary>
public sealed class ClockAndMoneyRuleTests
{
    /// <summary>The getters of the system clock, as the IL names them.</summary>
    private const string SystemClock = @"System\.(DateTime|DateTimeOffset)::get_(Now|UtcNow|Today)\(\)";

    /// <summary>
    /// A called method that converts between decimal and floating point: a cast,
    /// <c>Convert.ToDouble(decimal)</c>, <c>new decimal(double)</c> and the like.
    /// </summary>
    private const string DecimalFloatingPointConversion = @"^(?=.*\bSystem\.Decimal\b)(?=.*\bSystem\.(Double|Single)\b)";

    [Fact]
    public void Nothing_reads_the_system_clock()
    {
        Types()
            .Should().FollowCustomCondition(
                type => !type.CallsMethodMatching(SystemClock),
                "take the current time from a TimeProvider",
                "reads the system clock")
            .Because("a test fixes the time by replacing the TimeProvider, and a direct read escapes it")
            .Check(Loaded);
    }

    [Fact]
    public void Floating_point_is_used_for_geography_only()
    {
        // Coordinates, great-circle distances and the flight times derived from
        // them are measurements, where double is the right type. Anything else
        // that needs a fraction is money, which drifts in binary floating point.
        // A value that only lives inside an expression, such as a cast, leaves no
        // type in the IL: it shows up as a call that converts decimal to double.
        Types().That().AreNot(typeof(Airport), typeof(Route), typeof(SimulatedTimetable))
            .Should().NotDependOnAny(Types(true).That()
                .HaveFullName("System.Double").Or().HaveFullName("System.Single")
                .As("floating point type"))
            .AndShould().FollowCustomCondition(
                type => !type.CallsMethodMatching(DecimalFloatingPointConversion),
                "never convert between decimal and floating point",
                "converts between decimal and floating point")
            .Because("money is decimal, and only coordinates, distances and flight times are measured in floating point")
            .Check(Loaded);
    }
}
