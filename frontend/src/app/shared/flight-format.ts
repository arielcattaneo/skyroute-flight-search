import { Pipe, PipeTransform } from '@angular/core';

import { CabinClass } from '../api/flight-search.model';

/*
 * Display formatting for flights. Each rule is a plain function, so it can be
 * tested and reused outside templates; the pipes only delegate to them.
 */

const CABIN_LABELS: Readonly<Record<CabinClass, string>> = {
  Economy: 'Economy',
  Business: 'Business',
  FirstClass: 'First Class',
};

/** How a cabin class reads on screen: the API's FirstClass is "First Class". */
export function cabinLabel(cabin: CabinClass): string {
  return CABIN_LABELS[cabin];
}

/** `{{ offer.cabinClass | cabinLabel }}` */
@Pipe({ name: 'cabinLabel' })
export class CabinLabelPipe implements PipeTransform {
  transform(cabin: CabinClass): string {
    return cabinLabel(cabin);
  }
}

/*
 * Times arrive as ISO 8601 with the airport's UTC offset, for example
 * 2026-12-15T21:30:00-03:00, already in that airport's local time. They are
 * read from the text, never through Date: a Date would convert them to the
 * browser's time zone, and a departure from Buenos Aires would show Madrid
 * time to a traveller in Madrid.
 */
const LOCAL_DATE_TIME = /^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})/;

/** The airport's local clock time of an ISO 8601 date-time, as HH:mm. */
export function localTime(isoDateTime: string): string {
  return LOCAL_DATE_TIME.exec(isoDateTime)?.[2] ?? isoDateTime;
}

/** The airport's local calendar date of an ISO 8601 date-time, as yyyy-MM-dd. */
export function localDate(isoDateTime: string): string {
  return LOCAL_DATE_TIME.exec(isoDateTime)?.[1] ?? isoDateTime;
}

/**
 * How many calendar days after the departure's local date the arrival's local
 * date is: 1 for an overnight flight, 0 for a same-day one.
 */
export function dayOffset(departure: string, arrival: string): number {
  const departureDate = LOCAL_DATE_TIME.exec(departure)?.[1];
  const arrivalDate = LOCAL_DATE_TIME.exec(arrival)?.[1];
  if (!departureDate || !arrivalDate) {
    return 0;
  }
  const millisecondsPerDay = 24 * 60 * 60 * 1000;
  return Math.round((Date.parse(arrivalDate) - Date.parse(departureDate)) / millisecondsPerDay);
}

/** A duration in minutes as "12h 05m", or "50m" under an hour. */
export function flightDuration(totalMinutes: number): string {
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return hours > 0 ? `${hours}h ${String(minutes).padStart(2, '0')}m` : `${minutes}m`;
}

/** `{{ offer.departureTime | localTime }}` */
@Pipe({ name: 'localTime' })
export class LocalTimePipe implements PipeTransform {
  transform(isoDateTime: string): string {
    return localTime(isoDateTime);
  }
}

/** `{{ offer.departureTime | localDate }}` */
@Pipe({ name: 'localDate' })
export class LocalDatePipe implements PipeTransform {
  transform(isoDateTime: string): string {
    return localDate(isoDateTime);
  }
}

/** `{{ offer.arrivalTime | dayOffset: offer.departureTime }}` */
@Pipe({ name: 'dayOffset' })
export class DayOffsetPipe implements PipeTransform {
  transform(arrival: string, departure: string): number {
    return dayOffset(departure, arrival);
  }
}

/** `{{ offer.durationMinutes | flightDuration }}` */
@Pipe({ name: 'flightDuration' })
export class FlightDurationPipe implements PipeTransform {
  transform(totalMinutes: number): string {
    return flightDuration(totalMinutes);
  }
}
