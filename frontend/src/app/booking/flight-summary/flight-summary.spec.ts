import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AXE_TIMEOUT, axeViolations } from '../../../testing/axe';
import { GA2310, GA6933 } from '../../../testing/flight-offers';
import { FlightOfferResponse } from '../../api/flight-search.model';
import { FlightSummary } from './flight-summary';

describe('FlightSummary', () => {
  let fixture: ComponentFixture<FlightSummary>;

  async function render(offer: FlightOfferResponse): Promise<HTMLElement> {
    fixture = TestBed.createComponent(FlightSummary);
    fixture.componentRef.setInput('offer', offer);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  /** Each term with its description, as the page reads them. */
  function entries(element: HTMLElement, list: string): [string, string][] {
    return Array.from(element.querySelectorAll(`dl.${list} > div`)).map((entry) => [
      entry.querySelector('dt')!.textContent!.trim(),
      entry.querySelector('dd')!.textContent!.replace(/\s+/g, ' ').trim(),
    ]);
  }

  it('shows the flight in the airports’ local times, with the next day marked', async () => {
    const element = await render(GA6933);

    expect(entries(element, 'flight')).toEqual([
      ['Route', 'EZE → to MAD'],
      ['Flight', 'GlobalAir GA6933'],
      ['Date', 'Tue 15 Dec 2026'],
      ['Departs', '21:30'],
      ['Arrives', '13:50 +1 next day'],
      ['Duration', '12h 20m'],
      ['Cabin', 'Economy'],
    ]);
  });

  it('shows the total as the headline, then the price per passenger and the passengers', async () => {
    const element = await render(GA6933);

    expect(entries(element, 'price')).toEqual([
      ['Total', 'USD 4,579.89'],
      ['Price per passenger', 'USD 1,526.63'],
      ['Passengers', '3'],
    ]);
    expect(element.querySelector('dl.price > div:first-child')!.classList).toContain('total');
  });

  it('shows the figures the server sent, without computing one from another', async () => {
    // Deliberately inconsistent: 100.00 x 3 is 300.00, but the server said
    // 299.99. A client that multiplied would show 300.00.
    const element = await render({
      ...GA6933,
      price: { perPassenger: 100, passengers: 3, total: 299.99, currency: 'USD' },
    });

    expect(entries(element, 'price')[0]).toEqual(['Total', 'USD 299.99']);
  });

  it('marks no next day on a same-day flight, and names the cabin for people', async () => {
    const element = await render({ ...GA2310, cabinClass: 'FirstClass' });
    const flight = Object.fromEntries(entries(element, 'flight'));

    expect(flight['Arrives']).toBe('08:35');
    expect(flight['Cabin']).toBe('First Class');
  });

  it(
    'has no accessibility violations',
    async () => {
      const element = await render(GA6933);

      expect(await axeViolations(element)).toEqual([]);
    },
    AXE_TIMEOUT,
  );
});
