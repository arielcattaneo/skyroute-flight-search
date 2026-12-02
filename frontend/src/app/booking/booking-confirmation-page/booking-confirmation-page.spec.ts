import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { GA6933 } from '../../../testing/flight-offers';
import { BookingResponse } from '../../api/booking.model';
import { routes } from '../../app.routes';
import { BookingConfirmationPage } from './booking-confirmation-page';

const BOOKING: BookingResponse = {
  reference: 'K7M2QP',
  offer: GA6933,
  travellers: [
    { fullName: 'Passenger One', documentType: 'Passport', documentNumber: 'AB100001' },
    { fullName: 'Passenger Two', documentType: 'Passport', documentNumber: 'AB100002' },
    { fullName: 'Passenger Three', documentType: 'Passport', documentNumber: 'AB100003' },
  ],
  contactEmail: 'traveller@example.com',
  bookedAt: '2026-12-02T01:00:00+00:00',
};

describe('BookingConfirmationPage', () => {
  let harness: RouterTestingHarness;
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    harness = await RouterTestingHarness.create();
    httpTesting = TestBed.inject(HttpTestingController);
  });

  // No other request than the ones each test answers: in particular, no POST.
  afterEach(() => httpTesting.verify());

  async function open(reference: string): Promise<void> {
    await harness.navigateByUrl(`/bookings/${reference}`, BookingConfirmationPage);
  }

  async function answer(body: object | string, status = 200): Promise<void> {
    const request = httpTesting.expectOne(
      (req) => req.method === 'GET' && req.url.startsWith('/api/bookings/'),
    );
    request.flush(body, status === 200 ? undefined : { status, statusText: 'Error' });
    await harness.fixture.whenStable();
  }

  function page(): HTMLElement {
    return harness.routeNativeElement!;
  }

  function text(selector: string): string {
    return page().querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  it('reads the booking named in the URL and shows its reference first', async () => {
    await open('K7M2QP');
    httpTesting.expectOne('/api/bookings/K7M2QP').flush(BOOKING);
    await harness.fixture.whenStable();

    expect(text('h2')).toBe('Booking confirmed');
    expect(text('.reference')).toBe('Your booking reference is K7M2QP');
    expect(text('[role=status]')).toBe('Booking confirmed. Your reference is K7M2QP.');
  });

  it('shows the flight with the total as the headline, and each traveller with their document', async () => {
    await open('K7M2QP');
    await answer(BOOKING);

    expect(text('app-flight-summary .total dt')).toBe('Total');
    expect(text('app-flight-summary .total dd')).toBe('USD 4,579.89');
    expect(
      [...page().querySelectorAll('.travellers li')].map((li) =>
        li.textContent!.replace(/\s+/g, ' ').trim(),
      ),
    ).toEqual([
      'Passenger One, Passport Number AB100001',
      'Passenger Two, Passport Number AB100002',
      'Passenger Three, Passport Number AB100003',
    ]);
  });

  it('names the national ID for a domestic booking', async () => {
    await open('K7M2QP');
    await answer({
      ...BOOKING,
      travellers: [
        { fullName: 'Passenger One', documentType: 'NationalId', documentNumber: '12345678' },
      ],
    });

    expect(text('.travellers li')).toBe('Passenger One, National ID 12345678');
  });

  it('reads the booking again when the reference in the URL changes, and never books', async () => {
    await open('K7M2QP');
    await answer(BOOKING);
    await open('B2C3D4');

    // A second GET, and nothing else: verify() fails on any other request.
    httpTesting.expectOne('/api/bookings/B2C3D4').flush({ ...BOOKING, reference: 'B2C3D4' });
    await harness.fixture.whenStable();

    expect(text('.reference')).toBe('Your booking reference is B2C3D4');
  });

  it('says so when no booking has the reference', async () => {
    await open('ZZZZZZ');
    await answer({ title: 'Booking not found.' }, 404);

    expect(text('.problem')).toBe('No booking has the reference ZZZZZZ.');
  });

  it('offers to try again when the booking cannot be loaded', async () => {
    await open('K7M2QP');
    await answer('Server error', 500);

    expect(text('.problem')).toBe('The booking could not be loaded.');

    page().querySelector<HTMLButtonElement>('button')!.click();
    await harness.fixture.whenStable();
    await answer(BOOKING);

    expect(text('.reference')).toBe('Your booking reference is K7M2QP');
  });

  it(
    'has no accessibility violations',
    async () => {
      await open('K7M2QP');
      await answer(BOOKING);

      expect(await axeViolations(page())).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
