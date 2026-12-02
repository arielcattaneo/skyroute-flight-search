using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using SkyRoute.Domain.Flights;

namespace SkyRoute.Api.Contracts;

/// <summary>
/// A flight search: the query parameters of GET /api/flights/search, and the
/// search part of a booking request. The shape is checked here; whether the
/// airports exist and the date is bookable is checked by
/// <see cref="Validation.FlightSearchRequestValidator"/>.
/// </summary>
/// <remarks>
/// <para>
/// Value types are nullable so that a missing value is reported as missing
/// and a malformed one as malformed, each with a single message.
/// </para>
/// <para>
/// Each property also carries a <see cref="DescriptionAttribute"/>, which is
/// what the OpenAPI document shows for a query parameter. The XML comments do
/// not reach it, because the query names are camelCase and the OpenAPI XML
/// comment generator matches parameters by C# property name.
/// </para>
/// </remarks>
public sealed class FlightSearchRequest
{
    /// <summary>IATA code of the departure airport, for example "EZE". Case is ignored.</summary>
    [FromQuery(Name = "origin")]
    [Description("IATA code of the departure airport, for example EZE. Case is ignored.")]
    [Display(Name = "origin")]
    [Required]
    public string? Origin { get; init; }

    /// <summary>IATA code of the arrival airport, for example "MAD". Case is ignored.</summary>
    [FromQuery(Name = "destination")]
    [Description("IATA code of the arrival airport, for example MAD. Case is ignored.")]
    [Display(Name = "destination")]
    [Required]
    public string? Destination { get; init; }

    /// <summary>
    /// Departure date as yyyy-MM-dd, in the origin airport's local calendar.
    /// From today at the origin up to 365 days ahead.
    /// </summary>
    [FromQuery(Name = "departureDate")]
    [Description("Departure date (yyyy-MM-dd) in the origin airport's local calendar, from today there up to 365 days ahead.")]
    [Display(Name = "departure date")]
    [Required]
    public DateOnly? DepartureDate { get; init; }

    /// <summary>Number of passengers travelling together, from 1 to 9.</summary>
    [FromQuery(Name = "passengers")]
    [Description("Number of passengers travelling together, from 1 to 9.")]
    [Display(Name = "passengers")]
    [Required]
    [Range(
        FlightSearchCriteria.MinPassengers,
        FlightSearchCriteria.MaxPassengers,
        ErrorMessage = "The number of passengers must be between {1} and {2}.")]
    public int? Passengers { get; init; }

    /// <summary>Cabin class: Economy, Business or FirstClass.</summary>
    [FromQuery(Name = "cabinClass")]
    [Description("Cabin class: Economy, Business or FirstClass.")]
    [Display(Name = "cabin class")]
    [Required]
    public CabinClass? CabinClass { get; init; }
}
