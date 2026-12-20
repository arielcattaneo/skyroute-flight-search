using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static SkyRoute.Tests.Architecture.SkyRouteArchitecture;

namespace SkyRoute.Tests.Architecture;

/// <summary>
/// Two rules about values every layer handles: the current time comes from a
/// <see cref="TimeProvider"/>, so tests can fix it.
/// </summary>
public sealed class ClockAndMoneyRuleTests
{
    /// <summary>The getters of the system clock, as the IL names them.</summary>
    private const string SystemClock = @"System\.(DateTime|DateTimeOffset)::get_(Now|UtcNow|Today)\(\)";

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
}
