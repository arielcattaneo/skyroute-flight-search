namespace SkyRoute.Infrastructure.Providers.Simulation;

/// <summary>One daily departure in a simulated airline's timetable.</summary>
/// <param name="LocalTime">Departure time, local to the origin airport.</param>
/// <param name="FareFactor">
/// How this departure's base fare compares with the airline's standard fare:
/// below 1 for cheaper times of day, above 1 for busier ones.
/// </param>
internal readonly record struct ScheduledDeparture(TimeOnly LocalTime, decimal FareFactor);
