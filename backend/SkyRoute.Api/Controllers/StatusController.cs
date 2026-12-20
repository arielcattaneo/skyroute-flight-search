using Microsoft.AspNetCore.Mvc;
using SkyRoute.Api.Contracts;

namespace SkyRoute.Api.Controllers;

/// <summary>Liveness check used by the frontend to confirm it can reach the API.</summary>
[ApiController]
[Route("api/status")]
public sealed class StatusController(IHostEnvironment environment, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>Name reported in <see cref="StatusResponse.Service"/>.</summary>
    public const string ServiceName = "SkyRoute API";

    /// <summary>Reports that the API is up, and which environment answered.</summary>
    [HttpGet]
    [ProducesResponseType<StatusResponse>(StatusCodes.Status200OK)]
    public ActionResult<StatusResponse> Get() =>
        new StatusResponse(ServiceName, environment.EnvironmentName, timeProvider.GetUtcNow());
}
