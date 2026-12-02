import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  TestRequest,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { Injectable } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { BW4120, GA6933 } from '../../../testing/flight-offers';
import { AirportResponse } from '../../api/airport.model';
import { FlightSearchResponse } from '../../api/flight-search.model';
import { routes } from '../../app.routes';
import { BookingPage } from '../../booking/booking-page/booking-page';
import { Clock } from '../../core/clock';
import { SearchPage } from './search-page';

@Injectable()
class FixedClock extends Clock {
  override today(): string {
    return '2026-12-01';
  }
}

const AIRPORTS: AirportResponse[] = [
  {
    code: 'EZE',
    name: 'Ministro Pistarini',
    city: 'Buenos Aires',
    countryCode: 'AR',
    countryName: 'Argentina',
  },
  {
    code: 'MAD',
    name: 'Adolfo Suárez Madrid-Barajas',
    city: 'Madrid',
    countryCode: 'ES',
    countryName: 'Spain',
  },
];

const SEARCH_URL =
  '/?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy';

// Three passengers, so the total and the per-passenger price differ.
const RESPONSE: FlightSearchResponse = {
  offers: [GA6933],
  providers: [
    { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
    { provider: 'BudgetWings', status: 'Succeeded', offerCount: 0 },
  ],
};

// A cheaper, earlier flight next to the one above, so the order shows.
const TWO_OFFERS: FlightSearchResponse = {
  offers: [GA6933, BW4120],
  providers: [
    { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
    { provider: 'BudgetWings', status: 'Succeeded', offerCount: 1 },
  ],
};

describe('SearchPage', () => {
  let harness: RouterTestingHarness;
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Clock, useClass: FixedClock },
      ],
    });
    httpTesting = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => httpTesting.verify());

  /** Opens a URL and answers the airports request. */
  async function open(url: string): Promise<void> {
    await harness.navigateByUrl(url, SearchPage);
    httpTesting.expectOne('/api/airports').flush(AIRPORTS);
    await harness.fixture.whenStable();
  }

  function searchRequests(): TestRequest[] {
    return httpTesting.match((request) => request.url === '/api/flights/search');
  }

  async function answer(request: TestRequest, body: string | object, status = 200): Promise<void> {
    request.flush(body, status === 200 ? undefined : { status, statusText: 'Error' });
    await harness.fixture.whenStable();
  }

  function page(): HTMLElement {
    return harness.routeNativeElement!;
  }

  function text(selector: string): string {
    return page().querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  function flightNumbers(): string[] {
    return [...page().querySelectorAll<HTMLTableRowElement>('tbody tr')].map(
      (tr) => tr.cells[1].textContent?.trim() ?? '',
    );
  }

  async function chooseOrder(value: string): Promise<void> {
    const select = page().querySelector<HTMLSelectElement>('#sort-order')!;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
  }

  async function submitForm(): Promise<void> {
    page().querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await harness.fixture.whenStable();
  }

  it('shows the form and runs no search when the URL holds none', async () => {
    await open('/');

    expect(page().querySelector('app-search-form')).not.toBeNull();
    expect(searchRequests()).toEqual([]);
  });

  it('runs the search in the URL, which is what a reload or the back button does', async () => {
    await open(SEARCH_URL);

    const [request] = searchRequests();
    expect(request.request.urlWithParams).toBe(
      '/api/flights/search?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy',
    );
    expect(page().querySelector<HTMLSelectElement>('#origin')!.value).toBe('EZE');

    await answer(request, RESPONSE);
    expect(page().querySelectorAll('tbody tr').length).toBe(1);
  });

  it('shows a loading indicator while the search runs', async () => {
    await open(SEARCH_URL);

    expect(text('.loading')).toBe('Searching flights…');
    expect(text('[role=status]')).toBe('Searching flights…');
    expect(page().querySelector<HTMLButtonElement>('button[type=submit]')!.disabled).toBe(true);

    await answer(searchRequests()[0], RESPONSE);
    expect(page().querySelector('.loading')).toBeNull();
  });

  it('shows the total as the headline price and the per-passenger price as secondary', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], RESPONSE);

    expect(text('tbody .total')).toBe('USD 4,579.89 total');
    expect(text('tbody .per-passenger')).toBe('USD 1,526.63 per passenger × 3');
    expect(text('tbody tr td:nth-child(4)')).toBe('13:50 +1 next day');
    expect(text('[role=status]')).toBe('1 flight found.');
  });

  it('puts a submitted search in the URL and sends exactly one request for it', async () => {
    await open('/');
    const form = page();
    const choose = (id: string, value: string) => {
      const select = form.querySelector<HTMLSelectElement>(`#${id}`)!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
    };
    choose('origin', 'EZE');
    choose('destination', 'MAD');
    const date = form.querySelector<HTMLInputElement>('#departureDate')!;
    date.value = '2026-12-15';
    date.dispatchEvent(new Event('input'));

    await submitForm();

    expect(TestBed.inject(Router).url).toBe(
      '/?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=1&cabinClass=Economy',
    );
    const requests = searchRequests();
    expect(requests.length).toBe(1);
    requests[0].flush(RESPONSE);
  });

  it('runs the same search again when it is submitted again, as a retry', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], 'boom', 500);
    expect(text('.problem')).toBe('The search could not be completed. Try again.');

    await submitForm();

    const retry = searchRequests();
    expect(retry.length).toBe(1);
    await answer(retry[0], RESPONSE);
    expect(page().querySelectorAll('tbody tr').length).toBe(1);
  });

  it('re-sorts the results without sending a request or changing the URL', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], TWO_OFFERS);
    expect(flightNumbers()).toEqual(['BW4120', 'GA6933']);

    await chooseOrder('price-descending');
    await chooseOrder('duration');
    await chooseOrder('departure');
    await chooseOrder('price-descending');

    expect(flightNumbers()).toEqual(['GA6933', 'BW4120']);
    httpTesting.expectNone((request) => request.url === '/api/flights/search');
    expect(TestBed.inject(Router).url).toBe(SEARCH_URL);
  });

  it('keeps the chosen order for the next search', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], TWO_OFFERS);
    await chooseOrder('price-descending');

    const date = page().querySelector<HTMLInputElement>('#departureDate')!;
    date.value = '2026-12-16';
    date.dispatchEvent(new Event('input'));
    await submitForm();
    const next = searchRequests();
    expect(next.length).toBe(1);
    expect(next[0].request.params.get('departureDate')).toBe('2026-12-16');
    await answer(next[0], TWO_OFFERS);

    expect(flightNumbers()).toEqual(['GA6933', 'BW4120']);
    expect(page().querySelector<HTMLSelectElement>('#sort-order')!.value).toBe('price-descending');
  });

  it('opens the booking page for the offer the traveller selects', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], TWO_OFFERS);

    page().querySelector<HTMLAnchorElement>('tbody tr:last-child td.action a')!.click();
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe(
      '/booking?origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy&offer=8fda0d66a43e3db0',
    );
    expect(harness.routeDebugElement!.componentInstance).toBeInstanceOf(BookingPage);
    // The booking page finds the offer by running the same search again.
    const [again] = searchRequests();
    expect(again.request.params.get('origin')).toBe('EZE');
    again.flush(TWO_OFFERS);
  });

  it('says clearly when there are no flights', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], { ...RESPONSE, offers: [] });

    expect(text('.empty')).toBe('No flights found from EZE to MAD on Tue 15 Dec 2026.');
    expect(text('[role=status]')).toBe('No flights found.');
  });

  it('warns when an airline did not answer', async () => {
    await open(SEARCH_URL);
    await answer(searchRequests()[0], {
      ...RESPONSE,
      providers: [
        { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
        { provider: 'BudgetWings', status: 'Failed', offerCount: 0 },
      ],
    });

    expect(text('.notice')).toBe('BudgetWings did not answer, so these results may be incomplete.');
  });

  it('shows the server validation errors under the fields they name', async () => {
    await open(SEARCH_URL);
    await answer(
      searchRequests()[0],
      {
        status: 400,
        errors: {
          departureDate: ['The departure date is in the past: today is 2026-12-16 in Madrid.'],
        },
      },
      400,
    );

    expect(text('#departureDate-error')).toBe(
      'The departure date is in the past: today is 2026-12-16 in Madrid.',
    );
    expect(text('.problem')).toBe(
      'The search could not run. Check the fields marked with an error.',
    );
  });

  it('does not search when the URL holds a search the rules reject, and shows why', async () => {
    await open(
      '/?origin=EZE&destination=MAD&departureDate=2026-11-30&passengers=3&cabinClass=Economy',
    );

    expect(searchRequests()).toEqual([]);
    expect(text('#departureDate-error')).toBe('The departure date is in the past.');
  });

  it('says the backend is unreachable when the airports cannot be loaded', async () => {
    await harness.navigateByUrl('/', SearchPage);
    httpTesting.expectOne('/api/airports').error(new ProgressEvent('error'));
    await harness.fixture.whenStable();

    expect(text('[role=alert]')).toBe(
      'Backend unreachable. Is the API running on http://localhost:5080?',
    );
    expect(page().querySelector('app-search-form')).toBeNull();
  });

  it(
    'has no accessibility violations with results on screen',
    async () => {
      await open(SEARCH_URL);
      await answer(searchRequests()[0], RESPONSE);

      expect(await axeViolations(page())).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
