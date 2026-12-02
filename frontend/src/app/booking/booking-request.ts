import { ValidatorFn } from '@angular/forms';

import { BookingRequest } from '../api/booking.model';
import { FlightOfferResponse, FlightSearchRequest } from '../api/flight-search.model';

/*
 * The rules of a booking request, mirrored from SkyRoute.Api.Contracts.BookingRequest
 * and SkyRoute.Domain.Travellers.Traveller. The server enforces them; here
 * they drive the form and its messages.
 */

/** Longest full name accepted, once trimmed. */
export const MAX_FULL_NAME_LENGTH = 100;

/**
 * The shape of an email address the server accepts: something, an @,
 * something, a dot, something, and no spaces. No `g` flag, so `test` keeps no
 * state between calls.
 */
export const EMAIL_PATTERN = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

/** The fields of one traveller, named as in the request body. */
export type TravellerField = 'fullName' | 'documentNumber';

/** What the traveller typed into the form. */
export interface BookingDetails {
  readonly travellers: readonly { readonly fullName: string; readonly documentNumber: string }[];
  readonly contactEmail: string;
}

/** The key the server uses for a traveller's field in a 400: `travellers[1].documentNumber`. */
export function travellerKey(index: number, field: TravellerField): string {
  return `travellers[${index}].${field}`;
}

/** The id of a traveller's input in the page, without the brackets an id cannot hold. */
export function travellerControlId(index: number, field: TravellerField): string {
  return `travellers-${index}-${field}`;
}

/**
 * The request for the offer the traveller chose. The total sent is the one
 * the page shows as the headline, the total for every passenger, so the server
 * books nothing if the price has moved.
 */
export function toBookingRequest(
  search: FlightSearchRequest,
  offer: FlightOfferResponse,
  details: BookingDetails,
): BookingRequest {
  return {
    search,
    offerId: offer.id,
    expectedTotal: offer.price.total,
    travellers: details.travellers.map(({ fullName, documentNumber }) => ({
      fullName,
      documentNumber,
    })),
    contactEmail: details.contactEmail.trim(),
  };
}

/** Required, and more than spaces: `Validators.required` lets "   " through. */
export const notBlank: ValidatorFn = (control) =>
  typeof control.value === 'string' && control.value.trim().length > 0 ? null : { required: true };

/** At most `max` characters once the surrounding spaces are gone, as the server counts. */
export function maxTrimmedLength(max: number): ValidatorFn {
  return (control) =>
    typeof control.value === 'string' && control.value.trim().length > max
      ? { maxTrimmedLength: { max } }
      : null;
}

/** An email address in the shape the server accepts, ignoring surrounding spaces. */
export const emailAddress: ValidatorFn = (control) => {
  const value = typeof control.value === 'string' ? control.value.trim() : '';
  return !value || EMAIL_PATTERN.test(value) ? null : { emailAddress: true };
};
