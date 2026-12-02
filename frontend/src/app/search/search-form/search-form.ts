import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  untracked,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';

import { AirportResponse } from '../../api/airport.model';
import { CABIN_CLASSES, CabinClass, FlightSearchRequest } from '../../api/flight-search.model';
import { Clock } from '../../core/clock';
import { CabinLabelPipe } from '../../shared/flight-format';
import {
  MAX_DAYS_AHEAD,
  MAX_PASSENGERS,
  MIN_PASSENGERS,
  PartialSearch,
  departureDateProblem,
  lastSearchableDate,
} from '../search-criteria';

type FieldName = keyof FlightSearchRequest;

/** The fields in the order they appear, which is the order focus moves to the first error. */
const FIELDS: readonly FieldName[] = [
  'origin',
  'destination',
  'departureDate',
  'passengers',
  'cabinClass',
];

const DEFAULTS: FlightSearchRequest = {
  origin: '',
  destination: '',
  departureDate: '',
  passengers: MIN_PASSENGERS,
  cabinClass: 'Economy',
};

/** The airports of one country, for an `<optgroup>`. */
interface CountryAirports {
  readonly country: string;
  readonly airports: readonly AirportResponse[];
}

/**
 * The search form. It mirrors the server's rules to give instant feedback,
 * but the server stays the authority: its validation errors arrive through
 * `serverErrors`, keyed by the same names as the form controls.
 */
@Component({
  selector: 'app-search-form',
  imports: [ReactiveFormsModule, CabinLabelPipe],
  templateUrl: './search-form.html',
  styleUrl: './search-form.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchForm {
  /** Airports to choose from. */
  readonly airports = input.required<readonly AirportResponse[]>();

  /** The search in the URL, as far as it could be read. The form shows it. */
  readonly search = input<PartialSearch>({});

  /** Validation errors from the server, keyed by query parameter name. */
  readonly serverErrors = input<Readonly<Record<string, readonly string[]>>>({});

  /** Whether a search is running. */
  readonly searching = input(false);

  /** A valid search the traveller asked for. */
  readonly searchRequested = output<FlightSearchRequest>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly clock = inject(Clock);

  protected readonly cabinClasses = CABIN_CLASSES;
  protected readonly passengerCounts = Array.from(
    { length: MAX_PASSENGERS - MIN_PASSENGERS + 1 },
    (_, index) => MIN_PASSENGERS + index,
  );
  protected readonly minDate = this.clock.today();
  protected readonly maxDate = lastSearchableDate(this.minDate);

  protected readonly form = inject(NonNullableFormBuilder).group({
    origin: [DEFAULTS.origin, Validators.required],
    destination: [DEFAULTS.destination, Validators.required],
    departureDate: [DEFAULTS.departureDate, [Validators.required, this.searchableDate()]],
    passengers: [DEFAULTS.passengers, Validators.required],
    cabinClass: [DEFAULTS.cabinClass as CabinClass, Validators.required],
  });

  private readonly origin = toSignal(this.form.controls.origin.valueChanges, {
    initialValue: DEFAULTS.origin,
  });
  private readonly destination = toSignal(this.form.controls.destination.valueChanges, {
    initialValue: DEFAULTS.destination,
  });

  /*
   * Each list leaves out the airport chosen in the other, so the same airport
   * cannot be picked at both ends and there is no error to show for it. The
   * server still rejects such a search.
   */
  protected readonly originCountries = computed(() =>
    groupByCountry(this.airports().filter((airport) => airport.code !== this.destination())),
  );
  protected readonly destinationCountries = computed(() =>
    groupByCountry(this.airports().filter((airport) => airport.code !== this.origin())),
  );

  constructor() {
    // The one effect in the form: it copies the search from the URL into the
    // reactive form, which is an imperative API. Nothing else is synced here.
    effect(() => {
      const search = withDifferentAirports(this.search());
      untracked(() => {
        this.form.reset({ ...DEFAULTS, ...search });
        // A search that came in the URL but cannot run shows why straight away.
        if (Object.keys(search).length > 0 && this.form.invalid) {
          this.form.markAllAsTouched();
        }
      });
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.focusFirstError();
      return;
    }
    this.searchRequested.emit(this.form.getRawValue());
  }

  /**
   * The message to show under a field, or null. A client-side problem wins
   * over a server one, and a server message disappears once the traveller
   * changes the field it is about.
   */
  protected error(field: FieldName): string | null {
    const control = this.form.controls[field];

    if (control.invalid && control.touched) {
      return this.clientMessage(field, control);
    }
    return control.dirty ? null : (this.serverErrors()[field]?.[0] ?? null);
  }

  private clientMessage(field: FieldName, control: AbstractControl): string {
    if (control.hasError('required')) {
      return REQUIRED_MESSAGES[field];
    }
    if (control.hasError('past')) {
      return 'The departure date is in the past.';
    }
    if (control.hasError('tooFar')) {
      return `Flights can be searched up to ${MAX_DAYS_AHEAD} days ahead, until ${this.maxDate}.`;
    }
    return 'This value is not valid.';
  }

  private focusFirstError(): void {
    const field = FIELDS.find((name) => this.error(name) !== null);
    if (field) {
      this.host.nativeElement.querySelector<HTMLElement>(`#${field}`)?.focus();
    }
  }

  /** The departure date must be between today and the last searchable date. */
  private searchableDate(): ValidatorFn {
    return (control) => {
      const date = control.value as string;
      if (!date) {
        return null;
      }
      const problem = departureDateProblem(date, this.clock.today());
      return problem ? { [problem]: true } : null;
    };
  }
}

const REQUIRED_MESSAGES: Readonly<Record<FieldName, string>> = {
  origin: 'Choose where you fly from.',
  destination: 'Choose where you fly to.',
  departureDate: 'Choose a departure date.',
  passengers: 'Choose how many passengers travel.',
  cabinClass: 'Choose a cabin class.',
};

/**
 * A URL edited by hand can name the same airport at both ends, which the lists
 * cannot show. The origin is kept and the destination is left to choose.
 */
function withDifferentAirports(search: PartialSearch): PartialSearch {
  if (search.destination === undefined || search.destination !== search.origin) {
    return search;
  }
  const { destination: _, ...withoutDestination } = search;
  return withoutDestination;
}

/** Groups airports by country, keeping the order in which the countries first appear. */
function groupByCountry(airports: readonly AirportResponse[]): CountryAirports[] {
  const byCountry = new Map<string, AirportResponse[]>();
  for (const airport of airports) {
    const group = byCountry.get(airport.countryName) ?? [];
    group.push(airport);
    byCountry.set(airport.countryName, group);
  }
  return [...byCountry].map(([country, list]) => ({ country, airports: list }));
}
