import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { AirportResponse } from './airport.model';

/** Client for `GET /api/airports`. */
@Injectable({
  providedIn: 'root',
})
export class AirportsApi {
  private readonly http = inject(HttpClient);

  /**
   * Every airport that can be used as origin or destination. Relative URL on
   * purpose: in development the dev-server proxy forwards /api to the backend.
   */
  getAll(): Observable<readonly AirportResponse[]> {
    return this.http.get<readonly AirportResponse[]>('/api/airports');
  }
}
