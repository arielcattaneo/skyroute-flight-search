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
import { BW4120, GA2310, GA6933 } from '../../../testing/flight-offers';
import {
  BookingResponse,
  OFFER_UNAVAILABLE_PROBLEM,
  PRICE_CHANGED_PROBLEM,
} from '../../api/booking.model';
import { FlightSearchResponse } from '../../api/flight-search.model';
import { routes } from '../../app.routes';
import { Clock } from '../../core/clock';
import { BookingConfirmationPage } from '../booking-confirmation-page/booking-confirmation-page';
import { BookingPage } from './booking-page';

@Injectable()
class FixedClock extends Clock {
  override today(): string {
    return '2026-12-01';
  }
}

const SEARCH_QUERY =
  'origin=EZE&destination=MAD&departureDate=2026-12-15&passengers=3&cabinClass=Economy';
const BOOKING_URL = `/booking?${SEARCH_QUERY}&offer=${GA6933.id}`;

const RESULTS: FlightSearchResponse = {
  offers: [BW4120, GA6933],
  providers: [
    { provider: 'GlobalAir', status: 'Succeeded', offerCount: 1 },
    { provider: 'BudgetWings', status: 'Succeeded', offerCount: 1 },
  ],
};

const BOOKED: BookingResponse = {
  reference: 'K7M2QP',
  offer: GA6933,
  travellers: [
    { fullName: 'Passenger 1', documentType: 'Passport', documentNumber: 'AB100001' },
    { fullName: 'Passenger 2', documentType: 'Passport', documentNumber: 'AB100002' },
    { fullName: 'Passenger 3', documentType: 'Passport', documentNumber: 'AB100003' },
  ],
  contactEmail: 'traveller@example.com',
  bookedAt: '2026-12-02T01:00:00+00:00',
};

describe('BookingPage', () => {
  let harness: RouterTestingHarness;
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes),
        { provide: Clock, useClass: FixedClock },
      ],
    });
    harness = await RouterTestingHarness.create();
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  function searchRequests(): TestRequest[] {
    return httpTesting.match((request) => request.url === '/api/flights/search');
  }

  function postRequests(): TestRequest[] {
    return httpTesting.match((request) => request.method === 'POST');
  }

  async function answer(request: TestRequest, body: object | string, status = 200): Promise<void> {
    request.flush(body, status === 200 ? undefined : { status, statusText: 'Error' });
    await harness.fixture.whenStable();
  }

  /** Opens the booking page and answers its search with the given results. */
  async function open(url = BOOKING_URL, results: FlightSearchResponse = RESULTS): Promise<void> {
    await harness.navigateByUrl(url, BookingPage);
    const [search] = searchRequests();
    await answer(search, results);
  }

  function page(): HTMLElement {
    return harness.routeNativeElement!;
  }

  function text(selector: string): string {
    return page().querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  async function type(id: string, value: string): Promise<void> {
    const input = page().querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    await harness.fixture.whenStable();
  }

  async function fillAndConfirm(numbers = ['AB100001', 'AB100002', 'AB100003']): Promise<void> {
    for (const [index, number] of numbers.entries()) {
      await type(`travellers-${index}-fullName`, `Passenger ${index + 1}`);
      await type(`travellers-${index}-documentNumber`, number);
    }
    await type('contactEmail', 'traveller@example.com');
    await click('button[type=submit]');
  }

  async function click(selector: string): Promise<void> {
    page().querySelector<HTMLButtonElement>(selector)!.click();
    await harness.fixture.whenStable();
  }

  it('runs the search in the URL and shows the offer it names, by id', async () => {
    await harness.navigateByUrl(BOOKING_URL, BookingPage);
    const [search] = searchRequests();

    expect(search.request.urlWithParams).toBe(`/api/flights/search?${SEARCH_QUERY}`);
    expect(text('[role=status]')).toBe('Finding your flight…');

    await answer(search, RESULTS);

    expect(text('dl.flight div:nth-child(2) dd')).toBe('GlobalAir GA6933');
    expect(text('dl.price .total dd')).toBe('USD 4,579.89');
    expect(page().querySelectorAll('fieldset').length).toBe(3);
    expect(text('label[for=travellers-0-documentNumber]')).toBe('Passport Number');
  });

  it('asks for national IDs on a domestic flight', async () => {
    await open(
      `/booking?origin=EZE&destination=COR&departureDate=2026-12-15&passengers=2&cabinClass=Economy&offer=${GA2310.id}`,
      { offers: [GA2310], providers: [] },
    );

    expect(page().querySelectorAll('fieldset').length).toBe(2);
    expect(text('label[for=travellers-0-documentNumber]')).toBe('National ID');
  });

  it('says the flight is gone when the search no longer has its id', async () => {
    await open(BOOKING_URL, { offers: [BW4120], providers: [] });

    expect(text('.problem')).toContain('This flight is no longer available.');
    expect(page().querySelector('a')!.getAttribute('href')).toBe(`/?${SEARCH_QUERY}`);
  });

  it('runs no search when the URL does not name a flight', async () => {
    await harness.navigateByUrl(`/booking?${SEARCH_QUERY}`, BookingPage);

    expect(searchRequests()).toEqual([]);
    expect(text('.problem')).toBe('This link does not name a flight that can be booked.');
  });

  it('offers to try again when the search fails', async () => {
    await harness.navigateByUrl(BOOKING_URL, BookingPage);
    await answer(searchRequests()[0], 'Server error', 500);

    expect(text('.problem')).toBe('The flight could not be loaded.');

    await click('button');
    await answer(searchRequests()[0], RESULTS);

    expect(text('dl.flight div:nth-child(2) dd')).toBe('GlobalAir GA6933');
  });

  it('books the offer once, confirming the total shown, and lands on the confirmation', async () => {
    await open();
    await fillAndConfirm();

    const [post] = postRequests();
    expect(post.request.url).toBe('/api/bookings');
    expect(post.request.body).toEqual({
      search: {
        origin: 'EZE',
        destination: 'MAD',
        departureDate: '2026-12-15',
        passengers: 3,
        cabinClass: 'Economy',
      },
      offerId: GA6933.id,
      expectedTotal: 4579.89,
      travellers: [
        { fullName: 'Passenger 1', documentNumber: 'AB100001' },
        { fullName: 'Passenger 2', documentNumber: 'AB100002' },
        { fullName: 'Passenger 3', documentNumber: 'AB100003' },
      ],
      contactEmail: 'traveller@example.com',
    });
    expect(text('button[type=submit]')).toBe('Confirming…');

    // A second click while the first is on its way sends nothing.
    page().querySelector('form')!.dispatchEvent(new Event('submit'));
    await harness.fixture.whenStable();
    expect(postRequests()).toEqual([]);

    await answer(post, BOOKED, 201);

    expect(TestBed.inject(Router).url).toBe('/bookings/K7M2QP');
    expect(harness.routeDebugElement!.componentInstance).toBeInstanceOf(BookingConfirmationPage);
    httpTesting.expectOne('/api/bookings/K7M2QP').flush(BOOKED);
  });

  it('puts a server error on a traveller field under that field', async () => {
    await open();
    await fillAndConfirm();

    await answer(
      postRequests()[0],
      { errors: { 'travellers[2].documentNumber': ['This route crosses a border.'] } },
      400,
    );

    expect(text('#travellers-2-documentNumber-error')).toBe('This route crosses a border.');
    expect(page().querySelector('[role=alert]')).toBeNull();
  });

  it('lists server errors about the search apart, with a way back to it', async () => {
    await open();
    await fillAndConfirm();

    await answer(
      postRequests()[0],
      { errors: { 'search.departureDate': ['The departure date is in the past.'] } },
      400,
    );

    expect(text('[role=alert] li')).toBe('The departure date is in the past.');
    expect(text('[role=alert] a')).toBe('Search again');
  });

  it('says nothing was booked when the flight is gone by the time of booking', async () => {
    await open();
    await fillAndConfirm();

    await answer(postRequests()[0], { type: OFFER_UNAVAILABLE_PROBLEM }, 409);

    expect(text('[role=alert]')).toContain(
      'This flight is no longer available, so nothing was booked.',
    );
  });

  it('shows a changed price and fetches the offer again to see it', async () => {
    await open();
    await fillAndConfirm();

    await answer(
      postRequests()[0],
      {
        type: PRICE_CHANGED_PROBLEM,
        detail: 'Nothing was booked. The total is now USD 4,600.00, not USD 4,579.89.',
      },
      409,
    );

    expect(text('[role=alert]')).toBe(
      'Nothing was booked. The total is now USD 4,600.00, not USD 4,579.89.',
    );

    await click('button.secondary');
    await answer(searchRequests()[0], {
      offers: [{ ...GA6933, price: { ...GA6933.price, perPassenger: 1533.33, total: 4599.99 } }],
      providers: [],
    });

    expect(text('dl.price .total dd')).toBe('USD 4,599.99');
    expect(page().querySelector('[role=alert]')).toBeNull();
  });

  it(
    'has no accessibility violations',
    async () => {
      await open();

      expect(await axeViolations(page())).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
