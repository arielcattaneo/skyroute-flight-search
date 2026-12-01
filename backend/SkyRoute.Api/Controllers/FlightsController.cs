using Microsoft.AspNetCore.Mvc;
using SkyRoute.Api.Contracts;
using SkyRoute.Api.Validation;
using SkyRoute.Application.Search;

namespace SkyRoute.Api.Controllers;

/// <summary>Flight search across every airline provider.</summary>
[ApiController]
[Route("api/flights")]
public sealed class FlightsController(FlightSearchService search, FlightSearchRequestValidator validator)
    : ControllerBase
{
    /// <summary>Searches every airline provider for flights on a route and date.</summary>
    /// <remarks>
    /// Returns 200 whenever the request is valid, even if some providers failed
    /// or timed out; the providers list says which ones answered. Offers come in
    /// no particular order: sorting is the client's job.
    /// </remarks>
    /// <response code="200">The offers found and the outcome for each provider.</response>
    /// <response code="400">The request is invalid. The errors are keyed by query parameter name.</response>
    [HttpGet("search")]
    [ProducesResponseType<FlightSearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<FlightSearchResponse>> Search(
        [FromQuery] FlightSearchRequest request,
        CancellationToken cancellationToken)
    {
        if (!validator.TryCreateCriteria(request, ModelState, out var criteria))
        {
            return ValidationProblem(ModelState);
        }

        var result = await search.SearchAsync(criteria, cancellationToken);

        return FlightSearchResponse.From(result);
    }
}
