import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Mirrors `SkyRoute.Api.Contracts.StatusResponse`. */
export interface StatusResponse {
  service: string;
  environment: string;
  /** ISO 8601 instant, in UTC. */
  serverTime: string;
}

@Injectable({ providedIn: 'root' })
export class StatusService {
  private readonly http = inject(HttpClient);

  /**
   * Relative URL on purpose: the frontend never knows where the backend lives.
   * In development the dev-server proxy (proxy.conf.json) forwards /api to it.
   */
  getStatus(): Observable<StatusResponse> {
    return this.http.get<StatusResponse>('/api/status');
  }
}
