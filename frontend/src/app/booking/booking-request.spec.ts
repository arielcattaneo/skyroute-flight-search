import { FormControl } from '@angular/forms';

import { GA6933 } from '../../testing/flight-offers';
import { FlightSearchRequest } from '../api/flight-search.model';
import {
  emailAddress,
  maxTrimmedLength,
  notBlank,
  toBookingRequest,
  travellerControlId,
  travellerKey,
} from './booking-request';

const SEARCH: FlightSearchRequest = {
  origin: 'EZE',
  destination: 'MAD',
  departureDate: '2026-12-15',
  passengers: 3,
  cabinClass: 'Economy',
};

describe('booking requests', () => {
  it('names the offer and confirms the total for every passenger, not the per-passenger price', () => {
    const request = toBookingRequest(SEARCH, GA6933, {
      travellers: [
        { fullName: 'Passenger One', documentNumber: 'AB100001' },
        { fullName: 'Passenger Two', documentNumber: 'AB100002' },
        { fullName: 'Passenger Three', documentNumber: 'AB100003' },
      ],
      contactEmail: '  traveller@example.com ',
    });

    expect(request).toEqual({
      search: SEARCH,
      offerId: '8fda0d66a43e3db0',
      expectedTotal: 4579.89,
      travellers: [
        { fullName: 'Passenger One', documentNumber: 'AB100001' },
        { fullName: 'Passenger Two', documentNumber: 'AB100002' },
        { fullName: 'Passenger Three', documentNumber: 'AB100003' },
      ],
      contactEmail: 'traveller@example.com',
    });
  });

  it('keys a traveller field the way the server does, and ids it without brackets', () => {
    expect(travellerKey(1, 'documentNumber')).toBe('travellers[1].documentNumber');
    expect(travellerControlId(1, 'documentNumber')).toBe('travellers-1-documentNumber');
  });

  it('treats a name of spaces as missing', () => {
    expect(notBlank(new FormControl('   '))).toEqual({ required: true });
    expect(notBlank(new FormControl(''))).toEqual({ required: true });
    expect(notBlank(new FormControl(' Passenger One '))).toBeNull();
  });

  it('counts a name without its surrounding spaces', () => {
    const limit = maxTrimmedLength(100);

    expect(limit(new FormControl(`  ${'A'.repeat(100)}  `))).toBeNull();
    expect(limit(new FormControl('A'.repeat(101)))).toEqual({ maxTrimmedLength: { max: 100 } });
  });

  it.each(['traveller@example.com', ' traveller@example.com '])('accepts the email %j', (email) => {
    expect(emailAddress(new FormControl(email))).toBeNull();
  });

  it.each([
    'traveller@example',
    'traveller one@example.com',
    'traveller.example.com',
    '@example.com',
  ])('rejects the email %j', (email) => {
    expect(emailAddress(new FormControl(email))).toEqual({ emailAddress: true });
  });
});
