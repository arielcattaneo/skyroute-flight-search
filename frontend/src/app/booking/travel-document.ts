import { ValidatorFn } from '@angular/forms';

import { TravelDocumentType } from '../api/flight-search.model';

/*
 * The document formats, mirrored from SkyRoute.Domain.Travellers.TravelDocument.
 * The server enforces them against the route; here they only label the field
 * and give instant feedback. Which document a route needs is never decided
 * here: it arrives with each offer, as `requiredDocument`.
 */

/** Fewest characters in a passport number. */
export const PASSPORT_MIN_LENGTH = 6;

/** Most characters in a passport number. */
export const PASSPORT_MAX_LENGTH = 9;

/** Fewest digits in a national ID number. */
export const NATIONAL_ID_MIN_LENGTH = 7;

/** Most digits in a national ID number. */
export const NATIONAL_ID_MAX_LENGTH = 8;

/** The separators people type, which the server removes before checking. */
const SEPARATORS = /[ .-]/g;
const LETTERS_AND_DIGITS = /^[A-Za-z0-9]+$/;
const A_LETTER = /[A-Za-z]/;
const DIGITS = /^[0-9]+$/;

const LABELS: Readonly<Record<TravelDocumentType, string>> = {
  Passport: 'Passport Number',
  NationalId: 'National ID',
};

const HINTS: Readonly<Record<TravelDocumentType, string>> = {
  Passport: `${PASSPORT_MIN_LENGTH} to ${PASSPORT_MAX_LENGTH} letters or digits, as printed in the passport.`,
  NationalId: `${NATIONAL_ID_MIN_LENGTH} or ${NATIONAL_ID_MAX_LENGTH} digits. Dots and spaces are fine.`,
};

const RULES: Readonly<Record<TravelDocumentType, string>> = {
  Passport: `A passport number has ${PASSPORT_MIN_LENGTH} to ${PASSPORT_MAX_LENGTH} letters or digits, with at least one letter.`,
  NationalId: `A national ID number has ${NATIONAL_ID_MIN_LENGTH} or ${NATIONAL_ID_MAX_LENGTH} digits.`,
};

/** The label of the document field: "Passport Number" or "National ID". */
export function documentLabel(type: TravelDocumentType): string {
  return LABELS[type];
}

/** A short line under the field saying what to type. */
export function documentHint(type: TravelDocumentType): string {
  return HINTS[type];
}

/** The rule a number breaks, as the message under the field. */
export function documentRule(type: TravelDocumentType): string {
  return RULES[type];
}

/** The number as the server stores it: no spaces, dots or hyphens, letters in upper case. */
export function normaliseDocumentNumber(value: string): string {
  return value.replace(SEPARATORS, '').toUpperCase();
}

/** Whether a number, without its separators, fits the document type. */
export function isValidDocumentNumber(type: TravelDocumentType, value: string): boolean {
  const number = value.replace(SEPARATORS, '');
  switch (type) {
    case 'Passport':
      return (
        number.length >= PASSPORT_MIN_LENGTH &&
        number.length <= PASSPORT_MAX_LENGTH &&
        LETTERS_AND_DIGITS.test(number) &&
        A_LETTER.test(number)
      );
    case 'NationalId':
      return (
        number.length >= NATIONAL_ID_MIN_LENGTH &&
        number.length <= NATIONAL_ID_MAX_LENGTH &&
        DIGITS.test(number)
      );
  }
}

/**
 * Checks a document number against the type the route requires now. The type
 * is read on every check, so the same control follows the route. An empty
 * value is left to the required check.
 */
export function documentNumberValidator(type: () => TravelDocumentType): ValidatorFn {
  return (control) => {
    const value = control.value as string;
    if (!value || isValidDocumentNumber(type(), value)) {
      return null;
    }
    return { documentNumber: true };
  };
}
