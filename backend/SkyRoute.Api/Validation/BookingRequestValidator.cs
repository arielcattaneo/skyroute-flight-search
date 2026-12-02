using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SkyRoute.Api.Contracts;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Api.Validation;

/// <summary>
/// The checks on a booking request that need more than its shape: the search
/// it names, and each traveller's document against the route. The shape
/// (required fields, the email's form, at most nine travellers) is checked
/// earlier, by model binding and data annotations.
/// </summary>
/// <remarks>
/// Every check here runs before any airline is asked anything: the document a
/// route requires comes from the route itself, which the search criteria
/// already know.
/// </remarks>
public sealed class BookingRequestValidator(FlightSearchRequestValidator searchValidator)
{
    private const string SearchKey = "search";
    private const string TravellersKey = "travellers";

    /// <summary>
    /// Turns a well-formed request into a booking order, or records why it
    /// cannot, keyed by the JSON path of the field at fault.
    /// </summary>
    /// <returns><see langword="true"/> when <paramref name="order"/> was created.</returns>
    public bool TryCreateOrder(
        BookingRequest request,
        ModelStateDictionary errors,
        [NotNullWhen(true)] out BookingOrder? order)
    {
        order = null;

        // Model binding and data annotations run first and reject a request
        // with a missing or malformed value, so every value is present here.
        if (request is not
            {
                Search: { } search,
                OfferId: { } offerId,
                ExpectedTotal: { } expectedTotal,
                Travellers: { } travellerRequests,
                ContactEmail: { } contactEmail,
            })
        {
            throw new InvalidOperationException("A booking request reached validation with a value missing.");
        }

        // Travellers are judged against the route, so without a valid search
        // there is nothing to judge them against.
        if (!searchValidator.TryCreateCriteria(search, errors, SearchKey, out var criteria))
        {
            return false;
        }

        var errorsBefore = errors.ErrorCount;

        if (travellerRequests.Count != criteria.Passengers)
        {
            errors.AddModelError(
                TravellersKey,
                $"The search is for {criteria.Passengers} {Passengers(criteria.Passengers)}, so the booking needs "
                + $"{criteria.Passengers} {Travellers(criteria.Passengers)}, not {travellerRequests.Count}.");
        }

        var required = criteria.Route.RequiredDocument;
        var travellers = new List<Traveller>(travellerRequests.Count);

        for (var index = 0; index < travellerRequests.Count; index++)
        {
            var key = ModelNames.CreateIndexModelName(TravellersKey, index);

            if (travellerRequests[index] is not { FullName: { } fullName, DocumentNumber: { } documentNumber })
            {
                // Annotations check each traveller's fields, but not a null in the list.
                errors.AddModelError(key, "Every traveller needs a full name and a document number.");
                continue;
            }

            var nameIsValid = fullName.Trim().Length <= Traveller.MaxFullNameLength;
            if (!nameIsValid)
            {
                errors.AddModelError(
                    ModelNames.CreatePropertyModelName(key, "fullName"),
                    $"A full name has at most {Traveller.MaxFullNameLength} characters.");
            }

            if (!TravelDocument.TryCreate(required, documentNumber, out var document))
            {
                errors.AddModelError(ModelNames.CreatePropertyModelName(key, "documentNumber"), FormatRule(required));
            }
            else if (nameIsValid)
            {
                travellers.Add(new Traveller(fullName, document));
            }
        }

        if (errors.ErrorCount > errorsBefore)
        {
            return false;
        }

        order = new BookingOrder(criteria, offerId, expectedTotal, travellers, contactEmail.Trim());
        return true;
    }

    /// <summary>The rule a number breaks, in words, built from the domain's own limits.</summary>
    private static string FormatRule(TravelDocumentType type) => type switch
    {
        TravelDocumentType.Passport => string.Create(
            CultureInfo.InvariantCulture,
            $"This route crosses a border, so it needs a passport number: {TravelDocument.PassportMinLength} to "
            + $"{TravelDocument.PassportMaxLength} letters or digits, with at least one letter."),
        TravelDocumentType.NationalId => string.Create(
            CultureInfo.InvariantCulture,
            $"This route stays in one country, so it needs a national ID number: {TravelDocument.NationalIdMinLength} "
            + $"or {TravelDocument.NationalIdMaxLength} digits."),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown travel document type."),
    };

    private static string Passengers(int count) => count == 1 ? "passenger" : "passengers";

    private static string Travellers(int count) => count == 1 ? "traveller" : "travellers";
}
