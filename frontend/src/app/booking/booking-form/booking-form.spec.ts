import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { TravelDocumentType } from '../../api/flight-search.model';
import { BookingDetails } from '../booking-request';
import { BookingForm } from './booking-form';

describe('BookingForm', () => {
  let fixture: ComponentFixture<BookingForm>;
  let element: HTMLElement;
  let requested: BookingDetails[];

  async function render(passengers: number, document: TravelDocumentType): Promise<void> {
    fixture = TestBed.createComponent(BookingForm);
    fixture.componentRef.setInput('passengers', passengers);
    fixture.componentRef.setInput('requiredDocument', document);
    element = fixture.nativeElement;
    requested = [];
    fixture.componentInstance.bookingRequested.subscribe((details) => requested.push(details));
    await fixture.whenStable();
  }

  function input(id: string): HTMLInputElement {
    return element.querySelector<HTMLInputElement>(`#${id}`)!;
  }

  async function type(id: string, value: string): Promise<void> {
    const control = input(id);
    control.value = value;
    control.dispatchEvent(new Event('input'));
    control.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    element.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();
  }

  function labelOf(id: string): string {
    return element.querySelector(`label[for="${id}"]`)!.textContent!.trim();
  }

  function errorText(id: string): string | null {
    return element.querySelector(`#${id}-error`)?.textContent?.trim() ?? null;
  }

  async function fillValid(numbers: string[]): Promise<void> {
    for (const [index, number] of numbers.entries()) {
      await type(`travellers-${index}-fullName`, `Passenger ${index + 1}`);
      await type(`travellers-${index}-documentNumber`, number);
    }
    await type('contactEmail', 'traveller@example.com');
  }

  it('asks for one name and one document per passenger, and one email', async () => {
    await render(3, 'Passport');

    expect([...element.querySelectorAll('legend')].map((l) => l.textContent!.trim())).toEqual([
      'Passenger 1',
      'Passenger 2',
      'Passenger 3',
    ]);
    expect(element.querySelectorAll('input[type=email]').length).toBe(1);
  });

  it('labels the document field by the document the route requires', async () => {
    await render(1, 'Passport');
    expect(labelOf('travellers-0-documentNumber')).toBe('Passport Number');

    await render(1, 'NationalId');
    expect(labelOf('travellers-0-documentNumber')).toBe('National ID');
  });

  it('changes the label and the rule together when the required document changes', async () => {
    await render(2, 'Passport');
    await type('travellers-0-documentNumber', '12345678');
    await type('travellers-1-documentNumber', 'AB123456');

    expect(errorText('travellers-0-documentNumber')).toBe(
      'A passport number has 6 to 9 letters or digits, with at least one letter.',
    );
    expect(errorText('travellers-1-documentNumber')).toBeNull();

    fixture.componentRef.setInput('requiredDocument', 'NationalId');
    await fixture.whenStable();

    expect(labelOf('travellers-0-documentNumber')).toBe('National ID');
    expect(errorText('travellers-0-documentNumber')).toBeNull();
    expect(errorText('travellers-1-documentNumber')).toBe(
      'A national ID number has 7 or 8 digits.',
    );
  });

  it('accepts a national ID number written with dots', async () => {
    await render(1, 'NationalId');
    await fillValid(['12.345.678']);

    await submit();

    expect(requested).toEqual([
      {
        travellers: [{ fullName: 'Passenger 1', documentNumber: '12.345.678' }],
        contactEmail: 'traveller@example.com',
      },
    ]);
  });

  it('says what each field needs and focuses the first problem, without emitting', async () => {
    await render(2, 'Passport');
    await type('travellers-1-fullName', 'A'.repeat(101));
    await type('contactEmail', 'traveller@example');

    await submit();

    expect(requested).toEqual([]);
    expect(errorText('travellers-0-fullName')).toBe(
      'Enter the full name, as it appears on the document.',
    );
    expect(errorText('travellers-0-documentNumber')).toBe('Enter the passport number.');
    expect(errorText('travellers-1-fullName')).toBe('A full name has at most 100 characters.');
    expect(errorText('contactEmail')).toBe('Enter an email address such as name@example.com.');
    expect(document.activeElement?.id).toBe('travellers-0-fullName');
  });

  it('treats a name of spaces as missing', async () => {
    await render(1, 'Passport');
    await type('travellers-0-fullName', '   ');

    expect(errorText('travellers-0-fullName')).toBe(
      'Enter the full name, as it appears on the document.',
    );
  });

  it('shows a server error under the traveller it names, focuses it, and clears it on edit', async () => {
    await render(3, 'Passport');
    await fillValid(['AB100001', 'AB100002', 'AB100003']);

    fixture.componentRef.setInput('serverErrors', {
      'travellers[1].documentNumber': [
        'This route crosses a border, so it needs a passport number.',
      ],
    });
    await fixture.whenStable();

    const field = input('travellers-1-documentNumber');
    expect(errorText('travellers-1-documentNumber')).toBe(
      'This route crosses a border, so it needs a passport number.',
    );
    expect(field.getAttribute('aria-invalid')).toBe('true');
    expect(field.getAttribute('aria-describedby')).toBe(
      'travellers-1-documentNumber-hint travellers-1-documentNumber-error',
    );
    expect(document.activeElement).toBe(field);
    expect(errorText('travellers-0-documentNumber')).toBeNull();

    await type('travellers-1-documentNumber', 'AB100009');
    expect(errorText('travellers-1-documentNumber')).toBeNull();
  });

  it('follows a change in the number of passengers', async () => {
    await render(3, 'Passport');

    fixture.componentRef.setInput('passengers', 2);
    await fixture.whenStable();

    expect(element.querySelectorAll('fieldset').length).toBe(2);
  });

  it('cannot be sent twice while the booking is being confirmed', async () => {
    await render(1, 'Passport');

    fixture.componentRef.setInput('submitting', true);
    await fixture.whenStable();

    const button = element.querySelector<HTMLButtonElement>('button[type=submit]')!;
    expect(button.disabled).toBe(true);
    expect(button.textContent!.trim()).toBe('Confirming…');
  });

  it(
    'has no accessibility violations, with errors showing',
    async () => {
      await render(2, 'NationalId');
      await submit();

      expect(await axeViolations(element)).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
