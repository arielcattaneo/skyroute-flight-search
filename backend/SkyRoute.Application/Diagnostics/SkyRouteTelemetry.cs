using System.Diagnostics;

namespace SkyRoute.Application.Diagnostics;

/// <summary>
/// Where the use cases record their traces. The source belongs to the base
/// class library, so the application needs no telemetry package: whoever hosts
/// it decides whether anything listens, and where the spans are sent.
/// </summary>
public static class SkyRouteTelemetry
{
    /// <summary>The name a tracer subscribes to, to receive the use cases' spans.</summary>
    public const string SourceName = "SkyRoute";

    internal static readonly ActivitySource Source = new(SourceName);
}
