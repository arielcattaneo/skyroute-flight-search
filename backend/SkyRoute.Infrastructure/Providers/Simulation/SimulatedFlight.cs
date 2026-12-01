namespace SkyRoute.Infrastructure.Providers.Simulation;

/// <summary>A flight generated from a simulated timetable, before the airline prices it.</summary>
/// <param name="FlightNumber">Flight number, the same in every run.</param>
/// <param name="Departure">Departure instant, in the origin airport's local time.</param>
/// <param name="Arrival">Arrival instant.</param>
/// <param name="FareFactor">The scheduled departure's fare factor.</param>
internal readonly record struct SimulatedFlight(
    string FlightNumber,
    DateTimeOffset Departure,
    DateTimeOffset Arrival,
    decimal FareFactor);
