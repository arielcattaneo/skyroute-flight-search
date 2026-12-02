import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { FlightOfferResponse } from '../../api/flight-search.model';
import {
  CabinLabelPipe,
  DayOffsetPipe,
  FlightDurationPipe,
  LocalDatePipe,
  LocalTimePipe,
} from '../../shared/flight-format';
import { MoneyPipe } from '../../shared/money-pipe';

/**
 * One flight and what it costs: the route, airline, local times, duration and
 * cabin, then the price with the total as the headline and the price per
 * passenger and the passenger count below it. Every figure comes from the
 * server; this component formats, it never computes.
 */
@Component({
  selector: 'app-flight-summary',
  imports: [
    DatePipe,
    MoneyPipe,
    CabinLabelPipe,
    DayOffsetPipe,
    FlightDurationPipe,
    LocalDatePipe,
    LocalTimePipe,
  ],
  templateUrl: './flight-summary.html',
  styleUrl: './flight-summary.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FlightSummary {
  /** The flight, as the API sent it. */
  readonly offer = input.required<FlightOfferResponse>();
}
