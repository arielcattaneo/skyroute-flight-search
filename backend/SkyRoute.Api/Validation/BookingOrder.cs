using SkyRoute.Domain.Flights;
using SkyRoute.Domain.Travellers;

namespace SkyRoute.Api.Validation;

/// <summary>A booking request that passed validation, in domain terms.</summary>
/// <param name="Criteria">The search the offer came from.</param>
/// <param name="OfferId">The id of the chosen offer.</param>
/// <param name="ExpectedTotal">The total the traveller confirmed.</param>
/// <param name="Travellers">One per passenger, each with the document the route requires.</param>
/// <param name="ContactEmail">Where to reach the travellers.</param>
public sealed record BookingOrder(
    FlightSearchCriteria Criteria,
    string OfferId,
    decimal ExpectedTotal,
    IReadOnlyList<Traveller> Travellers,
    string ContactEmail);
