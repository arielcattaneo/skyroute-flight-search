import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { FlightSearchRequest, FlightSearchResponse } from './flight-search.model';

/** Client for `GET /api/flights/search`. */
@Injectable({
  providedIn: 'root',
})
export class FlightsApi {
  private readonly http = inject(HttpClient);

  /**
   * Searches every airline provider. A valid search answers 200 even when an
   * airline failed; an invalid one answers 400 with a `ValidationProblem`
   * keyed by the same parameter names used here. Unsubscribing aborts the
   * request, which also cancels the search on the server.
   */
  search(request: FlightSearchRequest): Observable<FlightSearchResponse> {
    const params = new HttpParams({
      fromObject: {
        origin: request.origin,
        destination: request.destination,
        departureDate: request.departureDate,
        passengers: request.passengers,
        cabinClass: request.cabinClass,
      },
    });

    return this.http.get<FlightSearchResponse>('/api/flights/search', { params });
  }
}
