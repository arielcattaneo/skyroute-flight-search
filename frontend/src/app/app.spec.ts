import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { App } from './app';

describe('App', () => {
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  function statusText(element: HTMLElement): string {
    return element.querySelector('.backend-status')?.textContent ?? '';
  }

  it('says it is checking the backend before the API answers', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    expect(statusText(fixture.nativeElement)).toContain('Checking the backend');
    httpTesting.expectOne('/api/status');
  });

  it('shows the status returned by the API', async () => {
    const fixture = TestBed.createComponent(App);

    httpTesting.expectOne('/api/status').flush({
      service: 'SkyRoute API',
      environment: 'Development',
      serverTime: '2026-12-01T12:00:00Z',
    });
    await fixture.whenStable();

    expect(statusText(fixture.nativeElement)).toContain('Connected to SkyRoute API (Development)');
  });

  it('says the backend is unreachable when the request fails', async () => {
    const fixture = TestBed.createComponent(App);

    httpTesting.expectOne('/api/status').error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect(statusText(fixture.nativeElement)).toContain('Backend unreachable');
  });
});
