namespace SkyRoute.Api.Contracts;

/// <summary>
/// Liveness information about the API, used by the frontend to confirm it can
/// reach the backend.
/// </summary>
/// <param name="Service">Human-readable name of the service that answered.</param>
/// <param name="Environment">Hosting environment name, for example "Development".</param>
/// <param name="ServerTime">Current server time, in UTC.</param>
public sealed record StatusResponse(string Service, string Environment, DateTimeOffset ServerTime);
