import { Injectable } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { AirportResponse } from '../../api/airport.model';
import { FlightSearchRequest } from '../../api/flight-search.model';
import { Clock } from '../../core/clock';
import { PartialSearch } from '../search-criteria';
import { SearchForm } from './search-form';

const AIRPORTS: AirportResponse[] = [
  {
    code: 'EZE',
    name: 'Ministro Pistarini',
    city: 'Buenos Aires',
    countryCode: 'AR',
    countryName: 'Argentina',
  },
  {
    code: 'USH',
    name: 'Malvinas Argentinas',
    city: 'Ushuaia',
    countryCode: 'AR',
    countryName: 'Argentina',
  },
  {
    code: 'MAD',
    name: 'Adolfo Suárez Madrid-Barajas',
    city: 'Madrid',
    countryCode: 'ES',
    countryName: 'Spain',
  },
];

@Injectable()
class FixedClock extends Clock {
  override today(): string {
    return '2026-12-01';
  }
}

describe('SearchForm', () => {
  let fixture: ComponentFixture<SearchForm>;
  let element: HTMLElement;
  let requested: FlightSearchRequest[];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [{ provide: Clock, useClass: FixedClock }],
    });
    fixture = TestBed.createComponent(SearchForm);
    fixture.componentRef.setInput('airports', AIRPORTS);
    element = fixture.nativeElement;
    requested = [];
    fixture.componentInstance.searchRequested.subscribe((search) => requested.push(search));
    await fixture.whenStable();
  });

  function select(id: string, value: string): void {
    const control = element.querySelector<HTMLSelectElement>(`#${id}`)!;
    const option = [...control.options].find(
      (o) => o.textContent?.trim() === value || o.value === value,
    );
    control.selectedIndex = option!.index;
    control.dispatchEvent(new Event('change'));
  }

  function type(id: string, value: string): void {
    const control = element.querySelector<HTMLInputElement>(`#${id}`)!;
    control.value = value;
    control.dispatchEvent(new Event('input'));
  }

  async function submit(): Promise<void> {
    element.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();
  }

  function optionCodes(id: string): string[] {
    return [...element.querySelectorAll<HTMLOptionElement>(`#${id} optgroup option`)].map(
      (o) => o.value,
    );
  }

  function groupLabels(id: string): (string | null)[] {
    return [...element.querySelectorAll(`#${id} optgroup`)].map((g) => g.getAttribute('label'));
  }

  function errorText(id: string): string | null {
    return element.querySelector(`#${id}-error`)?.textContent?.trim() ?? null;
  }

  async function showSearch(search: PartialSearch): Promise<void> {
    fixture.componentRef.setInput('search', search);
    await fixture.whenStable();
  }

  it('groups the airports by country', () => {
    const groups = [...element.querySelectorAll('#origin optgroup')].map((g) =>
      g.getAttribute('label'),
    );
    expect(groups).toEqual(['Argentina', 'Spain']);
    expect(element.querySelector('#origin option[value=MAD]')?.textContent).toBe('Madrid (MAD)');
  });

  it('offers 1 to 9 passengers and labels First Class as such', () => {
    const counts = [...element.querySelectorAll('#passengers option')].map((o) =>
      o.textContent?.trim(),
    );
    expect(counts).toEqual(['1', '2', '3', '4', '5', '6', '7', '8', '9']);
    const cabins = [...element.querySelectorAll('#cabinClass option')].map((o) =>
      o.textContent?.trim(),
    );
    expect(cabins).toEqual(['Economy', 'Business', 'First Class']);
  });

  it('limits the date picker to today through 365 days ahead', () => {
    const date = element.querySelector<HTMLInputElement>('#departureDate')!;
    expect(date.min).toBe('2026-12-01');
    expect(date.max).toBe('2027-12-01');
  });

  it('emits a valid search', async () => {
    select('origin', 'EZE');
    select('destination', 'MAD');
    type('departureDate', '2027-03-15');
    select('passengers', '3');
    select('cabinClass', 'First Class');

    await submit();

    expect(requested).toEqual([
      {
        origin: 'EZE',
        destination: 'MAD',
        departureDate: '2027-03-15',
        passengers: 3,
        cabinClass: 'FirstClass',
      },
    ]);
  });

  it('does not emit an incomplete search, says what is missing and focuses the first problem', async () => {
    await submit();

    expect(requested).toEqual([]);
    expect(errorText('origin')).toBe('Choose where you fly from.');
    expect(errorText('destination')).toBe('Choose where you fly to.');
    expect(errorText('departureDate')).toBe('Choose a departure date.');
    expect(document.activeElement?.id).toBe('origin');
  });

  it('leaves the airport chosen in one list out of the other', async () => {
    select('origin', 'EZE');
    await fixture.whenStable();
    expect(optionCodes('destination')).toEqual(['USH', 'MAD']);

    select('destination', 'MAD');
    await fixture.whenStable();
    expect(optionCodes('origin')).toEqual(['EZE', 'USH']);
    // Spain had only Madrid, so its group is gone from the origin list.
    expect(groupLabels('origin')).toEqual(['Argentina']);
    expect(element.querySelector<HTMLSelectElement>('#origin')!.value).toBe('EZE');
  });

  it('gives a choice back when the other list changes', async () => {
    select('origin', 'EZE');
    await fixture.whenStable();
    select('origin', 'USH');
    await fixture.whenStable();

    expect(optionCodes('destination')).toEqual(['EZE', 'MAD']);
  });

  it('keeps the origin when a URL names the same airport at both ends', async () => {
    await showSearch({
      origin: 'EZE',
      destination: 'EZE',
      departureDate: '2026-12-15',
      passengers: 1,
      cabinClass: 'Economy',
    });

    expect(element.querySelector<HTMLSelectElement>('#origin')!.value).toBe('EZE');
    expect(element.querySelector<HTMLSelectElement>('#destination')!.value).toBe('');
    expect(errorText('destination')).toBe('Choose where you fly to.');
  });

  it('rejects a date in the past and one more than 365 days ahead', async () => {
    select('origin', 'EZE');
    select('destination', 'MAD');

    type('departureDate', '2026-11-30');
    await submit();
    expect(errorText('departureDate')).toBe('The departure date is in the past.');

    type('departureDate', '2027-12-02');
    await submit();
    expect(errorText('departureDate')).toBe(
      'Flights can be searched up to 365 days ahead, until 2027-12-01.',
    );
    expect(requested).toEqual([]);
  });

  it('links each error to its field for assistive technology', async () => {
    await submit();

    const origin = element.querySelector('#origin')!;
    expect(origin.getAttribute('aria-invalid')).toBe('true');
    expect(origin.getAttribute('aria-describedby')).toBe('origin-error');
  });

  it('shows the search from the URL, and why it cannot run', async () => {
    await showSearch({
      origin: 'EZE',
      destination: 'MAD',
      departureDate: '2026-11-30',
      passengers: 4,
    });

    expect(element.querySelector<HTMLSelectElement>('#origin')!.value).toBe('EZE');
    expect(
      element
        .querySelector<HTMLSelectElement>('#passengers')!
        .selectedOptions[0].textContent?.trim(),
    ).toBe('4');
    expect(errorText('departureDate')).toBe('The departure date is in the past.');
  });

  it('shows no errors for an empty URL', async () => {
    await showSearch({});

    expect(element.querySelectorAll('.error').length).toBe(0);
  });

  it('shows a server error under its field until the field changes', async () => {
    await showSearch({
      origin: 'EZE',
      destination: 'MAD',
      departureDate: '2026-12-01',
      passengers: 1,
      cabinClass: 'Economy',
    });
    fixture.componentRef.setInput('serverErrors', {
      departureDate: ['The departure date is in the past: today is 2026-12-02 in Madrid.'],
    });
    await fixture.whenStable();

    expect(errorText('departureDate')).toBe(
      'The departure date is in the past: today is 2026-12-02 in Madrid.',
    );

    type('departureDate', '2026-12-05');
    await fixture.whenStable();
    expect(errorText('departureDate')).toBeNull();
  });

  it('disables the button while a search runs', async () => {
    fixture.componentRef.setInput('searching', true);
    await fixture.whenStable();

    const button = element.querySelector<HTMLButtonElement>('button[type=submit]')!;
    expect(button.disabled).toBe(true);
    expect(button.textContent?.trim()).toBe('Searching…');
  });

  it(
    'has no accessibility violations, empty or with errors',
    async () => {
      expect(await axeViolations(element)).toEqual([]);

      await submit();
      expect(await axeViolations(element)).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
