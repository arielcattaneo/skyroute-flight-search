import { cabinLabel, dayOffset, flightDuration, localDate, localTime } from './flight-format';

describe('flight formatting', () => {
  describe('localTime', () => {
    // Offsets chosen to differ from any one machine's zone: a version that
    // went through Date would show at least one of them in another time.
    it('shows the clock time of the airport, whatever the browser time zone', () => {
      expect(localTime('2026-12-15T21:30:00-03:00')).toBe('21:30');
      expect(localTime('2026-12-16T13:50:00+01:00')).toBe('13:50');
      expect(localTime('2027-07-04T06:05:00-04:00')).toBe('06:05');
    });

    it('ignores fractional seconds', () => {
      expect(localTime('2026-12-15T21:30:00.5-03:00')).toBe('21:30');
    });
  });

  describe('localDate', () => {
    it('is the calendar date at the airport, whatever the browser time zone', () => {
      // 21:30 in Buenos Aires is already the next day in UTC.
      expect(localDate('2026-12-15T21:30:00-03:00')).toBe('2026-12-15');
      expect(localDate('2026-12-16T00:30:00+01:00')).toBe('2026-12-16');
    });
  });

  describe('dayOffset', () => {
    it('is 1 for a flight that lands the next local day', () => {
      expect(dayOffset('2026-12-15T21:30:00-03:00', '2026-12-16T13:50:00+01:00')).toBe(1);
    });

    it('is 0 for a flight that lands the same local day', () => {
      expect(dayOffset('2026-12-15T07:15:00-03:00', '2026-12-15T09:10:00-03:00')).toBe(0);
    });

    it('counts local dates, not elapsed hours', () => {
      // 23:00 to 00:30 is 90 minutes, and still the next day.
      expect(dayOffset('2026-12-15T23:00:00-03:00', '2026-12-16T00:30:00-03:00')).toBe(1);
    });

    it('crosses a month end', () => {
      expect(dayOffset('2026-12-31T21:30:00-03:00', '2027-01-01T13:50:00+01:00')).toBe(1);
    });
  });

  describe('flightDuration', () => {
    it('shows hours and two-digit minutes', () => {
      expect(flightDuration(740)).toBe('12h 20m');
      expect(flightDuration(125)).toBe('2h 05m');
      expect(flightDuration(120)).toBe('2h 00m');
    });

    it('shows only minutes under an hour', () => {
      expect(flightDuration(50)).toBe('50m');
    });
  });

  it('labels the cabin classes for display', () => {
    expect(cabinLabel('Economy')).toBe('Economy');
    expect(cabinLabel('Business')).toBe('Business');
    expect(cabinLabel('FirstClass')).toBe('First Class');
  });
});
