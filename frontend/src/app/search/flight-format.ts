import { Pipe, PipeTransform } from '@angular/core';

import { CabinClass } from '../api/flight-search.model';

/*
 * Display formatting for flights. Each rule is a plain function, so it can be
 * tested and reused outside templates; the pipes only delegate to them.
 */

const CABIN_LABELS: Readonly<Record<CabinClass, string>> = {
  Economy: 'Economy',
  Business: 'Business',
  FirstClass: 'First Class',
};

/** How a cabin class reads on screen: the API's FirstClass is "First Class". */
export function cabinLabel(cabin: CabinClass): string {
  return CABIN_LABELS[cabin];
}

/** `{{ offer.cabinClass | cabinLabel }}` */
@Pipe({ name: 'cabinLabel' })
export class CabinLabelPipe implements PipeTransform {
  transform(cabin: CabinClass): string {
    return cabinLabel(cabin);
  }
}
