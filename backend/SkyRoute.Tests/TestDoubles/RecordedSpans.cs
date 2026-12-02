using System.Collections.Concurrent;
using System.Diagnostics;
using SkyRoute.Application.Diagnostics;

namespace SkyRoute.Tests.TestDoubles;

/// <summary>
/// Records the spans the use cases emit while it is alive. It starts a trace
/// of its own and keeps only spans from that trace, so tests running in
/// parallel never see each other's spans.
/// </summary>
public sealed class RecordedSpans : IDisposable
{
    private readonly Activity root;
    private readonly ActivityListener listener;
    private readonly ConcurrentQueue<Activity> stopped = new();

    public RecordedSpans()
    {
        root = new Activity("test").Start();
        var traceId = root.TraceId;

        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SkyRouteTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> options) =>
                options.TraceId == traceId ? ActivitySamplingResult.AllDataAndRecorded : ActivitySamplingResult.None,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId)
                {
                    stopped.Enqueue(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
    }

    /// <summary>The finished spans with the given operation name.</summary>
    public IReadOnlyList<Activity> Named(string operationName) =>
        stopped.Where(activity => activity.OperationName == operationName).ToList();

    public void Dispose()
    {
        listener.Dispose();
        root.Stop();
    }
}
