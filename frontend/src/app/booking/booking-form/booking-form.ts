import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  untracked,
} from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
} from '@angular/forms';

import { TravelDocumentType } from '../../api/flight-search.model';
import {
  BookingDetails,
  MAX_FULL_NAME_LENGTH,
  TravellerField,
  emailAddress,
  maxTrimmedLength,
  notBlank,
  travellerControlId,
  travellerKey,
} from '../booking-request';
import {
  documentHint,
  documentLabel,
  documentNumberValidator,
  documentRule,
} from '../travel-document';

type TravellerGroup = FormGroup<{
  fullName: FormControl<string>;
  documentNumber: FormControl<string>;
}>;

const CONTACT_EMAIL = 'contactEmail';

const MISSING_DOCUMENT: Readonly<Record<TravelDocumentType, string>> = {
  Passport: 'Enter the passport number.',
  NationalId: 'Enter the national ID number.',
};

/**
 * The passenger form: a full name and a document number for each passenger,
 * and one email to reach them. The document field is labelled and checked by
 * the document the route requires, which the page passes in as it came from
 * the server. The server stays the authority: its validation errors arrive
 * through `serverErrors`, keyed by the JSON path of each field.
 */
@Component({
  selector: 'app-booking-form',
  imports: [ReactiveFormsModule],
  templateUrl: './booking-form.html',
  styleUrl: './booking-form.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingForm {
  /** How many passengers the offer is priced for: one block of fields each. */
  readonly passengers = input.required<number>();

  /** The document the route requires, as the server decided it. */
  readonly requiredDocument = input.required<TravelDocumentType>();

  /** Validation errors from the server, keyed by the JSON path of each field. */
  readonly serverErrors = input<Readonly<Record<string, readonly string[]>>>({});

  /** Whether the booking is being confirmed. */
  readonly submitting = input(false);

  /** Details that pass every check the client mirrors. */
  readonly bookingRequested = output<BookingDetails>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly form = this.formBuilder.group({
    travellers: this.formBuilder.array<TravellerGroup>([]),
    contactEmail: ['', [notBlank, emailAddress]],
  });

  protected readonly travellers = this.form.controls.travellers;

  protected readonly documentLabel = computed(() => documentLabel(this.requiredDocument()));
  protected readonly documentHint = computed(() => documentHint(this.requiredDocument()));
  protected readonly controlId = travellerControlId;

  constructor() {
    // The form is an imperative API, so an effect keeps it in step with the
    // inputs: one block per passenger, and the document numbers checked again
    // when the required document changes.
    effect(() => {
      const count = this.passengers();
      this.requiredDocument();
      untracked(() => {
        while (this.travellers.length < count) {
          this.travellers.push(this.traveller());
        }
        while (this.travellers.length > count) {
          this.travellers.removeAt(this.travellers.length - 1);
        }
        for (const group of this.travellers.controls) {
          group.controls.documentNumber.updateValueAndValidity();
        }
      });
    });

    // New server errors are shown, even on fields already typed in, until the
    // traveller changes the field they are about; the first one takes focus.
    effect(() => {
      const errors = this.serverErrors();
      untracked(() => {
        if (Object.keys(errors).length > 0) {
          this.form.markAsPristine();
          afterNextRender(() => this.focusFirstError(), { injector: this.injector });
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
    this.bookingRequested.emit(this.form.getRawValue());
  }

  /** The message under a traveller's field, or null. */
  protected travellerError(index: number, field: TravellerField): string | null {
    return this.message(
      this.travellers.at(index).controls[field],
      travellerKey(index, field),
      (control) => this.travellerMessage(field, control),
    );
  }

  /** The message under the email field, or null. */
  protected emailError(): string | null {
    return this.message(this.form.controls.contactEmail, CONTACT_EMAIL, (control) =>
      control.hasError('required')
        ? 'Enter an email address to reach you about the booking.'
        : 'Enter an email address such as name@example.com.',
    );
  }

  /**
   * A client-side problem wins over a server one, and a server message
   * disappears once the traveller changes the field it is about.
   */
  private message(
    control: AbstractControl,
    key: string,
    clientMessage: (control: AbstractControl) => string,
  ): string | null {
    if (control.invalid && control.touched) {
      return clientMessage(control);
    }
    return control.dirty ? null : (this.serverErrors()[key]?.[0] ?? null);
  }

  private travellerMessage(field: TravellerField, control: AbstractControl): string {
    if (field === 'fullName') {
      return control.hasError('required')
        ? 'Enter the full name, as it appears on the document.'
        : `A full name has at most ${MAX_FULL_NAME_LENGTH} characters.`;
    }
    return control.hasError('required')
      ? MISSING_DOCUMENT[this.requiredDocument()]
      : documentRule(this.requiredDocument());
  }

  private focusFirstError(): void {
    const fields: { id: string; error: string | null }[] = [
      ...this.travellers.controls.flatMap((_, index) =>
        (['fullName', 'documentNumber'] as const).map((field) => ({
          id: travellerControlId(index, field),
          error: this.travellerError(index, field),
        })),
      ),
      { id: CONTACT_EMAIL, error: this.emailError() },
    ];
    const first = fields.find((field) => field.error !== null);
    if (first) {
      this.host.nativeElement.querySelector<HTMLElement>(`#${first.id}`)?.focus();
    }
  }

  private traveller(): TravellerGroup {
    return this.formBuilder.group({
      fullName: ['', [notBlank, maxTrimmedLength(MAX_FULL_NAME_LENGTH)]],
      documentNumber: ['', [notBlank, documentNumberValidator(() => this.requiredDocument())]],
    });
  }
}
