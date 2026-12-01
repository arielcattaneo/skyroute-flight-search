import { TestBed } from '@angular/core/testing';

import { Clock, addDays, localIsoDate } from './clock';

describe('localIsoDate', () => {
  // Built from local date parts, so both instants stay on their local day in
  // any time zone. toISOString() would move one of them to another day
  // anywhere except UTC.
  it('keeps a late evening on its local date', () => {
    expect(localIsoDate(new Date(2026, 11, 31, 23, 30))).toBe('2026-12-31');
  });

  it('keeps an early morning on its local date', () => {
    expect(localIsoDate(new Date(2027, 0, 1, 0, 30))).toBe('2027-01-01');
  });
});

describe('addDays', () => {
  it('crosses month and year ends', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2027-02-28', 1)).toBe('2027-03-01');
  });

  it('counts a leap year', () => {
    expect(addDays('2027-12-01', 365)).toBe('2028-11-30');
  });
});

describe('Clock', () => {
  afterEach(() => vi.useRealTimers());

  it('answers today in the local calendar', () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date(2026, 11, 1, 23, 45));

    expect(TestBed.inject(Clock).today()).toBe('2026-12-01');
  });
});
