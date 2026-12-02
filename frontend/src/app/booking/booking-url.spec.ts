import { FlightSearchRequest } from '../api/flight-search.model';
import { fromBookingQueryParams, toBookingQueryParams } from './booking-url';

const SEARCH: FlightSearchRequest = {
  origin: 'EZE',
  destination: 'MAD',
  departureDate: '2026-12-15',
  passengers: 3,
  cabinClass: 'Economy',
};

describe('booking URL', () => {
  it('holds the search, named like the API, and the offer id', () => {
    expect(toBookingQueryParams(SEARCH, '8fda0d66a43e3db0')).toEqual({
      origin: 'EZE',
      destination: 'MAD',
      departureDate: '2026-12-15',
      passengers: 3,
      cabinClass: 'Economy',
      offer: '8fda0d66a43e3db0',
    });
  });

  it('reads back what it wrote', () => {
    const params = {
      ...toBookingQueryParams(SEARCH, '8fda0d66a43e3db0'),
      passengers: '3', // query parameters arrive as text
    };

    expect(fromBookingQueryParams(params)).toEqual({
      search: SEARCH,
      offerId: '8fda0d66a43e3db0',
    });
  });

  it('drops a missing or empty offer, and malformed search values', () => {
    expect(fromBookingQueryParams({ origin: 'EZE', passengers: 'two' })).toEqual({
      search: { origin: 'EZE' },
    });
    expect(fromBookingQueryParams({ origin: 'EZE', offer: '' })).toEqual({
      search: { origin: 'EZE' },
    });
  });
});
