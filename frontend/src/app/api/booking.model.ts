/*
 * The booking contract, written by hand to mirror the C# records in
 * SkyRoute.Api/Contracts. The client never sends a price of its own: it names
 * an offer and confirms the total it showed.
 */

import {
  FlightOfferResponse,
  FlightSearchRequest,
  TravelDocumentType,
} from './flight-search.model';

/** Mirrors `SkyRoute.Api.Contracts.TravellerRequest`: one person flying on the booking. */
export interface TravellerRequest {
  /** The name as it appears on the document. */
  readonly fullName: string;
  /** The number of the document the route requires. */
  readonly documentNumber: string;
}

/** Mirrors `SkyRoute.Api.Contracts.BookingRequest`. */
export interface BookingRequest {
  /** The search the offer came from. The server runs it again to find the offer. */
  readonly search: FlightSearchRequest;
  /** The id of the chosen offer. */
  readonly offerId: string;
  /** The total for all passengers that the traveller saw, never the per-passenger price. */
  readonly expectedTotal: number;
  /** One per passenger of the search. */
  readonly travellers: readonly TravellerRequest[];
  /** Where to reach the travellers. */
  readonly contactEmail: string;
}

/** Mirrors `SkyRoute.Api.Contracts.TravellerResponse`. */
export interface TravellerResponse {
  /** The name as given, trimmed. */
  readonly fullName: string;
  /** The document the traveller flies with. */
  readonly documentType: TravelDocumentType;
  /** The document number, normalised by the server. */
  readonly documentNumber: string;
}

/** Mirrors `SkyRoute.Api.Contracts.BookingResponse`: a confirmed booking. */
export interface BookingResponse {
  /** The code to quote to find the booking. */
  readonly reference: string;
  /** The flight booked, with the price the booking costs. */
  readonly offer: FlightOfferResponse;
  /** One per passenger, in the order given. */
  readonly travellers: readonly TravellerResponse[];
  /** Where to reach the travellers. */
  readonly contactEmail: string;
  /** When the booking was made, in UTC. Not displayed. */
  readonly bookedAt: string;
}

/** The `type` of the 409 answered when the offer is no longer in the search. */
export const OFFER_UNAVAILABLE_PROBLEM = 'https://skyroute.example/problems/offer-unavailable';

/** The `type` of the 409 answered when the offer now costs something else. */
export const PRICE_CHANGED_PROBLEM = 'https://skyroute.example/problems/price-changed';
