import { Routes } from '@angular/router';

import { SearchPage } from './search/search-page/search-page';

/**
 * The search page is the landing page, so it is loaded eagerly: a lazy chunk
 * would be requested straight away anyway. The booking pages are reached from
 * it, so they load when first needed.
 */
export const routes: Routes = [
  { path: '', component: SearchPage, title: 'SkyRoute: search flights' },
  {
    path: 'booking',
    loadComponent: () => import('./booking/booking-page/booking-page').then((m) => m.BookingPage),
    title: 'SkyRoute: book a flight',
  },
  {
    path: 'bookings/:reference',
    loadComponent: () =>
      import('./booking/booking-confirmation-page/booking-confirmation-page').then(
        (m) => m.BookingConfirmationPage,
      ),
    title: 'SkyRoute: booking confirmed',
  },
  { path: '**', redirectTo: '' },
];
