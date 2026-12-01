import { FlightOfferResponse } from '../api/flight-search.model';

/*
 * The orders the results can be shown in. Sorting is a view concern: it
 * rearranges the offers already received and never asks the API again. Each
 * order is a chain of keys that ends in one no two offers share (airline, then
 * flight number), so the result never depends on the order the API sent the
 * offers in, which the contract leaves unspecified.
 */

/** How the results are ordered. */
export type SortOrder = 'price-ascending' | 'price-descending' | 'duration' | 'departure';

/** The table columns an order can sort by. */
export type SortableColumn = 'departure' | 'duration' | 'price';

/** The values of a column header's `aria-sort`, or null for a column not sorted by. */
export type ColumnSort = 'ascending' | 'descending' | null;

export interface SortOption {
  readonly value: SortOrder;
  readonly label: string;
  /** The column the order sorts by first, and in which direction. */
  readonly column: SortableColumn;
  readonly direction: 'ascending' | 'descending';
}

/** Every order, in the order the sort control lists them. */
export const SORT_ORDERS: readonly SortOption[] = [
  {
    value: 'price-ascending',
    label: 'Price, lowest first',
    column: 'price',
    direction: 'ascending',
  },
  {
    value: 'price-descending',
    label: 'Price, highest first',
    column: 'price',
    direction: 'descending',
  },
  {
    value: 'duration',
    label: 'Duration, shortest first',
    column: 'duration',
    direction: 'ascending',
  },
  {
    value: 'departure',
    label: 'Departure, earliest first',
    column: 'departure',
    direction: 'ascending',
  },
];

/** The order results first appear in: the cheapest at the top. */
export const DEFAULT_SORT_ORDER: SortOrder = 'price-ascending';

type Comparison = (a: FlightOfferResponse, b: FlightOfferResponse) => number;

/** Compares with < and >, never by subtracting: the client does no arithmetic on money. */
function compare(a: number | string, b: number | string): number {
  return a < b ? -1 : a > b ? 1 : 0;
}

/**
 * By the total, the headline price. Every offer in one answer is priced for
 * the same passengers, so the price per passenger would give the same order.
 */
const byTotal: Comparison = (a, b) => compare(a.price.total, b.price.total);

const byTotalDescending: Comparison = (a, b) => byTotal(b, a);

const byDuration: Comparison = (a, b) => compare(a.durationMinutes, b.durationMinutes);

/**
 * By the instant of departure, not by its text. Each time carries its
 * airport's UTC offset, and on the day a clock changes two departures from the
 * same airport carry different offsets, so their text would sort wrongly.
 * Date.parse reads the instant; nothing here is displayed.
 */
const byDeparture: Comparison = (a, b) =>
  compare(Date.parse(a.departureTime), Date.parse(b.departureTime));

/** The last key: no two offers share an airline and a flight number. */
const byFlight: Comparison = (a, b) =>
  compare(a.provider, b.provider) || compare(a.flightNumber, b.flightNumber);

/*
 * The keys of each order. "Highest first" reverses only the price, not the
 * whole list: at the same price, the earlier departure still comes first.
 */
const KEYS: Readonly<Record<SortOrder, readonly Comparison[]>> = {
  'price-ascending': [byTotal, byDeparture, byFlight],
  'price-descending': [byTotalDescending, byDeparture, byFlight],
  duration: [byDuration, byTotal, byDeparture, byFlight],
  departure: [byDeparture, byTotal, byFlight],
};

/** The offers in the given order, as a new array; the one passed in is left as it was. */
export function sortOffers(
  offers: readonly FlightOfferResponse[],
  order: SortOrder,
): FlightOfferResponse[] {
  const keys = KEYS[order];
  return [...offers].sort((a, b) => {
    for (const key of keys) {
      const result = key(a, b);
      if (result !== 0) {
        return result;
      }
    }
    return 0;
  });
}

/** What each sortable column header's `aria-sort` says under an order: only the column sorted by has one. */
export function columnSorts(order: SortOrder): Readonly<Record<SortableColumn, ColumnSort>> {
  const option = SORT_ORDERS.find((candidate) => candidate.value === order)!;
  return {
    departure: null,
    duration: null,
    price: null,
    [option.column]: option.direction,
  };
}
