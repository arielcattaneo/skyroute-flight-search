import { Routes } from '@angular/router';

import { SearchPage } from './search/search-page/search-page';

/**
 * The search page is the landing page, so it is loaded eagerly: a lazy chunk
 * would be requested straight away anyway.
 */
export const routes: Routes = [
  { path: '', component: SearchPage, title: 'SkyRoute: search flights' },
  { path: '**', redirectTo: '' },
];
