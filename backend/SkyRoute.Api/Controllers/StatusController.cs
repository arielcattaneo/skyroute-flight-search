using Microsoft.AspNetCore.Mvc;
using SkyRoute.Api.Contracts;

namespace SkyRoute.Api.Controllers;

[ApiController]
[Route("api/status")]
public sealed class StatusController(IHostEnvironment environment) : ControllerBase
{
    public const string ServiceName = "SkyRoute API";

    /// <summary>Reports that the API is up, and which environment answered.</summary>
    [HttpGet]
    [ProducesResponseType<StatusResponse>(StatusCodes.Status200OK)]
    public ActionResult<StatusResponse> Get() =>
        new StatusResponse(ServiceName, environment.EnvironmentName, DateTimeOffset.UtcNow);
}
