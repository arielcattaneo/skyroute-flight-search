using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using SkyRoute.Domain.Flights;

namespace SkyRoute.Api.Contracts;

/// <summary>
/// A request to book a flight offer. It names the search the offer came from
/// and the offer within it; the server runs that search again and books the
/// offer it finds, at the price it calculates. Nothing the client sends about
/// the flight or its price is taken on trust.
/// </summary>
/// <remarks>
/// The shape is checked here; whether the search is valid and each document
/// suits the route is checked by <see cref="Validation.BookingRequestValidator"/>.
/// Errors are keyed by the JSON path of the field: "search.origin",
/// "travellers[1].documentNumber", "contactEmail".
/// </remarks>
public sealed class BookingRequest
{
    /// <summary>
    /// A simple shape check: something, an @, something, a dot, something, and
    /// no spaces. Linear, so it cannot backtrack.
    /// </summary>
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";

    /// <summary>The search the offer came from, with the same fields as a flight search.</summary>
    [Description("The search the offer came from, with the same fields as a flight search.")]
    [Display(Name = "search")]
    [Required]
    public FlightSearchRequest? Search { get; init; }

    /// <summary>The id of the chosen offer, as the search returned it.</summary>
    [Description("The id of the chosen offer, as the search returned it.")]
    [Display(Name = "offer id")]
    [Required]
    public string? OfferId { get; init; }

    /// <summary>
    /// The total for all passengers that the traveller saw and confirmed, not
    /// the per-passenger price. If the offer now costs something else, nothing
    /// is booked.
    /// </summary>
    [Description("The total for all passengers that the traveller saw and confirmed, not the per-passenger price. If the offer now costs something else, nothing is booked.")]
    [Display(Name = "expected total")]
    [Required]
    public decimal? ExpectedTotal { get; init; }

    /// <summary>One entry per passenger of the search, in the order they should appear on the booking.</summary>
    [Description("One entry per passenger of the search, in the order they should appear on the booking.")]
    [Display(Name = "travellers")]
    [Required]
    [MaxLength(FlightSearchCriteria.MaxPassengers, ErrorMessage = "A booking has at most {1} travellers.")]
    public IReadOnlyList<TravellerRequest?>? Travellers { get; init; }

    /// <summary>Where to reach the travellers about the booking.</summary>
    [Description("Where to reach the travellers about the booking.")]
    [Display(Name = "contact email")]
    [Required]
    [RegularExpression(EmailPattern, ErrorMessage = "Enter an email address such as name@example.com.")]
    public string? ContactEmail { get; init; }
}

/// <summary>One person flying on the booking.</summary>
public sealed class TravellerRequest
{
    /// <summary>The name as it appears on the document, up to 100 characters.</summary>
    [Description("The name as it appears on the document, up to 100 characters.")]
    [Display(Name = "full name")]
    [Required]
    public string? FullName { get; init; }

    /// <summary>
    /// The number of the document the route requires: a passport number on an
    /// international route, a national ID number on a domestic one. Spaces,
    /// dots and hyphens are ignored.
    /// </summary>
    [Description("The number of the document the route requires: a passport number on an international route, a national ID number on a domestic one. Spaces, dots and hyphens are ignored.")]
    [Display(Name = "document number")]
    [Required]
    public string? DocumentNumber { get; init; }
}
