import { Params } from '@angular/router';

import { FlightSearchRequest } from '../api/flight-search.model';
import { PartialSearch, fromQueryParams, toQueryParams } from '../search/search-criteria';

/*
 * The booking page's URL holds the search the offer came from and the offer's
 * id: /booking?origin=EZE&...&cabinClass=Economy&offer=8fda0d66a43e3db0. The
 * page runs that search again to show the offer, so a reload or a shared link
 * still works.
 */

/** What the booking page's URL says, as far as it could be read. */
export interface BookingUrl {
  readonly search: PartialSearch;
  readonly offerId?: string;
}

/** The query parameters of the booking page for an offer of a search. */
export function toBookingQueryParams(search: FlightSearchRequest, offerId: string): Params {
  return { ...toQueryParams(search), offer: offerId };
}

/**
 * Reads the booking page's URL. The search is read value by value, as on the
 * search page; the offer id is opaque, so anything that is not an empty string
 * is kept and the search decides whether such an offer exists.
 */
export function fromBookingQueryParams(params: Params): BookingUrl {
  const offer: unknown = params['offer'];
  const search = fromQueryParams(params);
  return typeof offer === 'string' && offer.length > 0 ? { search, offerId: offer } : { search };
}
