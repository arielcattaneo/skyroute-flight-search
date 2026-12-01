import { Injectable } from '@angular/core';

/**
 * The current date as the browser's calendar sees it. Code that needs "today"
 * asks this service instead of calling `new Date()`, so tests can fix the
 * date, as the backend does with `TimeProvider`.
 */
@Injectable({
  providedIn: 'root',
})
export class Clock {
  /** Today in the browser's local calendar, as yyyy-MM-dd. */
  today(): string {
    return localIsoDate(this.now());
  }

  /** The current instant. Tests replace this class to fix it. */
  protected now(): Date {
    return new Date();
  }
}

/**
 * The local calendar date of an instant, as yyyy-MM-dd. Built from the local
 * date parts on purpose: `toISOString()` gives the UTC date, which is already
 * tomorrow in the evening west of Greenwich.
 */
export function localIsoDate(instant: Date): string {
  const year = String(instant.getFullYear()).padStart(4, '0');
  const month = String(instant.getMonth() + 1).padStart(2, '0');
  const day = String(instant.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

/**
 * Adds whole days to a yyyy-MM-dd calendar date. Works in UTC, where every
 * day has 24 hours, so a daylight saving change cannot shift the result.
 */
export function addDays(isoDate: string, days: number): string {
  const [year, month, day] = isoDate.split('-').map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}
