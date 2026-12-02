import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { BookingRequest } from './booking.model';
import { BookingsApi } from './bookings-api';

describe('BookingsApi', () => {
  let api: BookingsApi;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(BookingsApi);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('posts the booking as JSON, as it was given', () => {
    const booking: BookingRequest = {
      search: {
        origin: 'EZE',
        destination: 'MAD',
        departureDate: '2026-12-15',
        passengers: 1,
        cabinClass: 'Economy',
      },
      offerId: '8fda0d66a43e3db0',
      expectedTotal: 1526.63,
      travellers: [{ fullName: 'Passenger One', documentNumber: 'AB100001' }],
      contactEmail: 'traveller@example.com',
    };

    api.create(booking).subscribe();

    const request = httpTesting.expectOne('/api/bookings');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(booking);
    request.flush({});
  });

  it('reads a booking by its reference, escaped for the URL', () => {
    api.get('K7M2QP').subscribe();
    api.get('a/b?c').subscribe();

    const plain = httpTesting.expectOne('/api/bookings/K7M2QP');
    const escaped = httpTesting.expectOne('/api/bookings/a%2Fb%3Fc');
    expect(plain.request.method).toBe('GET');
    plain.flush({});
    escaped.flush({});
  });
});
