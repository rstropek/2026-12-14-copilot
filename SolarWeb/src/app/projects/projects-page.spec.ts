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
import { provideRouter, Router } from '@angular/router';
import { HouseResponse, ProjectSummaryResponse, provideDefaultClient } from '../api/generated';
import { ProjectsPage } from './projects-page';

const huber: ProjectSummaryResponse = {
  id: 'haus-huber',
  name: 'Haus Huber',
  customer: 'Familie Huber',
  houseId: 'saddle-roof',
  houseName: 'Satteldachhaus',
  panelCount: 12,
  powerKwp: 5.16,
};

const houses: HouseResponse[] = [
  { id: 'flat-roof', name: 'Flachdachhaus', roofFaces: [{ id: 'roof', name: 'Flachdach' }] },
  { id: 'saddle-roof', name: 'Satteldachhaus', roofFaces: [] },
];

describe('ProjectsPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<ProjectsPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    registerLocaleData(localeDe);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideDefaultClient({ basePath: '' }),
        provideRouter([]),
        { provide: LOCALE_ID, useValue: 'de' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectsPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    (await nextRequest('GET', '/api/houses')).flush(houses);
    await loadList([huber]);
  });

  afterEach(() => {
    http.verify();
  });

  function nextRequest(method: string, url: string): Promise<TestRequest> {
    return vi.waitFor(() => http.expectOne({ method, url }));
  }

  async function loadList(projects: ProjectSummaryResponse[]): Promise<void> {
    (await nextRequest('GET', '/api/projects')).flush(projects);
    await fixture.whenStable();
  }

  function control(label: string): HTMLInputElement | HTMLSelectElement {
    const found = [...page.querySelectorAll('label')].find((l) =>
      l.textContent.trim().startsWith(label),
    );
    const element = found?.querySelector<HTMLInputElement | HTMLSelectElement>('input, select');
    if (!element) {
      throw new Error(`No control labelled ${label}`);
    }
    return element;
  }

  function enter(label: string, value: string): void {
    const element = control(label);
    element.value = value;
    // Like a browser: a select fires both events
    element.dispatchEvent(new Event('input'));
    element.dispatchEvent(new Event('change'));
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

  it('lists the projects with number and power of their panels', () => {
    const cells = [...page.querySelectorAll('tbody tr > *')].map((c) => c.textContent.trim());

    expect(cells.slice(0, 5)).toEqual([
      'Haus Huber',
      'Familie Huber',
      'Satteldachhaus',
      '12',
      '5,16',
    ]);
    expect(page.querySelector('tbody a')?.getAttribute('href')).toBe('/projekte/haus-huber');
  });

  it('creates a project and opens it', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    enter('Name', 'Neubau');
    enter('Haus', 'flat-roof');
    button('Anlegen').click();

    const request = await nextRequest('POST', '/api/projects');
    expect(request.request.body).toEqual({
      name: 'Neubau',
      customer: '',
      houseId: 'flat-roof',
      panels: [],
    });
    request.flush({
      id: 'neubau',
      name: 'Neubau',
      customer: null,
      houseId: 'flat-roof',
      panels: [],
    });

    await vi.waitFor(() => {
      expect(navigate).toHaveBeenCalledWith(['/projekte', 'neubau']);
    });
  });

  it('shows the messages of the backend at the fields', async () => {
    button('Anlegen').click();

    (await nextRequest('POST', '/api/projects')).flush(
      { status: 400, errors: { houseId: ['Bitte wählen Sie ein Haus.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(text('#house-errors')).toBe('Bitte wählen Sie ein Haus.');
    expect(control('Haus').getAttribute('aria-invalid')).toBe('true');
    expect(page.querySelector('[role=alert]')).toBeNull();
  });

  it('allows the next delete only after the list is reloaded', async () => {
    button('Löschen').click();
    await fixture.whenStable();
    button('Ja, löschen').click();
    await fixture.whenStable();
    expect(button('Löschen').disabled).toBe(true);

    (await nextRequest('DELETE', '/api/projects/haus-huber')).flush(null, {
      status: 404,
      statusText: 'Not Found',
    });
    await fixture.whenStable();
    expect(button('Löschen').disabled).toBe(true);

    await loadList([huber]);
    expect(button('Löschen').disabled).toBe(false);
  });

  it('deletes only after confirmation', async () => {
    button('Löschen').click();
    await fixture.whenStable();
    http.expectNone({ method: 'DELETE' });
    expect(document.activeElement).toBe(button('Ja, löschen'));

    button('Ja, löschen').click();
    (await nextRequest('DELETE', '/api/projects/haus-huber')).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await loadList([]);

    expect(text('[role=status]')).toBe('„Haus Huber“ wurde gelöscht.');
    expect(text('tbody')).toBe('Es sind noch keine Projekte angelegt.');
  });
});
