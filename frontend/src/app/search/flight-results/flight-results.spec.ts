import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { FlightSearchRequest, FlightSearchResponse } from '../../api/flight-search.model';
import { FlightResults } from './flight-results';

const SEARCH: FlightSearchRequest = {
  origin: 'EZE',
  destination: 'MAD',
  departureDate: '2026-12-15',
  passengers: 3,
  cabinClass: 'Economy',
};

// Three passengers on purpose: with one, the total and the per-passenger
// price are the same number and a mix-up between them would go unnoticed.
const RESPONSE: FlightSearchResponse = {
  offers: [
    {
      provider: 'GlobalAir',
      flightNumber: 'GA6933',
      origin: 'EZE',
      destination: 'MAD',
      departureTime: '2026-12-15T21:30:00-03:00',
      arrivalTime: '2026-12-16T13:50:00+01:00',
      durationMinutes: 740,
      cabinClass: 'Economy',
      price: { perPassenger: 1526.63, passengers: 3, total: 4579.89, currency: 'USD' },
    },
    {
      provider: 'BudgetWings',
      flightNumber: 'BW4120',
      origin: 'EZE',
      destination: 'MAD',
      departureTime: '2026-12-15T06:00:00-03:00',
      arrivalTime: '2026-12-15T23:15:00+01:00',
      durationMinutes: 795,
      cabinClass: 'Economy',
      price: { perPassenger: 434.07, passengers: 3, total: 1302.21, currency: 'USD' },
    },
  ],
  providers: [
    { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
    { provider: 'BudgetWings', status: 'Succeeded', offerCount: 1 },
  ],
};

describe('FlightResults', () => {
  let fixture: ComponentFixture<FlightResults>;
  let element: HTMLElement;

  async function render(response: FlightSearchResponse, search = SEARCH): Promise<void> {
    fixture = TestBed.createComponent(FlightResults);
    fixture.componentRef.setInput('search', search);
    fixture.componentRef.setInput('response', response);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function cells(row: number): string[] {
    const tr = element.querySelectorAll('tbody tr')[row];
    return [...tr.querySelectorAll('td')].map((td) => td.textContent!.replace(/\s+/g, ' ').trim());
  }

  function text(selector: string): string {
    return element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  it('shows the seven columns', async () => {
    await render(RESPONSE);

    const headers = [...element.querySelectorAll('th')].map((th) => th.textContent?.trim());
    expect(headers).toEqual([
      'Airline',
      'Flight',
      'Departs',
      'Arrives',
      'Duration',
      'Cabin',
      'Price',
    ]);
    expect(cells(0).slice(0, 6)).toEqual([
      'GlobalAir',
      'GA6933',
      '21:30',
      '13:50 +1 next day',
      '12h 20m',
      'Economy',
    ]);
  });

  it('shows the total as the headline price and the per-passenger price as secondary', async () => {
    await render(RESPONSE);

    const price = element.querySelectorAll('tbody tr')[0].querySelector('.price')!;
    expect(price.querySelector('.total')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'USD 4,579.89 total',
    );
    expect(price.querySelector('.per-passenger')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'USD 1,526.63 per passenger × 3',
    );
  });

  it('keeps each time in its own airport, with no next-day mark on a same-day arrival', async () => {
    await render(RESPONSE);

    expect(cells(1).slice(2, 4)).toEqual(['06:00', '23:15']);
  });

  it('keeps the offers in the order the API sent them', async () => {
    await render(RESPONSE);

    expect(
      [...element.querySelectorAll('tbody tr')].map((tr) => tr.querySelector('td')?.textContent),
    ).toEqual(['GlobalAir', 'BudgetWings']);
  });

  it('summarises the search in the caption, with the date as searched', async () => {
    await render(RESPONSE);

    expect(text('caption')).toBe(
      'EZE → to MAD · Tue 15 Dec 2026 · 3 passengers · Economy · 2 flights',
    );
  });

  it('says clearly when there are no flights', async () => {
    await render({ ...RESPONSE, offers: [] });

    expect(element.querySelector('table')).toBeNull();
    expect(text('.empty')).toBe('No flights found from EZE to MAD on Tue 15 Dec 2026.');
  });

  it('warns when an airline did not answer, naming it as the API does', async () => {
    await render({
      offers: [RESPONSE.offers[0]],
      providers: [
        { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
        { provider: 'BudgetWings', status: 'TimedOut', offerCount: 0 },
      ],
    });

    expect(text('.notice')).toBe('BudgetWings did not answer, so these results may be incomplete.');
  });

  it('tells an empty result from a failure when no airline answered', async () => {
    await render({
      offers: [],
      providers: [
        { provider: 'GlobalAir', status: 'Failed', offerCount: 0 },
        { provider: 'BudgetWings', status: 'TimedOut', offerCount: 0 },
      ],
    });

    expect(text('.notice')).toBe(
      'GlobalAir and BudgetWings did not answer, so these results may be incomplete.',
    );
    expect(text('.empty')).toContain('No flights found');
  });

  it('shows no warning when every airline answered', async () => {
    await render(RESPONSE);

    expect(element.querySelector('.notice')).toBeNull();
  });

  it(
    'has no accessibility violations with results, without them, and with a warning',
    async () => {
      await render(RESPONSE);
      expect(await axeViolations(element)).toEqual([]);

      await render({
        offers: [],
        providers: [{ provider: 'GlobalAir', status: 'Failed', offerCount: 0 }],
      });
      expect(await axeViolations(element)).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
