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
import { PanelTypeResponse, provideDefaultClient } from '../api/generated';
import { PanelsPage } from './panels-page';

const standard: PanelTypeResponse = {
  id: 'standard-430',
  name: 'Standard 430',
  widthMm: 1100,
  heightMm: 1750,
  powerWp: 430,
  weightKg: 21.5,
  priceEur: 95,
  efficiencyPercent: 22.3,
};

// Component tests use the generated API client with a fake HTTP backend
describe('PanelsPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<PanelsPage>;
  let page: HTMLElement;

  beforeEach(async () => {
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
    fixture = TestBed.createComponent(PanelsPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await loadList([standard]);
  });

  afterEach(() => {
    http.verify();
  });

  function nextRequest(method: string, url: string): Promise<TestRequest> {
    return vi.waitFor(() => http.expectOne({ method, url }));
  }

  async function loadList(panelTypes: PanelTypeResponse[]): Promise<void> {
    (await nextRequest('GET', '/api/panel-types')).flush(panelTypes);
    await fixture.whenStable();
  }

  function input(label: string): HTMLInputElement {
    const found = [...page.querySelectorAll('label')].find((l) => l.textContent.trim() === label);
    const control = found?.querySelector('input');
    if (!control) {
      throw new Error(`No input labelled ${label}`);
    }
    return control;
  }

  function enter(label: string, value: string): void {
    const control = input(label);
    control.value = value;
    control.dispatchEvent(new Event('input'));
  }

  function button(name: string): HTMLButtonElement {
    const found = [...page.querySelectorAll('button')].find((b) => b.textContent.trim() === name);
    if (!found) {
      throw new Error(`No button ${name}`);
    }
    return found;
  }

  function text(selector: string): string {
    return page.querySelector(selector)?.textContent.trim() ?? '';
  }

  it('shows the panel types with numbers formatted for German readers', () => {
    const cells = [...page.querySelectorAll('tbody tr > *')].map((c) => c.textContent.trim());

    expect(cells.slice(0, 7)).toEqual([
      'Standard 430',
      '1.750',
      '1.100',
      '430',
      '22,3',
      '21,5',
      '95,00',
    ]);
  });

  it('creates a panel type and reloads the list', async () => {
    enter('Name', 'Neu 500');
    enter('Breite (mm)', '1100');
    enter('Höhe (mm)', '2000');
    enter('Leistung (Wp)', '500');
    enter('Gewicht (kg)', '24.5');
    enter('Preis netto (€)', '120.5');
    button('Speichern').click();

    const request = await nextRequest('POST', '/api/panel-types');
    const values = {
      name: 'Neu 500',
      widthMm: 1100,
      heightMm: 2000,
      powerWp: 500,
      weightKg: 24.5,
      priceEur: 120.5,
    };
    expect(request.request.body).toEqual(values);
    const created = { ...values, id: 'neu-500', efficiencyPercent: 22.7 };
    request.flush(created, { status: 201, statusText: 'Created' });
    await loadList([created, standard]);

    expect(text('[role=status]')).toBe('„Neu 500“ wurde gespeichert.');
    expect(text('h2')).toBe('Neu 500 bearbeiten');
  });

  it('shows the messages of the backend at the fields', async () => {
    enter('Name', 'Neu');
    button('Speichern').click();

    const request = await nextRequest('POST', '/api/panel-types');
    request.flush(
      { status: 400, errors: { widthMm: ['Bitte geben Sie die Breite an.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await loadList([standard]);

    expect(text('#width-errors')).toBe('Bitte geben Sie die Breite an.');
    expect(input('Breite (mm)').getAttribute('aria-invalid')).toBe('true');
    expect(input('Name').getAttribute('aria-invalid')).toBe('false');
    expect(page.querySelector('[role=alert]')).toBeNull();

    enter('Breite (mm)', '1100');
    await fixture.whenStable();
    expect(text('#width-errors')).toBe('');
  });

  it('edits a panel type under its id', async () => {
    button('Bearbeiten').click();
    await fixture.whenStable();
    expect(input('Gewicht (kg)').value).toBe('21.5');

    enter('Name', 'Standard 435');
    enter('Leistung (Wp)', '435');
    button('Speichern').click();

    const request = await nextRequest('PUT', '/api/panel-types/standard-430');
    expect(request.request.body).toMatchObject({ name: 'Standard 435', powerWp: 435 });
    request.flush({ ...standard, name: 'Standard 435', powerWp: 435 });
    await loadList([standard]);
  });

  it('deletes only after confirmation', async () => {
    button('Löschen').click();
    await fixture.whenStable();
    http.expectNone({ method: 'DELETE' });
    expect(document.activeElement).toBe(button('Ja, löschen'));

    button('Ja, löschen').click();
    (await nextRequest('DELETE', '/api/panel-types/standard-430')).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await loadList([]);

    expect(text('[role=status]')).toBe('„Standard 430“ wurde gelöscht.');
    expect(text('tbody')).toBe('Es sind noch keine Module angelegt.');
  });

  it('keeps the panel type when deleting is cancelled', async () => {
    button('Löschen').click();
    await fixture.whenStable();
    button('Abbrechen').click();
    await fixture.whenStable();

    expect(button('Löschen')).toBeTruthy();
  });
});
