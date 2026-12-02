import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable, Subject, catchError, map, of, startWith, switchMap } from 'rxjs';

import { BookingResponse } from '../../api/booking.model';
import { BookingsApi } from '../../api/bookings-api';
import { FlightSummary } from '../flight-summary/flight-summary';
import { documentLabel } from '../travel-document';

type ConfirmationState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'loaded'; readonly booking: BookingResponse }
  | { readonly kind: 'notFound'; readonly reference: string }
  | { readonly kind: 'failed' };

const LOADING: ConfirmationState = { kind: 'loading' };

/**
 * A booking, read from the server by the reference in the URL. The booking
 * page lands here once a booking is made, so a reload reads the booking again
 * and can never book it twice.
 */
@Component({
  selector: 'app-booking-confirmation-page',
  imports: [RouterLink, FlightSummary],
  templateUrl: './booking-confirmation-page.html',
  styleUrl: './booking-confirmation-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingConfirmationPage {
  private readonly route = inject(ActivatedRoute);
  private readonly bookingsApi = inject(BookingsApi);

  /** Asks for the booking again, after a failure. */
  private readonly retries = new Subject<void>();

  protected readonly state = toSignal(
    this.route.paramMap.pipe(
      map((params) => params.get('reference') ?? ''),
      switchMap((reference) =>
        this.retries.pipe(
          startWith(undefined),
          switchMap(() => this.load(reference)),
        ),
      ),
    ),
    { initialValue: LOADING },
  );

  protected readonly documentLabel = documentLabel;

  /** A short sentence for screen readers, announced when the state changes. */
  protected readonly announcement = computed(() => {
    const state = this.state();
    switch (state.kind) {
      case 'loading':
        return 'Loading the booking…';
      case 'loaded':
        return `Booking confirmed. Your reference is ${state.booking.reference}.`;
      case 'notFound':
        return `No booking has the reference ${state.reference}.`;
      case 'failed':
        return 'The booking could not be loaded. Try again.';
    }
  });

  protected retry(): void {
    this.retries.next();
  }

  private load(reference: string): Observable<ConfirmationState> {
    return this.bookingsApi.get(reference).pipe(
      map((booking): ConfirmationState => ({ kind: 'loaded', booking })),
      catchError((error: unknown) =>
        of<ConfirmationState>(
          error instanceof HttpErrorResponse && error.status === 404
            ? { kind: 'notFound', reference }
            : { kind: 'failed' },
        ),
      ),
      startWith(LOADING),
    );
  }
}
