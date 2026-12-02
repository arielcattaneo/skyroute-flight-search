import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { BookingRequest, BookingResponse } from './booking.model';

/** Client for `POST /api/bookings` and `GET /api/bookings/{reference}`. */
@Injectable({
  providedIn: 'root',
})
export class BookingsApi {
  private readonly http = inject(HttpClient);

  /**
   * Books an offer. Answers 201 with the booking; 400 with a
   * `ValidationProblem` keyed by the JSON path of each field; 409 with a
   * problem whose `type` says whether the offer is gone or its price changed.
   */
  create(request: BookingRequest): Observable<BookingResponse> {
    return this.http.post<BookingResponse>('/api/bookings', request);
  }

  /** Reads a booking by its reference. Answers 404 when no booking has it. */
  get(reference: string): Observable<BookingResponse> {
    return this.http.get<BookingResponse>(`/api/bookings/${encodeURIComponent(reference)}`);
  }
}
