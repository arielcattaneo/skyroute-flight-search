import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, Subject, catchError, map, merge, of, startWith, switchMap } from 'rxjs';

import { AirportResponse } from '../../api/airport.model';
import { AirportsApi } from '../../api/airports-api';
import {
  FlightSearchRequest,
  FlightSearchResponse,
  ValidationProblem,
} from '../../api/flight-search.model';
import { FlightsApi } from '../../api/flights-api';
import { Clock } from '../../core/clock';
import { FlightResults } from '../flight-results/flight-results';
import { DEFAULT_SORT_ORDER, SortOrder } from '../flight-sort';
import { SearchForm } from '../search-form/search-form';
import {
  PartialSearch,
  fromQueryParams,
  isSameSearch,
  isSearchable,
  toQueryParams,
} from '../search-criteria';

type AirportsState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'loaded'; readonly airports: readonly AirportResponse[] }
  | { readonly kind: 'unreachable' };

type SearchState =
  | { readonly kind: 'idle' }
  | { readonly kind: 'loading'; readonly request: FlightSearchRequest }
  | {
      readonly kind: 'loaded';
      readonly request: FlightSearchRequest;
      readonly response: FlightSearchResponse;
    }
  | {
      readonly kind: 'invalid';
      readonly request: FlightSearchRequest;
      readonly problem: ValidationProblem;
    }
  | { readonly kind: 'failed'; readonly request: FlightSearchRequest };

const IDLE: SearchState = { kind: 'idle' };
const NO_ERRORS: ValidationProblem['errors'] = {};

/**
 * The search screen. The URL is the source of the submitted search: the form
 * navigates, and every search runs from the query parameters, so reloading
 * the page or coming back to it repeats the search.
 */
@Component({
  selector: 'app-search-page',
  imports: [SearchForm, FlightResults],
  templateUrl: './search-page.html',
  styleUrl: './search-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly airportsApi = inject(AirportsApi);
  private readonly flightsApi = inject(FlightsApi);
  private readonly clock = inject(Clock);

  /** Asks for the current search to run again, when the URL already holds it. */
  private readonly retries = new Subject<void>();

  private readonly urlSearches = this.route.queryParams.pipe(map(fromQueryParams));

  /** The search in the URL, as far as it could be read. */
  protected readonly urlSearch = toSignal(this.urlSearches, { requireSync: true });

  protected readonly airports = toSignal(
    this.airportsApi.getAll().pipe(
      map((airports): AirportsState => ({ kind: 'loaded', airports })),
      catchError(() => of<AirportsState>({ kind: 'unreachable' })),
    ),
    { initialValue: { kind: 'loading' } as AirportsState },
  );

  /**
   * Every change of the URL, or a retry, runs the search it describes.
   * switchMap drops the previous search: unsubscribing aborts its request,
   * which also cancels the search on the server.
   */
  protected readonly state = toSignal(
    merge(this.urlSearches, this.retries.pipe(map(() => this.urlSearch()))).pipe(
      switchMap((search) => this.run(search)),
    ),
    { initialValue: IDLE },
  );

  /**
   * How the results are ordered. It lives here, not in the results, so it
   * survives a new search; and not in the URL, so changing it runs no search
   * (docs/architecture.md, section 6).
   */
  protected readonly sortOrder = signal<SortOrder>(DEFAULT_SORT_ORDER);

  protected readonly searching = computed(() => this.state().kind === 'loading');

  protected readonly serverErrors = computed(() => {
    const state = this.state();
    return state.kind === 'invalid' ? state.problem.errors : NO_ERRORS;
  });

  /** A short sentence for screen readers, announced when the search state changes. */
  protected readonly announcement = computed(() => {
    const state = this.state();
    switch (state.kind) {
      case 'idle':
        return '';
      case 'loading':
        return 'Searching flights…';
      case 'loaded': {
        const count = state.response.offers.length;
        return count === 0
          ? 'No flights found.'
          : `${count} ${count === 1 ? 'flight' : 'flights'} found.`;
      }
      case 'invalid':
        return 'The search could not run. Check the fields marked with an error.';
      case 'failed':
        return 'The search could not be completed. Try again.';
    }
  });

  /** Runs a search from the form: through the URL, or again if the URL already holds it. */
  protected requestSearch(request: FlightSearchRequest): void {
    const current = this.urlSearch();
    if (isSearchable(current, this.clock.today()) && isSameSearch(current, request)) {
      this.retries.next();
      return;
    }
    void this.router.navigate([], { relativeTo: this.route, queryParams: toQueryParams(request) });
  }

  private run(search: PartialSearch): Observable<SearchState> {
    if (!isSearchable(search, this.clock.today())) {
      return of(IDLE);
    }
    return this.flightsApi.search(search).pipe(
      map((response): SearchState => ({ kind: 'loaded', request: search, response })),
      catchError((error: unknown) => of(failure(search, error))),
      startWith<SearchState>({ kind: 'loading', request: search }),
    );
  }
}

/** A 400 with validation errors goes back to the form; anything else is a failure. */
function failure(request: FlightSearchRequest, error: unknown): SearchState {
  if (
    error instanceof HttpErrorResponse &&
    error.status === 400 &&
    isValidationProblem(error.error)
  ) {
    return { kind: 'invalid', request, problem: error.error };
  }
  return { kind: 'failed', request };
}

function isValidationProblem(body: unknown): body is ValidationProblem {
  return (
    typeof body === 'object' &&
    body !== null &&
    typeof (body as ValidationProblem).errors === 'object'
  );
}
