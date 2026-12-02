import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from './app.routes';
import { App } from './app';
import { BookingConfirmationPage } from './booking/booking-confirmation-page/booking-confirmation-page';
import { BookingPage } from './booking/booking-page/booking-page';
import { SearchPage } from './search/search-page/search-page';

describe('App', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify({ ignoreCancelled: true }));

  it('shows the product name in a header and the page in the main landmark', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('header h1')?.textContent).toBe('SkyRoute');
    expect(element.querySelector('main router-outlet')).not.toBeNull();
  });

  it('opens the search page at the root URL, and at any unknown one', async () => {
    const harness = await RouterTestingHarness.create();

    expect(await harness.navigateByUrl('/', SearchPage)).toBeInstanceOf(SearchPage);
    expect(await harness.navigateByUrl('/nowhere', SearchPage)).toBeInstanceOf(SearchPage);
    TestBed.inject(HttpTestingController).match('/api/airports');
  });

  it('opens the booking page from its URL', async () => {
    const harness = await RouterTestingHarness.create();

    expect(await harness.navigateByUrl('/booking', BookingPage)).toBeInstanceOf(BookingPage);
  });

  it('opens a booking confirmation from its reference', async () => {
    const harness = await RouterTestingHarness.create();

    expect(await harness.navigateByUrl('/bookings/K7M2QP', BookingConfirmationPage)).toBeInstanceOf(
      BookingConfirmationPage,
    );
    TestBed.inject(HttpTestingController).match('/api/bookings/K7M2QP');
  });
});
