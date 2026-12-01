using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SkyRoute.Domain.Flights;

namespace SkyRoute.Api.Contracts;

/// <summary>
/// Query parameters of a flight search. The shape is checked here; whether the
/// airports exist and the date is bookable is checked by
/// <see cref="Validation.FlightSearchRequestValidator"/>.
/// </summary>
/// <remarks>
/// Value types are nullable so that a missing value is reported as missing
/// and a malformed one as malformed, each with a single message.
/// </remarks>
public sealed class FlightSearchRequest
{
    /// <summary>IATA code of the departure airport, for example "EZE". Case is ignored.</summary>
    [FromQuery(Name = "origin")]
    [Display(Name = "origin")]
    [Required]
    public string? Origin { get; init; }

    /// <summary>IATA code of the arrival airport, for example "MAD". Case is ignored.</summary>
    [FromQuery(Name = "destination")]
    [Display(Name = "destination")]
    [Required]
    public string? Destination { get; init; }

    /// <summary>
    /// Departure date as yyyy-MM-dd, in the origin airport's local calendar.
    /// From today at the origin up to 365 days ahead.
    /// </summary>
    [FromQuery(Name = "departureDate")]
    [Display(Name = "departure date")]
    [Required]
    public DateOnly? DepartureDate { get; init; }

    /// <summary>Number of passengers travelling together, from 1 to 9.</summary>
    [FromQuery(Name = "passengers")]
    [Display(Name = "passengers")]
    [Required]
    [Range(
        FlightSearchCriteria.MinPassengers,
        FlightSearchCriteria.MaxPassengers,
        ErrorMessage = "The number of passengers must be between {1} and {2}.")]
    public int? Passengers { get; init; }

    /// <summary>Cabin class: Economy, Business or FirstClass.</summary>
    [FromQuery(Name = "cabinClass")]
    [Display(Name = "cabin class")]
    [Required]
    public CabinClass? CabinClass { get; init; }
}
