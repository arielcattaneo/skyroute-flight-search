using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SkyRoute.Api.Contracts;
using SkyRoute.Application.Airports;
using SkyRoute.Domain.Flights;

namespace SkyRoute.Api.Validation;

/// <summary>
/// The checks on a search request that need the airport catalogue or the
/// current date. The shape of the request (required fields, passenger range,
/// cabin names) is checked earlier, by model binding and data annotations.
/// </summary>
public sealed class FlightSearchRequestValidator(IAirportCatalog airports, TimeProvider timeProvider)
{
    /// <summary>
    /// Turns a well-formed request into search criteria, or records why it
    /// cannot, keyed by query parameter name.
    /// </summary>
    /// <returns><see langword="true"/> when <paramref name="criteria"/> was created.</returns>
    public bool TryCreateCriteria(
        FlightSearchRequest request,
        ModelStateDictionary errors,
        [NotNullWhen(true)] out FlightSearchCriteria? criteria) =>
        TryCreateCriteria(request, errors, keyPrefix: string.Empty, out criteria);

    /// <summary>
    /// Turns a well-formed request into search criteria, or records why it
    /// cannot, keyed by field name under <paramref name="keyPrefix"/>: with
    /// "search", the origin's errors go under "search.origin".
    /// </summary>
    /// <returns><see langword="true"/> when <paramref name="criteria"/> was created.</returns>
    public bool TryCreateCriteria(
        FlightSearchRequest request,
        ModelStateDictionary errors,
        string keyPrefix,
        [NotNullWhen(true)] out FlightSearchCriteria? criteria)
    {
        criteria = null;

        // Errors recorded before this call, for other parts of a larger
        // request, are not this search's errors.
        var errorsBefore = errors.ErrorCount;
        string Key(string field) => ModelNames.CreatePropertyModelName(keyPrefix, field);

        // Model binding and data annotations run first and reject a request
        // with a missing or malformed value, so every value is present here.
        if (request is not
            {
                Origin: { } originCode,
                Destination: { } destinationCode,
                DepartureDate: { } departureDate,
                Passengers: { } passengers,
                CabinClass: { } cabin,
            })
        {
            throw new InvalidOperationException("A search request reached validation with a value missing.");
        }

        var origin = airports.Find(originCode);
        if (origin is null)
        {
            errors.AddModelError(Key("origin"), $"'{originCode}' is not an airport code this service knows.");
        }

        var destination = airports.Find(destinationCode);
        if (destination is null)
        {
            errors.AddModelError(Key("destination"), $"'{destinationCode}' is not an airport code this service knows.");
        }
        else if (destination == origin)
        {
            errors.AddModelError(Key("destination"), "The destination must be different from the origin.");
        }

        // "Today" is the date at the origin airport, where the flight departs,
        // not the server's date or the traveller's.
        if (origin is not null)
        {
            var today = origin.LocalDate(timeProvider.GetUtcNow());
            var lastBookable = today.AddDays(FlightSearchCriteria.MaxDaysAhead);

            if (departureDate < today)
            {
                errors.AddModelError(
                    Key("departureDate"),
                    $"The departure date is in the past: today is {Iso(today)} in {origin.City}.");
            }
            else if (departureDate > lastBookable)
            {
                errors.AddModelError(
                    Key("departureDate"),
                    $"Flights can be searched up to {FlightSearchCriteria.MaxDaysAhead} days ahead, until {Iso(lastBookable)}.");
            }
        }

        if (errors.ErrorCount > errorsBefore || origin is null || destination is null)
        {
            return false;
        }

        criteria = new FlightSearchCriteria(
            origin,
            destination,
            departureDate,
            passengers,
            cabin);

        return true;
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
