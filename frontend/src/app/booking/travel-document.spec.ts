import { FormControl } from '@angular/forms';

import { TravelDocumentType } from '../api/flight-search.model';
import {
  documentHint,
  documentLabel,
  documentNumberValidator,
  documentRule,
  isValidDocumentNumber,
  normaliseDocumentNumber,
} from './travel-document';

// The same cases as TravelDocumentTests on the server, so the two copies of
// the rule cannot drift apart unnoticed.
describe('travel documents', () => {
  describe('passport numbers', () => {
    it.each(['AB123456', 'ab123456', 'A12345', 'ABC123456', 'ABCDEF', ' ab-123.456 '])(
      'accepts %j',
      (number) => {
        expect(isValidDocumentNumber('Passport', number)).toBe(true);
      },
    );

    it.each([
      'A1234',
      'ABCD123456',
      '12345678',
      'AB12345/',
      'ÁB123456',
      'AB_12345',
      'AB\t123456',
      '',
      '   ',
      '.-.',
    ])('rejects %j', (number) => {
      expect(isValidDocumentNumber('Passport', number)).toBe(false);
    });
  });

  describe('national ID numbers', () => {
    it.each(['1234567', '12345678', '12.345.678', '12 345 678', '12-345-678'])(
      'accepts %j',
      (number) => {
        expect(isValidDocumentNumber('NationalId', number)).toBe(true);
      },
    );

    it.each(['123456', '123456789', '1234567A', 'AB123456', '12,345,678', ''])(
      'rejects %j',
      (number) => {
        expect(isValidDocumentNumber('NationalId', number)).toBe(false);
      },
    );
  });

  it.each([
    'AB123456',
    '12345678',
    '1234567',
    'A12345',
    'ABCDEF',
    '12.345.678',
    '123456789',
    '1234567A',
  ])('never accepts %j as both documents', (number) => {
    expect(
      isValidDocumentNumber('Passport', number) && isValidDocumentNumber('NationalId', number),
    ).toBe(false);
  });

  it('normalises a number the way the server stores it', () => {
    expect(normaliseDocumentNumber(' ab-123.456 ')).toBe('AB123456');
    expect(normaliseDocumentNumber('12.345.678')).toBe('12345678');
  });

  it('labels the field by the document the route requires', () => {
    expect(documentLabel('Passport')).toBe('Passport Number');
    expect(documentLabel('NationalId')).toBe('National ID');
  });

  it('describes each format in words built from the same limits', () => {
    expect(documentHint('Passport')).toBe('6 to 9 letters or digits, as printed in the passport.');
    expect(documentHint('NationalId')).toBe('7 or 8 digits. Dots and spaces are fine.');
    expect(documentRule('Passport')).toBe(
      'A passport number has 6 to 9 letters or digits, with at least one letter.',
    );
    expect(documentRule('NationalId')).toBe('A national ID number has 7 or 8 digits.');
  });

  describe('documentNumberValidator', () => {
    it('follows the document type it is given, on every check', () => {
      let type: TravelDocumentType = 'Passport';
      const control = new FormControl('12345678', {
        nonNullable: true,
        validators: documentNumberValidator(() => type),
      });

      expect(control.hasError('documentNumber')).toBe(true);

      type = 'NationalId';
      control.updateValueAndValidity();
      expect(control.valid).toBe(true);

      control.setValue('AB123456');
      expect(control.hasError('documentNumber')).toBe(true);
    });

    it('leaves an empty value to the required check', () => {
      const control = new FormControl('', {
        nonNullable: true,
        validators: documentNumberValidator(() => 'Passport'),
      });

      expect(control.valid).toBe(true);
    });
  });
});
