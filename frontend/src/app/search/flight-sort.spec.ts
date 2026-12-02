import { FlightOfferResponse } from '../api/flight-search.model';
import { SORT_ORDERS, SortOrder, columnSorts, sortOffers } from './flight-sort';

interface OfferFigures {
  readonly provider: string;
  readonly flightNumber: string;
  readonly departureTime: string;
  readonly durationMinutes: number;
  readonly perPassenger: number;
  readonly total: number;
  readonly passengers?: number;
}

// Three passengers unless said otherwise, so the total and the price per passenger are different
// numbers and sorting by the wrong one would show.
function offer(figures: OfferFigures): FlightOfferResponse {
  return {
    id: `id-${figures.flightNumber}`,
    provider: figures.provider,
    flightNumber: figures.flightNumber,
    origin: 'EZE',
    destination: 'MAD',
    departureTime: figures.departureTime,
    arrivalTime: figures.departureTime,
    durationMinutes: figures.durationMinutes,
    cabinClass: 'Economy',
    price: {
      perPassenger: figures.perPassenger,
      passengers: figures.passengers ?? 3,
      total: figures.total,
      currency: 'USD',
    },
    requiredDocument: 'Passport',
  };
}

// As the simulated airlines answer: every flight of one airline on a route
// takes the same time, so the duration order is full of ties. GA1231 and
// BW4121 cost the same.
const GA1230 = offer({
  provider: 'GlobalAir',
  flightNumber: 'GA1230',
  departureTime: '2026-12-15T06:00:00-03:00',
  durationMinutes: 740,
  perPassenger: 520,
  total: 1560,
});
const GA1231 = offer({
  provider: 'GlobalAir',
  flightNumber: 'GA1231',
  departureTime: '2026-12-15T21:30:00-03:00',
  durationMinutes: 740,
  perPassenger: 480,
  total: 1440,
});
const BW4120 = offer({
  provider: 'BudgetWings',
  flightNumber: 'BW4120',
  departureTime: '2026-12-15T09:15:00-03:00',
  durationMinutes: 795,
  perPassenger: 433.33,
  total: 1299.99,
});
const BW4121 = offer({
  provider: 'BudgetWings',
  flightNumber: 'BW4121',
  departureTime: '2026-12-15T18:40:00-03:00',
  durationMinutes: 795,
  perPassenger: 480,
  total: 1440,
});

const OFFERS = [GA1231, BW4120, GA1230, BW4121];

function flightNumbers(offers: readonly FlightOfferResponse[]): string[] {
  return offers.map((candidate) => candidate.flightNumber);
}

describe('flight sorting', () => {
  describe('sortOffers', () => {
    it('puts the lowest total first, and the earlier departure first at the same price', () => {
      expect(flightNumbers(sortOffers(OFFERS, 'price-ascending'))).toEqual([
        'BW4120',
        'BW4121',
        'GA1231',
        'GA1230',
      ]);
    });

    it('puts the highest total first, and still the earlier departure first at the same price', () => {
      // Reversing the whole list would put GA1231 before BW4121.
      expect(flightNumbers(sortOffers(OFFERS, 'price-descending'))).toEqual([
        'GA1230',
        'BW4121',
        'GA1231',
        'BW4120',
      ]);
    });

    it('puts the shortest flight first, and the cheaper one first at the same duration', () => {
      expect(flightNumbers(sortOffers(OFFERS, 'duration'))).toEqual([
        'GA1231',
        'GA1230',
        'BW4120',
        'BW4121',
      ]);
    });

    it('puts the earliest departure first', () => {
      expect(flightNumbers(sortOffers(OFFERS, 'departure'))).toEqual([
        'GA1230',
        'BW4120',
        'BW4121',
        'GA1231',
      ]);
    });

    it('sorts by the total, not by the price per passenger', () => {
      // Not a real answer, where every offer has the same passengers: here the
      // two prices disagree on the order, so only the total can explain it.
      const twoPassengers = offer({
        ...figuresOf(GA1230),
        flightNumber: 'GA1232',
        perPassenger: 700,
        passengers: 2,
        total: 1400,
      });

      expect(flightNumbers(sortOffers([GA1231, twoPassengers], 'price-ascending'))).toEqual([
        'GA1232',
        'GA1231',
      ]);
    });

    it('orders departures by their instant, not by their text, when the offsets differ', () => {
      // As on the day a clock goes back: 23:30 at -03:00 is 02:30 UTC, an
      // hour before 23:15 at -04:00, although "23:15" sorts first as text.
      const beforeTheChange = offer({
        ...figuresOf(GA1230),
        departureTime: '2027-04-03T23:30:00-03:00',
      });
      const afterTheChange = offer({
        ...figuresOf(GA1231),
        departureTime: '2027-04-03T23:15:00-04:00',
      });

      expect(flightNumbers(sortOffers([afterTheChange, beforeTheChange], 'departure'))).toEqual([
        'GA1230',
        'GA1231',
      ]);
    });

    it('breaks a full tie by airline and flight number, never by the order received', () => {
      const twin = offer({ ...figuresOf(BW4121), provider: 'AeroSur', flightNumber: 'AS7001' });
      const offers = [...OFFERS, twin];

      for (const { value } of SORT_ORDERS) {
        expect(flightNumbers(sortOffers([...offers].reverse(), value)), value).toEqual(
          flightNumbers(sortOffers(offers, value)),
        );
      }
      expect(flightNumbers(sortOffers(offers, 'price-ascending'))).toEqual([
        'BW4120',
        'AS7001',
        'BW4121',
        'GA1231',
        'GA1230',
      ]);
    });

    it('returns a new array and leaves the one passed in as it was', () => {
      const received = Object.freeze([...OFFERS]);

      const sorted = sortOffers(received, 'departure');

      expect(sorted).not.toBe(received);
      expect(flightNumbers(received)).toEqual(['GA1231', 'BW4120', 'GA1230', 'BW4121']);
    });
  });

  describe('columnSorts', () => {
    it('marks only the column sorted by, with its direction', () => {
      const cases: [SortOrder, ReturnType<typeof columnSorts>][] = [
        ['price-ascending', { departure: null, duration: null, price: 'ascending' }],
        ['price-descending', { departure: null, duration: null, price: 'descending' }],
        ['duration', { departure: null, duration: 'ascending', price: null }],
        ['departure', { departure: 'ascending', duration: null, price: null }],
      ];

      for (const [order, expected] of cases) {
        expect(columnSorts(order)).toEqual(expected);
      }
    });
  });
});

function figuresOf(source: FlightOfferResponse): OfferFigures {
  return {
    provider: source.provider,
    flightNumber: source.flightNumber,
    departureTime: source.departureTime,
    durationMinutes: source.durationMinutes,
    perPassenger: source.price.perPassenger,
    total: source.price.total,
  };
}
