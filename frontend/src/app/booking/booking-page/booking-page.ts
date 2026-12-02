import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Params, Router, RouterLink } from '@angular/router';
import {
  Observable,
  Subject,
  catchError,
  exhaustMap,
  map,
  merge,
  of,
  startWith,
  switchMap,
  tap,
} from 'rxjs';

import {
  BookingRequest,
  OFFER_UNAVAILABLE_PROBLEM,
  PRICE_CHANGED_PROBLEM,
} from '../../api/booking.model';
import { BookingsApi } from '../../api/bookings-api';
import { FlightOfferResponse, FlightSearchRequest } from '../../api/flight-search.model';
import { FlightsApi } from '../../api/flights-api';
import { ValidationProblem, isProblemOfType, isValidationProblem } from '../../api/problem.model';
import { Clock } from '../../core/clock';
import { isSearchable, toQueryParams } from '../../search/search-criteria';
import { BookingForm } from '../booking-form/booking-form';
import { BookingDetails, toBookingRequest, travellerKey } from '../booking-request';
import { BookingUrl, fromBookingQueryParams } from '../booking-url';
import { FlightSummary } from '../flight-summary/flight-summary';

type OfferState =
  | { readonly kind: 'loading' }
  | {
      readonly kind: 'found';
      readonly search: FlightSearchRequest;
      readonly offer: FlightOfferResponse;
    }
  | { readonly kind: 'incomplete' }
  | { readonly kind: 'gone'; readonly search: FlightSearchRequest }
  | { readonly kind: 'failed' };

type SubmitState =
  | { readonly kind: 'editing' }
  | { readonly kind: 'submitting' }
  | { readonly kind: 'invalid'; readonly problem: ValidationProblem }
  | { readonly kind: 'unavailable' }
  | { readonly kind: 'priceChanged'; readonly detail: string }
  | { readonly kind: 'failed' };

const LOADING: OfferState = { kind: 'loading' };
const EDITING: SubmitState = { kind: 'editing' };
const SUBMITTING: SubmitState = { kind: 'submitting' };
const NO_ERRORS: ValidationProblem['errors'] = {};

/**
 * The booking screen. The URL names the search and the offer within it; the
 * page runs that search again to show the offer, so a reload works and the
 * price shown is the server's latest. Confirming posts the booking once, and a
 * booking made lands on its confirmation page.
 */
@Component({
  selector: 'app-booking-page',
  imports: [RouterLink, FlightSummary, BookingForm],
  templateUrl: './booking-page.html',
  styleUrl: './booking-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly flightsApi = inject(FlightsApi);
  private readonly bookingsApi = inject(BookingsApi);
  private readonly clock = inject(Clock);

  /** Asks for the offer again: after a failure, or to see a changed price. */
  private readonly offerReloads = new Subject<void>();

  /** Every confirmation the traveller asks for. */
  private readonly submissions = new Subject<BookingRequest>();

  private readonly urlBookings = this.route.queryParams.pipe(map(fromBookingQueryParams));

  /** What the URL names, as far as it could be read. */
  private readonly urlBooking = toSignal(this.urlBookings, { requireSync: true });

  protected readonly offer = toSignal(
    merge(this.urlBookings, this.offerReloads.pipe(map(() => this.urlBooking()))).pipe(
      switchMap((booking) => this.findOffer(booking)),
    ),
    { initialValue: LOADING },
  );

  /**
   * exhaustMap ignores a confirmation while one is on its way, so a double
   * click books once. A booking made navigates away; anything else comes back
   * here as a state.
   */
  protected readonly submission = toSignal(
    merge(
      this.submissions.pipe(exhaustMap((request) => this.book(request))),
      this.offerReloads.pipe(map(() => EDITING)),
    ),
    { initialValue: EDITING },
  );

  protected readonly submitting = computed(() => this.submission().kind === 'submitting');

  /** The server's validation errors on the form's own fields, for the form to show. */
  protected readonly formErrors = computed(() => {
    const submission = this.submission();
    return submission.kind === 'invalid' ? submission.problem.errors : NO_ERRORS;
  });

  /**
   * The server's validation errors on anything the form does not show, such as
   * the search: they can only be fixed by searching again.
   */
  protected readonly otherErrors = computed(() => {
    const offer = this.offer();
    const errors = this.formErrors();
    if (offer.kind !== 'found') {
      return [];
    }
    const fieldKeys = new Set(formFieldKeys(offer.offer.price.passengers));
    return Object.entries(errors)
      .filter(([key]) => !fieldKeys.has(key))
      .flatMap(([, messages]) => messages);
  });

  /** A short sentence for screen readers, announced when the screen changes. */
  protected readonly announcement = computed(() => {
    const offer = this.offer();
    const submission = this.submission();
    switch (offer.kind) {
      case 'loading':
        return 'Finding your flight…';
      case 'incomplete':
      case 'gone':
        return 'This flight cannot be booked.';
      case 'failed':
        return 'The flight could not be loaded. Try again.';
      case 'found':
        break;
    }
    switch (submission.kind) {
      case 'editing':
        return `${offer.offer.provider} ${offer.offer.flightNumber} found. Enter the passenger details.`;
      case 'submitting':
        return 'Confirming your booking…';
      case 'invalid':
        return 'The booking could not be made. Check the fields marked with an error.';
      case 'unavailable':
        return 'This flight is no longer available. Nothing was booked.';
      case 'priceChanged':
        return 'The price has changed. Nothing was booked.';
      case 'failed':
        return 'The booking could not be completed. Try again.';
    }
  });

  /** The search page's query parameters, to go back to the results. */
  protected resultsParams(search: FlightSearchRequest): Params {
    return toQueryParams(search);
  }

  protected confirm(
    search: FlightSearchRequest,
    offer: FlightOfferResponse,
    details: BookingDetails,
  ): void {
    this.submissions.next(toBookingRequest(search, offer, details));
  }

  protected reloadOffer(): void {
    this.offerReloads.next();
  }

  private findOffer(booking: BookingUrl): Observable<OfferState> {
    const { search, offerId } = booking;
    if (!offerId || !isSearchable(search, this.clock.today())) {
      return of<OfferState>({ kind: 'incomplete' });
    }
    return this.flightsApi.search(search).pipe(
      map((response): OfferState => {
        // Found by its id alone: no airline or flight number is compared.
        const offer = response.offers.find((candidate) => candidate.id === offerId);
        return offer ? { kind: 'found', search, offer } : { kind: 'gone', search };
      }),
      catchError(() => of<OfferState>({ kind: 'failed' })),
      startWith(LOADING),
    );
  }

  private book(request: BookingRequest): Observable<SubmitState> {
    return this.bookingsApi.create(request).pipe(
      tap((booking) => {
        // The confirmation replaces this page in the history, so going back
        // does not offer to book the same flight again.
        void this.router.navigate(['/bookings', booking.reference], { replaceUrl: true });
      }),
      map(() => SUBMITTING),
      catchError((error: unknown) => of(submissionFailure(error))),
      startWith(SUBMITTING),
    );
  }
}

/** The keys of the server errors the form shows under its own fields. */
function formFieldKeys(passengers: number): string[] {
  return [
    ...Array.from({ length: passengers }, (_, index) => [
      travellerKey(index, 'fullName'),
      travellerKey(index, 'documentNumber'),
    ]).flat(),
    'contactEmail',
  ];
}

/** What a failed confirmation means for the traveller. */
function submissionFailure(error: unknown): SubmitState {
  if (!(error instanceof HttpErrorResponse)) {
    return { kind: 'failed' };
  }
  if (error.status === 400 && isValidationProblem(error.error)) {
    return { kind: 'invalid', problem: error.error };
  }
  if (error.status === 409 && isProblemOfType(error.error, OFFER_UNAVAILABLE_PROBLEM)) {
    return { kind: 'unavailable' };
  }
  if (error.status === 409 && isProblemOfType(error.error, PRICE_CHANGED_PROBLEM)) {
    return { kind: 'priceChanged', detail: error.error.detail ?? 'The price has changed.' };
  }
  return { kind: 'failed' };
}
