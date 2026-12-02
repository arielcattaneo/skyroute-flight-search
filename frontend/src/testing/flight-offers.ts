import { FlightOfferResponse } from '../app/api/flight-search.model';

/*
 * Offers as the API sends them, for specs. Each is priced for more than one
 * passenger, so the total and the per-passenger price are different numbers
 * and a mix-up between them shows.
 */

/** GlobalAir GA6933, Buenos Aires 21:30 to Madrid 13:50 the next day, three passengers. */
export const GA6933: FlightOfferResponse = {
  id: '8fda0d66a43e3db0',
  provider: 'GlobalAir',
  flightNumber: 'GA6933',
  origin: 'EZE',
  destination: 'MAD',
  departureTime: '2026-12-15T21:30:00-03:00',
  arrivalTime: '2026-12-16T13:50:00+01:00',
  durationMinutes: 740,
  cabinClass: 'Economy',
  price: { perPassenger: 1526.63, passengers: 3, total: 4579.89, currency: 'USD' },
  requiredDocument: 'Passport',
};

/** BudgetWings BW4120 on the same route: earlier and cheaper than GA6933. */
export const BW4120: FlightOfferResponse = {
  id: '4b1e2c3d4e5f6a7b',
  provider: 'BudgetWings',
  flightNumber: 'BW4120',
  origin: 'EZE',
  destination: 'MAD',
  departureTime: '2026-12-15T06:00:00-03:00',
  arrivalTime: '2026-12-15T23:15:00+01:00',
  durationMinutes: 795,
  cabinClass: 'Economy',
  price: { perPassenger: 434.07, passengers: 3, total: 1302.21, currency: 'USD' },
  requiredDocument: 'Passport',
};

/** GlobalAir GA2310, Buenos Aires to Córdoba, a domestic route, two passengers. */
export const GA2310: FlightOfferResponse = {
  id: '0c7d4f2a9e815b36',
  provider: 'GlobalAir',
  flightNumber: 'GA2310',
  origin: 'EZE',
  destination: 'COR',
  departureTime: '2026-12-15T07:15:00-03:00',
  arrivalTime: '2026-12-15T08:35:00-03:00',
  durationMinutes: 80,
  cabinClass: 'Economy',
  price: { perPassenger: 141.12, passengers: 2, total: 282.24, currency: 'USD' },
  requiredDocument: 'NationalId',
};
