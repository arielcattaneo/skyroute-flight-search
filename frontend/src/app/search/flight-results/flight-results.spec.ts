import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { BW4120, GA6933 } from '../../../testing/flight-offers';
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
  offers: [GA6933, BW4120],
  providers: [
    { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
    { provider: 'BudgetWings', status: 'Succeeded', offerCount: 1 },
  ],
};

describe('FlightResults', () => {
  let fixture: ComponentFixture<FlightResults>;
  let element: HTMLElement;

  // The rows link to the booking page.
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  async function render(response: FlightSearchResponse, search = SEARCH): Promise<void> {
    fixture = TestBed.createComponent(FlightResults);
    fixture.componentRef.setInput('search', search);
    fixture.componentRef.setInput('response', response);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  function row(flightNumber: string): HTMLTableRowElement {
    return [...element.querySelectorAll<HTMLTableRowElement>('tbody tr')].find(
      (tr) => tr.cells[1].textContent?.trim() === flightNumber,
    )!;
  }

  function cells(flightNumber: string): string[] {
    return [...row(flightNumber).cells].map((td) => td.textContent!.replace(/\s+/g, ' ').trim());
  }

  function flightNumbers(): string[] {
    return [...element.querySelectorAll<HTMLTableRowElement>('tbody tr')].map(
      (tr) => tr.cells[1].textContent?.trim() ?? '',
    );
  }

  function sortSelect(): HTMLSelectElement | null {
    return element.querySelector<HTMLSelectElement>('#sort-order');
  }

  async function chooseOrder(value: string): Promise<void> {
    const select = sortSelect()!;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  /** The aria-sort of each column header that has one. */
  function headerSorts(): Record<string, string> {
    return Object.fromEntries(
      [...element.querySelectorAll('th[aria-sort]')].map((th) => [
        th.textContent!.trim(),
        th.getAttribute('aria-sort')!,
      ]),
    );
  }

  function text(selector: string): string {
    return element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  it('shows the seven columns, and a column to book', async () => {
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
      'Booking',
    ]);
    expect(cells('GA6933').slice(0, 6)).toEqual([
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

    const price = row('GA6933').querySelector('.price')!;
    expect(price.querySelector('.total')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'USD 4,579.89 total',
    );
    expect(price.querySelector('.per-passenger')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'USD 1,526.63 per passenger × 3',
    );
  });

  it('links each offer to its booking page, with the search and the offer id', async () => {
    await render(RESPONSE);

    const link = row('GA6933').querySelector<HTMLAnchorElement>('td.action a')!;
    expect(link.getAttribute('href')).toBe(
      '/booking?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy&offer=8fda0d66a43e3db0',
    );
    expect(link.textContent!.replace(/\s+/g, ' ').trim()).toBe('Select GlobalAir GA6933');
  });

  it('keeps each time in its own airport, with no next-day mark on a same-day arrival', async () => {
    await render(RESPONSE);

    expect(cells('BW4120').slice(2, 4)).toEqual(['06:00', '23:15']);
  });

  it('lists the cheapest first by default, whatever order the API sent', async () => {
    await render(RESPONSE);

    expect(flightNumbers()).toEqual(['BW4120', 'GA6933']);
    expect(sortSelect()!.value).toBe('price-ascending');
    expect(headerSorts()).toEqual({ Price: 'ascending' });
  });

  it('offers the four orders', async () => {
    await render(RESPONSE);

    expect([...sortSelect()!.options].map((option) => option.textContent?.trim())).toEqual([
      'Price, lowest first',
      'Price, highest first',
      'Duration, shortest first',
      'Departure, earliest first',
    ]);
    expect(element.querySelector('label[for=sort-order]')?.textContent?.trim()).toBe('Sort by');
  });

  it('reorders the rows when another order is chosen, and tells the page', async () => {
    await render(RESPONSE);

    await chooseOrder('price-descending');
    expect(flightNumbers()).toEqual(['GA6933', 'BW4120']);
    expect(headerSorts()).toEqual({ Price: 'descending' });
    expect(fixture.componentInstance.sortOrder()).toBe('price-descending');

    await chooseOrder('departure');
    expect(flightNumbers()).toEqual(['BW4120', 'GA6933']);
    expect(headerSorts()).toEqual({ Departs: 'ascending' });

    await chooseOrder('duration');
    expect(flightNumbers()).toEqual(['GA6933', 'BW4120']);
    expect(headerSorts()).toEqual({ Duration: 'ascending' });
  });

  it('shows the offers in the order it is given', async () => {
    fixture = TestBed.createComponent(FlightResults);
    fixture.componentRef.setInput('search', SEARCH);
    fixture.componentRef.setInput('response', RESPONSE);
    fixture.componentRef.setInput('sortOrder', 'price-descending');
    element = fixture.nativeElement;
    await fixture.whenStable();

    expect(flightNumbers()).toEqual(['GA6933', 'BW4120']);
    expect(sortSelect()!.value).toBe('price-descending');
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
    expect(sortSelect()).toBeNull();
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
