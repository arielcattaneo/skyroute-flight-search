import { FlightSearchRequest } from '../api/flight-search.model';
import {
  departureDateProblem,
  fromQueryParams,
  isSameSearch,
  isSearchable,
  lastSearchableDate,
  toQueryParams,
} from './search-criteria';

const search: FlightSearchRequest = {
  origin: 'EZE',
  destination: 'MAD',
  departureDate: '2027-03-15',
  passengers: 3,
  cabinClass: 'Economy',
};

describe('search criteria', () => {
  describe('query parameters', () => {
    it('round-trips a search through the URL', () => {
      const params = toQueryParams(search);
      const asTheRouterReadsThem = Object.fromEntries(
        Object.entries(params).map(([name, value]) => [name, String(value)]),
      );

      expect(fromQueryParams(asTheRouterReadsThem)).toEqual(search);
    });

    it('uses the names of the API query parameters', () => {
      expect(Object.keys(toQueryParams(search))).toEqual([
        'origin',
        'destination',
        'departureDate',
        'passengers',
        'cabinClass',
      ]);
    });

    it('upper-cases airport codes typed in lower case', () => {
      expect(fromQueryParams({ origin: 'eze' })).toEqual({ origin: 'EZE' });
    });

    it('drops values that are malformed, and keeps the rest', () => {
      expect(
        fromQueryParams({
          origin: 'EZEIZA',
          destination: 'MAD',
          departureDate: '2027-02-30',
          passengers: '12',
          cabinClass: 'Premium',
        }),
      ).toEqual({ destination: 'MAD' });
    });

    it('drops passenger counts that are not whole numbers', () => {
      expect(fromQueryParams({ passengers: '2.5' })).toEqual({});
      expect(fromQueryParams({ passengers: 'two' })).toEqual({});
      expect(fromQueryParams({ passengers: '0' })).toEqual({});
    });

    it('reads nothing from an empty URL', () => {
      expect(fromQueryParams({})).toEqual({});
    });
  });

  describe('departure date', () => {
    const today = '2026-12-01';

    it('accepts today and the last searchable date', () => {
      expect(departureDateProblem(today, today)).toBeNull();
      expect(departureDateProblem(lastSearchableDate(today), today)).toBeNull();
    });

    it('rejects yesterday as past', () => {
      expect(departureDateProblem('2026-11-30', today)).toBe('past');
    });

    it('rejects the day after the last searchable date as too far', () => {
      expect(lastSearchableDate(today)).toBe('2027-12-01');
      expect(departureDateProblem('2027-12-02', today)).toBe('tooFar');
    });
  });

  describe('isSearchable', () => {
    const today = '2026-12-01';

    it('accepts a complete search that follows the rules', () => {
      expect(isSearchable(search, today)).toBe(true);
    });

    it('rejects an incomplete search', () => {
      const { departureDate: _, ...withoutDate } = search;
      expect(isSearchable(withoutDate, today)).toBe(false);
    });

    it('rejects the same airport at both ends', () => {
      expect(isSearchable({ ...search, destination: 'EZE' }, today)).toBe(false);
    });

    it('rejects a date in the past', () => {
      expect(isSearchable({ ...search, departureDate: '2026-11-30' }, today)).toBe(false);
    });
  });

  it('compares searches by value', () => {
    expect(isSameSearch(search, { ...search })).toBe(true);
    expect(isSameSearch(search, { ...search, passengers: 2 })).toBe(false);
  });
});
