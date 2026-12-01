import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { FlightSearchRequest, FlightSearchResponse } from '../../api/flight-search.model';
import { MoneyPipe } from '../../shared/money-pipe';
import { CabinLabelPipe, DayOffsetPipe, FlightDurationPipe, LocalTimePipe } from '../flight-format';

const AND_LIST = new Intl.ListFormat('en', { type: 'conjunction' });

/**
 * The offers of one search, in the order the API sent them. The total is the
 * headline price and the per-passenger price is secondary; both come from the
 * server, and this component only formats them.
 */
@Component({
  selector: 'app-flight-results',
  imports: [DatePipe, MoneyPipe, CabinLabelPipe, DayOffsetPipe, FlightDurationPipe, LocalTimePipe],
  templateUrl: './flight-results.html',
  styleUrl: './flight-results.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FlightResults {
  /** The search these results answer. */
  readonly search = input.required<FlightSearchRequest>();

  /** What the API answered. */
  readonly response = input.required<FlightSearchResponse>();

  protected readonly offers = computed(() => this.response().offers);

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
}
