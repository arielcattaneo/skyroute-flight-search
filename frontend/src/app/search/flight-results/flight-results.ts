import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Params, RouterLink } from '@angular/router';

import {
  FlightOfferResponse,
  FlightSearchRequest,
  FlightSearchResponse,
} from '../../api/flight-search.model';
import { toBookingQueryParams } from '../../booking/booking-url';
import { MoneyPipe } from '../../shared/money-pipe';
import {
  CabinLabelPipe,
  DayOffsetPipe,
  FlightDurationPipe,
  LocalTimePipe,
} from '../../shared/flight-format';
import {
  DEFAULT_SORT_ORDER,
  SORT_ORDERS,
  SortOrder,
  columnSorts,
  sortOffers,
} from '../flight-sort';

const AND_LIST = new Intl.ListFormat('en', { type: 'conjunction' });

/**
 * The offers of one search, in the order the traveller chose. The total is the
 * headline price and the per-passenger price is secondary; both come from the
 * server, and this component only formats them. Changing the order rearranges
 * the offers already here and sends no request. Each row links to the booking
 * page for its offer.
 */
@Component({
  selector: 'app-flight-results',
  imports: [
    RouterLink,
    DatePipe,
    MoneyPipe,
    CabinLabelPipe,
    DayOffsetPipe,
    FlightDurationPipe,
    LocalTimePipe,
  ],
  templateUrl: './flight-results.html',
  styleUrl: './flight-results.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FlightResults {
  /** The search these results answer. */
  readonly search = input.required<FlightSearchRequest>();

  /** What the API answered. */
  readonly response = input.required<FlightSearchResponse>();

  /** How the offers are ordered. Two-way, so the page can keep it for the next search. */
  readonly sortOrder = model<SortOrder>(DEFAULT_SORT_ORDER);

  protected readonly sortOrders = SORT_ORDERS;

  protected readonly offers = computed(() => sortOffers(this.response().offers, this.sortOrder()));

  /** The `aria-sort` of each sortable column header. */
  protected readonly columnSorts = computed(() => columnSorts(this.sortOrder()));

  /**
   * The airlines that failed or did not answer in time, named as the API
   * names them, or null when every airline answered.
   */
  protected readonly unavailableAirlines = computed(() => {
    const names = this.response()
      .providers.filter((provider) => provider.status !== 'Succeeded')
      .map((provider) => provider.provider);
    return names.length > 0 ? AND_LIST.format(names) : null;
  });

  /**
   * The booking page's query parameters for an offer: this search and the
   * offer's id, which is all the booking page needs to find it again.
   */
  protected bookingParams(offer: FlightOfferResponse): Params {
    return toBookingQueryParams(this.search(), offer.id);
  }

  protected changeSortOrder(event: Event): void {
    this.sortOrder.set((event.target as HTMLSelectElement).value as SortOrder);
  }
}
