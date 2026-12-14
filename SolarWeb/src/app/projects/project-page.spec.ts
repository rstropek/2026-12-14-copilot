import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import {
  HouseResponse,
  PanelTypeResponse,
  ProjectResponse,
  provideDefaultClient,
} from '../api/generated';
import { ProjectPage } from './project-page';

const houses: HouseResponse[] = [
  {
    id: 'saddle-roof',
    name: 'Satteldachhaus',
    roofFaces: [
      { id: 'roof-south', name: 'Dach Süd' },
      { id: 'roof-north', name: 'Dach Nord' },
    ],
  },
  { id: 'flat-roof', name: 'Flachdachhaus', roofFaces: [{ id: 'roof', name: 'Flachdach' }] },
];

const panelTypes: PanelTypeResponse[] = [
  {
    id: 'premium-460',
    name: 'Premium 460',
    widthMm: 1100,
    heightMm: 1800,
    powerWp: 460,
    weightKg: 22,
    priceEur: 139,
    efficiencyPercent: 23.2,
  },
  {
    id: 'standard-430',
    name: 'Standard 430',
    widthMm: 1100,
    heightMm: 1750,
    powerWp: 430,
    weightKg: 21.5,
    priceEur: 95,
    efficiencyPercent: 22.3,
  },
];

const huber: ProjectResponse = {
  id: 'haus-huber',
  name: 'Haus Huber',
  customer: 'Familie Huber',
  houseId: 'saddle-roof',
  panels: [
    {
      panelTypeId: 'standard-430',
      roofFaceId: 'roof-south',
      xMm: 500,
      yMm: 500,
      orientation: 'Portrait',
    },
    {
      panelTypeId: 'premium-460',
      roofFaceId: 'roof-north',
      xMm: 1650,
      yMm: 2300,
      orientation: 'Landscape',
    },
  ],
};

describe('ProjectPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<ProjectPage>;
  let page: HTMLElement;

  async function open(project: ProjectResponse): Promise<void> {
    fixture.componentRef.setInput('id', project.id);
    fixture.detectChanges();
    (await nextRequest('GET', '/api/houses')).flush(houses);
    (await nextRequest('GET', '/api/panel-types')).flush(panelTypes);
    await loadProject(project);
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideDefaultClient({ basePath: '' }),
        provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProjectPage);
    page = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => {
    http.verify();
  });

  function nextRequest(method: string, url: string): Promise<TestRequest> {
    return vi.waitFor(() => http.expectOne({ method, url }));
  }

  async function loadProject(project: ProjectResponse): Promise<void> {
    (await nextRequest('GET', `/api/projects/${project.id}`)).flush(project);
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

  /** The controls of one row of the panel table, in column order. */
  function panelRow(index: number): (HTMLInputElement | HTMLSelectElement)[] {
    const row = page.querySelectorAll('tbody tr')[index];
    return [
      ...(row?.querySelectorAll<HTMLInputElement | HTMLSelectElement>('input, select') ?? []),
    ];
  }

  function change(element: HTMLInputElement | HTMLSelectElement | undefined, value: string): void {
    if (!element) {
      throw new Error('No such control');
    }
    element.value = value;
    // Like a browser: a select fires both events
    element.dispatchEvent(new Event('input'));
    element.dispatchEvent(new Event('change'));
  }

  function button(name: string): HTMLButtonElement {
    const found = [...page.querySelectorAll('button')].find(
      (b) => b.textContent.trim() === name || b.getAttribute('aria-label') === name,
    );
    if (!found) {
      throw new Error(`No button ${name}`);
    }
    return found;
  }

  function text(selector: string): string {
    return page.querySelector(selector)?.textContent.trim() ?? '';
  }

  async function save(): Promise<TestRequest> {
    button('Speichern').click();
    return nextRequest('PUT', '/api/projects/haus-huber');
  }

  it('shows the project and its panels', async () => {
    await open(huber);

    expect(text('h1')).toBe('Haus Huber');
    expect(control('Name').value).toBe('Haus Huber');
    expect(control('Haus').value).toBe('saddle-roof');
    expect(panelRow(0).map((c) => c.value)).toEqual([
      'standard-430',
      'roof-south',
      '500',
      '500',
      'Portrait',
    ]);
    expect(panelRow(1).map((c) => c.value)).toEqual([
      'premium-460',
      'roof-north',
      '1650',
      '2300',
      'Landscape',
    ]);
  });

  it('saves changed, added and removed panels together', async () => {
    await open(huber);

    change(control('Kunde'), 'Familie Huber-Maier');
    change(panelRow(0)[2], '600');
    button('Modul 2 entfernen').click();
    button('Modul hinzufügen').click();
    await fixture.whenStable();
    change(panelRow(1)[4], 'Landscape');
    const request = await save();

    expect(request.request.body).toEqual({
      name: 'Haus Huber',
      customer: 'Familie Huber-Maier',
      houseId: 'saddle-roof',
      panels: [
        {
          panelTypeId: 'standard-430',
          roofFaceId: 'roof-south',
          xMm: 600,
          yMm: 500,
          orientation: 'Portrait',
        },
        {
          panelTypeId: 'standard-430',
          roofFaceId: 'roof-south',
          xMm: 0,
          yMm: 0,
          orientation: 'Landscape',
        },
      ],
    });
    const saved = { ...huber, customer: 'Familie Huber-Maier' };
    request.flush(saved);
    await loadProject(saved);
    expect(text('[role=status]')).toBe('„Haus Huber“ wurde gespeichert.');
  });

  it('locks the editor while saving and reloading, so that no change gets lost', async () => {
    await open(huber);
    const editor = page.querySelector<HTMLFieldSetElement>('fieldset.editor');

    const request = await save();
    await fixture.whenStable();
    expect(editor?.disabled).toBe(true);

    request.flush(huber);
    const reload = await nextRequest('GET', '/api/projects/haus-huber');
    fixture.detectChanges();
    expect(editor?.disabled).toBe(true);

    reload.flush(huber);
    await fixture.whenStable();
    expect(editor?.disabled).toBe(false);
  });

  it('removes the panels when the house changes, after a confirmation', async () => {
    await open(huber);

    change(control('Haus'), 'flat-roof');
    await fixture.whenStable();
    expect(text('#confirmation-text')).toBe(
      'Beim Wechsel zu „Flachdachhaus“ werden alle 2 Module entfernt.',
    );
    expect(document.activeElement).toBe(button('Haus wechseln und Module entfernen'));
    expect(button('Speichern').disabled).toBe(true);

    button('Haus wechseln und Module entfernen').click();
    await fixture.whenStable();
    expect(text('tbody')).toBe('Auf diesem Haus sind noch keine Module platziert.');
    const request = await save();
    expect(request.request.body).toMatchObject({ houseId: 'flat-roof', panels: [] });
    request.flush({ ...huber, houseId: 'flat-roof', panels: [] });
    await loadProject({ ...huber, houseId: 'flat-roof', panels: [] });
  });

  it('keeps house and panels when the change is cancelled', async () => {
    await open(huber);

    change(control('Haus'), 'flat-roof');
    await fixture.whenStable();
    button('Abbrechen').click();
    await fixture.whenStable();

    expect(control('Haus').value).toBe('saddle-roof');
    expect(page.querySelectorAll('tbody tr')).toHaveLength(2);
  });

  it('changes the house of a project without panels at once', async () => {
    await open({ ...huber, panels: [] });

    change(control('Haus'), 'flat-roof');
    await fixture.whenStable();

    expect(page.querySelector('#confirmation-text')).toBeNull();
    button('Modul hinzufügen').click();
    await fixture.whenStable();
    expect(panelRow(0)[1]?.value).toBe('roof');
  });

  it('shows the messages of the backend at the panel they belong to', async () => {
    await open(huber);

    (await save()).flush(
      {
        status: 400,
        errors: { 'panels[1].roofFaceId': ['Diese Dachfläche gibt es bei diesem Haus nicht.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(text('#panel-1-roof-errors')).toBe('Diese Dachfläche gibt es bei diesem Haus nicht.');
    expect(panelRow(1)[1]?.getAttribute('aria-invalid')).toBe('true');
    expect(panelRow(0)[1]?.getAttribute('aria-invalid')).toBe('false');
    expect(page.querySelector('[role=alert]')).toBeNull();
  });

  it('says so when the project does not exist', async () => {
    fixture.componentRef.setInput('id', 'unknown');
    fixture.detectChanges();
    (await nextRequest('GET', '/api/houses')).flush(houses);
    (await nextRequest('GET', '/api/panel-types')).flush(panelTypes);
    (await nextRequest('GET', '/api/projects/unknown')).flush(null, {
      status: 404,
      statusText: 'Not Found',
    });
    await fixture.whenStable();

    expect(text('h1')).toBe('Projekt nicht gefunden');
    expect(page.querySelector('form')).toBeNull();
  });
});
