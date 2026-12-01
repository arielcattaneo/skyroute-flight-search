import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { catchError, map, of } from 'rxjs';

import { StatusResponse, StatusService } from './api/status.service';

type BackendState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'connected'; readonly status: StatusResponse }
  | { readonly kind: 'unreachable' };

const LOADING: BackendState = { kind: 'loading' };

@Component({
  selector: 'app-root',
  imports: [DatePipe, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  private readonly statusService = inject(StatusService);

  protected readonly backend = toSignal(
    this.statusService.getStatus().pipe(
      map((status): BackendState => ({ kind: 'connected', status })),
      catchError(() => of<BackendState>({ kind: 'unreachable' })),
    ),
    { initialValue: LOADING },
  );
}
