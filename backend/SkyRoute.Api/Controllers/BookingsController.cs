using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using SkyRoute.Api.Contracts;
using SkyRoute.Api.Validation;
using SkyRoute.Application.Bookings;
using SkyRoute.Domain.Bookings;
using SkyRoute.Domain.Pricing;

namespace SkyRoute.Api.Controllers;

/// <summary>Booking a flight offer, and reading a booking back.</summary>
[ApiController]
[Route("api/bookings")]
public sealed class BookingsController(
    BookingService bookings,
    BookingRequestValidator validator,
    ILogger<BookingsController> logger) : ControllerBase
{
    /// <summary>Books a flight offer found by a search.</summary>
    /// <remarks>
    /// The server runs the search again, finds the offer by its id and books it
    /// at the price it calculates now. Each check has its own answer: an
    /// invalid request is a 400 with the errors keyed by field; an offer that
    /// is no longer there, or that now costs something other than the total
    /// the traveller confirmed, is a 409 and nothing is booked.
    /// </remarks>
    /// <response code="201">Booked. The Location header points to the booking.</response>
    /// <response code="400">The request is invalid. The errors are keyed by the JSON path of each field.</response>
    /// <response code="409">Nothing was booked: the offer is no longer available, or its price changed. The type says which.</response>
    [HttpPost]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<BookingResponse>> Create(
        [FromBody] BookingRequest request,
        CancellationToken cancellationToken)
    {
        if (!validator.TryCreateOrder(request, ModelState, out var order))
        {
            return ValidationProblem(ModelState);
        }

        var offer = await bookings.FindOfferAsync(order.Criteria, order.OfferId, cancellationToken);
        if (offer is null)
        {
            logger.LogInformation(
                "Offer {OfferId} is no longer available on {Route} on {DepartureDate}; nothing was booked.",
                order.OfferId,
                order.Criteria.Route.ToString(),
                order.Criteria.DepartureDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            return Problem(
                type: BookingProblemTypes.OfferUnavailable,
                title: "The flight is no longer available.",
                detail: "It has departed, or its airline did not answer just now. Nothing was booked; search again.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (offer.Price.Total != order.ExpectedTotal)
        {
            logger.LogInformation(
                "Offer {OfferId} now costs {CurrentTotal} {Currency} in total, not the {ExpectedTotal} the traveller confirmed; nothing was booked.",
                offer.Id,
                offer.Price.Total,
                OfferPrice.Currency,
                order.ExpectedTotal);

            return Problem(
                type: BookingProblemTypes.PriceChanged,
                title: "The price has changed.",
                detail: $"Nothing was booked. The total is now {Usd(offer.Price.Total)}, not {Usd(order.ExpectedTotal)}.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var booking = await bookings.BookAsync(
            offer, order.ExpectedTotal, order.Travellers, order.ContactEmail, cancellationToken);

        return CreatedAtAction(nameof(Get), new { reference = booking.Reference.Value }, BookingResponse.From(booking));
    }

    /// <summary>Reads a booking by its reference, in any case.</summary>
    /// <response code="200">The booking.</response>
    /// <response code="404">No booking has that reference.</response>
    [HttpGet("{reference}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<BookingResponse>> Get(string reference, CancellationToken cancellationToken)
    {
        var booking = BookingReference.TryParse(reference, out var parsed)
            ? await bookings.FindAsync(parsed, cancellationToken)
            : null;

        if (booking is null)
        {
            return Problem(
                title: "Booking not found.",
                detail: $"No booking has the reference '{reference}'.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return BookingResponse.From(booking);
    }

    private static string Usd(decimal amount) =>
        string.Create(CultureInfo.InvariantCulture, $"{OfferPrice.Currency} {amount:N2}");
}
