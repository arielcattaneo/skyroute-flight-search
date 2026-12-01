import { Params } from '@angular/router';

import { addDays } from '../core/clock';
import { CABIN_CLASSES, CabinClass, FlightSearchRequest } from '../api/flight-search.model';

/*
 * The limits of a search, mirrored from SkyRoute.Domain.Flights.FlightSearchCriteria.
 * The server enforces them; here they only drive the form and its messages.
 */

/** Fewest passengers a search can be for. */
export const MIN_PASSENGERS = 1;

/** Most passengers a search can be for. */
export const MAX_PASSENGERS = 9;

/** How many days ahead a departure date can be. */
export const MAX_DAYS_AHEAD = 365;

/** A search as far as it is known: what the URL or the form holds so far. */
export type PartialSearch = Partial<FlightSearchRequest>;

/** Why a departure date cannot be searched, if it cannot. */
export type DepartureDateProblem = 'past' | 'tooFar';

/**
 * Checks a departure date against today. Dates are yyyy-MM-dd, so comparing
 * the strings compares the dates. "Today" is the browser's: the server judges
 * it at the origin airport and has the last word.
 */
export function departureDateProblem(date: string, today: string): DepartureDateProblem | null {
  if (date < today) {
    return 'past';
  }
  return date > lastSearchableDate(today) ? 'tooFar' : null;
}

/** The last departure date that can be searched. */
export function lastSearchableDate(today: string): string {
  return addDays(today, MAX_DAYS_AHEAD);
}

/** Whether a search has every value and passes the rules the client mirrors. */
export function isSearchable(search: PartialSearch, today: string): search is FlightSearchRequest {
  return (
    search.origin !== undefined &&
    search.destination !== undefined &&
    search.origin !== search.destination &&
    search.departureDate !== undefined &&
    departureDateProblem(search.departureDate, today) === null &&
    search.passengers !== undefined &&
    search.cabinClass !== undefined
  );
}

/** Whether two searches ask for the same thing. */
export function isSameSearch(a: FlightSearchRequest, b: FlightSearchRequest): boolean {
  return (
    a.origin === b.origin &&
    a.destination === b.destination &&
    a.departureDate === b.departureDate &&
    a.passengers === b.passengers &&
    a.cabinClass === b.cabinClass
  );
}

/** The URL query parameters for a search: the same names the API uses. */
export function toQueryParams(search: FlightSearchRequest): Params {
  return {
    origin: search.origin,
    destination: search.destination,
    departureDate: search.departureDate,
    passengers: search.passengers,
    cabinClass: search.cabinClass,
  };
}

/**
 * Reads a search from URL query parameters. The URL can be edited by hand, so
 * each value is checked for shape and dropped if it is malformed; whether the
 * values make sense together is up to the form and the server.
 */
export function fromQueryParams(params: Params): PartialSearch {
  const search: { -readonly [K in keyof FlightSearchRequest]?: FlightSearchRequest[K] } = {};

  const origin = airportCode(params['origin']);
  if (origin) search.origin = origin;

  const destination = airportCode(params['destination']);
  if (destination) search.destination = destination;

  const departureDate = calendarDate(params['departureDate']);
  if (departureDate) search.departureDate = departureDate;

  const passengers = passengerCount(params['passengers']);
  if (passengers) search.passengers = passengers;

  const cabinClass = cabin(params['cabinClass']);
  if (cabinClass) search.cabinClass = cabinClass;

  return search;
}

function airportCode(value: unknown): string | undefined {
  return typeof value === 'string' && /^[A-Za-z]{3}$/.test(value) ? value.toUpperCase() : undefined;
}

function calendarDate(value: unknown): string | undefined {
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return undefined;
  }
  // Rejects dates that do not exist, such as 2027-02-30, which Date.UTC would roll over.
  const [year, month, day] = value.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  return date.getUTCFullYear() === year &&
    date.getUTCMonth() === month - 1 &&
    date.getUTCDate() === day
    ? value
    : undefined;
}

function passengerCount(value: unknown): number | undefined {
  if (typeof value !== 'string' || !/^\d+$/.test(value)) {
    return undefined;
  }
  const count = Number(value);
  return count >= MIN_PASSENGERS && count <= MAX_PASSENGERS ? count : undefined;
}

function cabin(value: unknown): CabinClass | undefined {
  return CABIN_CLASSES.find((c) => c === value);
}
