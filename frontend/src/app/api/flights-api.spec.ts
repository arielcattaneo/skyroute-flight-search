import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { FlightsApi } from './flights-api';

describe('FlightsApi', () => {
  let api: FlightsApi;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(FlightsApi);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('sends the search as query parameters named like the API', () => {
    api
      .search({
        origin: 'EZE',
        destination: 'MAD',
        departureDate: '2027-03-15',
        passengers: 3,
        cabinClass: 'FirstClass',
      })
      .subscribe();

    const request = httpTesting.expectOne((req) => req.url === '/api/flights/search');

    expect(request.request.method).toBe('GET');
    expect(request.request.urlWithParams).toBe(
      '/api/flights/search?origin=EZE&destination=MAD&departureDate=2027-03-15&passengers=3&cabinClass=FirstClass',
    );
    request.flush({ offers: [], providers: [] });
  });
});
