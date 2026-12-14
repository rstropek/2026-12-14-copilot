import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import localeDe from '@angular/common/locales/de';
import { LOCALE_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideDefaultClient } from '../api/generated';
import { CalculatorPage } from './calculator-page';

// Component tests use the generated API client with a fake HTTP backend
describe('CalculatorPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<CalculatorPage>;
  let page: HTMLElement;

  beforeEach(() => {
    registerLocaleData(localeDe);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideDefaultClient({ basePath: '' }),
        { provide: LOCALE_ID, useValue: 'de' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CalculatorPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
  });

  function enter(...values: string[]): void {
    page.querySelectorAll('input').forEach((input, index) => {
      input.value = values[index] ?? '';
      input.dispatchEvent(new Event('input'));
    });
  }

  function nextRequest(url: string): Promise<TestRequest> {
    return vi.waitFor(() => http.expectOne(url));
  }

  it('shows the sum returned by the API', async () => {
    enter('1000', '500');
    const request = await nextRequest('/api/calculator/sum?a=1000&b=500');
    request.flush({ a: 1000, b: 500, sum: 1500 });
    await fixture.whenStable();

    expect(page.querySelector('[role=status]')?.textContent).toContain('Summe: 1.500');
  });

  it('sends no request until both numbers are entered', async () => {
    enter('1');
    await fixture.whenStable();

    http.expectNone(() => true);
  });

  it('shows a message when the API rejects the numbers', async () => {
    enter('1', '2');
    const request = await nextRequest('/api/calculator/sum?a=1&b=2');
    request.flush(null, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(page.querySelector('[role=alert]')?.textContent).toBe('Bitte prüfen Sie Ihre Eingaben.');
  });
});
