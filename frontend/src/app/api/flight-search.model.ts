/*
 * The flight search contract, written by hand to mirror the C# records in
 * SkyRoute.Api/Contracts. Money arrives in whole cents and is only ever
 * displayed: the client does no arithmetic on it.
 */

/** Mirrors `SkyRoute.Domain.Flights.CabinClass`, which travels by name. */
export type CabinClass = 'Economy' | 'Business' | 'FirstClass';

/** Every cabin class, in the order the API documents them. */
export const CABIN_CLASSES: readonly CabinClass[] = ['Economy', 'Business', 'FirstClass'];

/**
 * Mirrors `SkyRoute.Domain.Travellers.TravelDocumentType`, which travels by
 * name: the document a route requires. The server decides it from the route;
 * the client only displays it and checks the format that goes with it.
 */
export type TravelDocumentType = 'Passport' | 'NationalId';

/** Mirrors `SkyRoute.Api.Contracts.FlightSearchRequest`: the query parameters of a search. */
export interface FlightSearchRequest {
  /** IATA code of the departure airport. */
  readonly origin: string;
  /** IATA code of the arrival airport. */
  readonly destination: string;
  /** yyyy-MM-dd, in the origin airport's local calendar. */
  readonly departureDate: string;
  /** Number of passengers travelling together, from 1 to 9. */
  readonly passengers: number;
  /** Cabin class the prices are for. */
  readonly cabinClass: CabinClass;
}

/**
 * Mirrors `SkyRoute.Api.Contracts.PriceResponse`. The total and the price per
 * passenger are different values in different fields; the server computes
 * both.
 */
export interface PriceResponse {
  /** What one passenger pays, in whole cents. */
  readonly perPassenger: number;
  /** How many passengers the price is for. */
  readonly passengers: number;
  /** What the whole booking costs: exactly perPassenger times passengers. */
  readonly total: number;
  /** ISO 4217 currency code. Always "USD". */
  readonly currency: string;
}

/** Mirrors `SkyRoute.Api.Contracts.FlightOfferResponse`: a bookable flight, priced for the passengers searched. */
export interface FlightOfferResponse {
  /** Identifies the flight, the same in every search. A booking names its offer with it. */
  readonly id: string;
  /** Name of the airline provider that offers the flight. */
  readonly provider: string;
  /** Flight number, for example "GA4521". */
  readonly flightNumber: string;
  /** IATA code of the departure airport. */
  readonly origin: string;
  /** IATA code of the arrival airport. */
  readonly destination: string;
  /** ISO 8601, in the origin airport's local time, with its UTC offset. */
  readonly departureTime: string;
  /** ISO 8601, in the destination airport's local time, with its UTC offset. */
  readonly arrivalTime: string;
  /** Flight duration in minutes, measured between the two instants. */
  readonly durationMinutes: number;
  /** Cabin class the price is for. */
  readonly cabinClass: CabinClass;
  /** Per-passenger and total price. */
  readonly price: PriceResponse;
  /** The document every traveller needs on this route, decided by the server. */
  readonly requiredDocument: TravelDocumentType;
}

/** Mirrors `SkyRoute.Application.Search.ProviderStatus`, which travels by name. */
export type ProviderStatus = 'Succeeded' | 'Failed' | 'TimedOut';

/** Mirrors `SkyRoute.Api.Contracts.ProviderResultResponse`: what one airline provider contributed. */
export interface ProviderResultResponse {
  /** Name of the provider. */
  readonly provider: string;
  /** Only Succeeded providers contributed offers. */
  readonly status: ProviderStatus;
  /** How many of its offers are in the results. */
  readonly offerCount: number;
}

/** Mirrors `SkyRoute.Api.Contracts.FlightSearchResponse`. */
export interface FlightSearchResponse {
  /** Offers from every provider that answered, in no particular order. */
  readonly offers: readonly FlightOfferResponse[];
  /** One entry per airline provider, including those that failed or timed out. */
  readonly providers: readonly ProviderResultResponse[];
}
