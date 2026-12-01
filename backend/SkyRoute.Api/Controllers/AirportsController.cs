using Microsoft.AspNetCore.Mvc;
using SkyRoute.Api.Contracts;
using SkyRoute.Application.Airports;

namespace SkyRoute.Api.Controllers;

/// <summary>The airports travellers can choose from.</summary>
[ApiController]
[Route("api/airports")]
public sealed class AirportsController(IAirportCatalog airports) : ControllerBase
{
    /// <summary>Lists every airport that can be used as origin or destination.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AirportResponse>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AirportResponse>> Get() =>
        airports.All.Select(AirportResponse.From).ToList();
}
