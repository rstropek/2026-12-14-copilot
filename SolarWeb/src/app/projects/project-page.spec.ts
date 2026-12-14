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
  PlacedPanelResponse,
  ProjectResponse,
  provideDefaultClient,
} from '../api/generated';
import { ProjectPage } from './project-page';

// The committed saddle roof house without walls: both roof faces are 10,000 × 5,000 mm
const saddleRoof: HouseResponse = {
  id: 'saddle-roof',
  name: 'Satteldachhaus',
  vertices: [
    [0, 0, 0],
    [10000, 0, 0],
    [10000, 8000, 0],
    [0, 8000, 0],
    [0, 0, 3000],
    [10000, 0, 3000],
    [10000, 8000, 3000],
    [0, 8000, 3000],
    [0, 4000, 6000],
    [10000, 4000, 6000],
  ],
  faces: [
    { id: 'wall-south', name: 'Wand Süd', kind: 'Wall', vertices: [0, 1, 5, 4] },
    { id: 'roof-south', name: 'Dach Süd', kind: 'Roof', vertices: [4, 5, 9, 8] },
    { id: 'roof-north', name: 'Dach Nord', kind: 'Roof', vertices: [6, 7, 8, 9] },
  ],
};

const flatRoof: HouseResponse = {
  id: 'flat-roof',
  name: 'Flachdachhaus',
  vertices: [
    [0, 0, 6000],
    [12000, 0, 6000],
    [12000, 9000, 6000],
    [0, 9000, 6000],
  ],
  faces: [{ id: 'roof', name: 'Flachdach', kind: 'Roof', vertices: [0, 1, 2, 3] }],
};

const houses = [saddleRoof, flatRoof];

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

const south: PlacedPanelResponse = {
  panelTypeId: 'standard-430',
  roofFaceId: 'roof-south',
  xMm: 500,
  yMm: 500,
  orientation: 'Portrait',
};

const huber: ProjectResponse = {
  id: 'haus-huber',
  name: 'Haus Huber',
  customer: 'Familie Huber',
  houseId: 'saddle-roof',
  panels: [
    south,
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

  function change(element: HTMLInputElement | HTMLSelectElement, value: string): void {
    element.value = value;
    // Like a browser: a select fires both events
    element.dispatchEvent(new Event('input'));
    element.dispatchEvent(new Event('change'));
  }

  function button(name: string): HTMLButtonElement {
    const found = [...page.querySelectorAll('button')].find(
      (b) => b.textContent.trim().startsWith(name) || b.getAttribute('aria-label') === name,
    );
    if (!found) {
      throw new Error(`No button ${name}`);
    }
    return found;
  }

  /** The panels in the 2D view of the selected roof face, by their accessible names. */
  function panels(): string[] {
    return [...page.querySelectorAll('app-roof-editor rect[role=button]')].map(
      (rect) => rect.getAttribute('aria-label') ?? '',
    );
  }

  function roofs(): string[] {
    return [...page.querySelectorAll('app-house-view label')].map((label) =>
      label.textContent.trim().replace(/\s+/g, ' '),
    );
  }

  async function selectRoof(name: string): Promise<void> {
    const radio = [...page.querySelectorAll('app-house-view label')]
      .find((label) => label.textContent.includes(name))
      ?.querySelector('input');
    if (!radio) {
      throw new Error(`No roof face ${name}`);
    }
    radio.click();
    await fixture.whenStable();
  }

  async function selectPanel(name: string): Promise<void> {
    const rect = [...page.querySelectorAll<SVGRectElement>('rect[role=button]')].find((r) =>
      r.getAttribute('aria-label')?.startsWith(name),
    );
    rect?.focus();
    await fixture.whenStable();
  }

  function text(selector: string): string {
    return page.querySelector(selector)?.textContent.trim().replace(/\s+/g, ' ') ?? '';
  }

  async function save(): Promise<TestRequest> {
    button('Speichern').click();
    return nextRequest('PUT', '/api/projects/haus-huber');
  }

  it('shows the project, its roof faces and the panels of the first one', async () => {
    await open(huber);

    expect(text('h1')).toBe('Haus Huber');
    expect(control('Name').value).toBe('Haus Huber');
    expect(control('Haus').value).toBe('saddle-roof');
    expect(roofs()).toEqual(['Dach Süd 1 Modul', 'Dach Nord 1 Modul']);
    expect(panels()).toEqual(['Modul 1: Standard 430']);

    await selectRoof('Dach Nord');

    expect(panels()).toEqual(['Modul 2: Premium 460']);
    // Landscape: the width of the panel type runs up the slope
    const rect = page.querySelector('app-roof-editor rect[role=button]');
    expect([rect?.getAttribute('width'), rect?.getAttribute('height')]).toEqual(['1800', '1100']);
  });

  it('saves placed, turned and removed panels together', async () => {
    await open(huber);

    change(control('Kunde'), 'Familie Huber-Maier');
    // The first free spot from the eave: right of the panel at 500
    button('Premium 460').click();
    await fixture.whenStable();
    button('Drehen').click();
    await selectRoof('Dach Nord');
    await selectPanel('Modul 2');
    button('Entfernen').click();
    await fixture.whenStable();
    const request = await save();

    expect(request.request.body).toEqual({
      name: 'Haus Huber',
      customer: 'Familie Huber-Maier',
      houseId: 'saddle-roof',
      panels: [
        south,
        {
          panelTypeId: 'premium-460',
          roofFaceId: 'roof-south',
          // Placed at (1600, 0), turned around its center (2150, 900): 1800 wide, 1100 high
          xMm: 1250,
          yMm: 350,
          orientation: 'Landscape',
        },
      ],
    });
    const saved = { ...huber, customer: 'Familie Huber-Maier' };
    request.flush(saved);
    await loadProject(saved);
    expect(text('[role=status]')).toBe('„Haus Huber“ wurde gespeichert.');
  });

  it('marks panels that overlap or are not on the roof, and still sends them to the backend', async () => {
    await open({
      ...huber,
      panels: [
        { ...south, xMm: 0, yMm: 0 },
        { ...south, xMm: 1000, yMm: 0 },
        { ...south, xMm: 9000, yMm: 3500 },
      ],
    });

    expect(panels()).toEqual([
      'Modul 1: Standard 430, überlappt oder liegt nicht ganz auf dem Dach',
      'Modul 2: Standard 430, überlappt oder liegt nicht ganz auf dem Dach',
      'Modul 3: Standard 430, überlappt oder liegt nicht ganz auf dem Dach',
    ]);
    expect(text('.warning')).toContain('3 Module sind rot');
    (await save()).flush(
      { status: 400, errors: { 'panels[1]': ['Das Modul überlappt Modul 1.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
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
    expect(roofs()).toEqual(['Flachdach 0 Module']);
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
    expect(roofs()).toEqual(['Dach Süd 1 Modul', 'Dach Nord 1 Modul']);
  });

  it('changes the house of a project without panels at once and places on its roof', async () => {
    await open({ ...huber, panels: [] });

    change(control('Haus'), 'flat-roof');
    await fixture.whenStable();

    expect(page.querySelector('#confirmation-text')).toBeNull();
    button('Standard 430').click();
    await fixture.whenStable();
    const request = await save();
    expect(request.request.body).toMatchObject({
      panels: [{ roofFaceId: 'roof', xMm: 0, yMm: 0, orientation: 'Portrait' }],
    });
    request.flush(huber);
    await loadProject(huber);
  });

  it('shows the messages of the backend with the number of their panel', async () => {
    await open(huber);

    (await save()).flush(
      {
        status: 400,
        errors: {
          'panels[1]': ['Das Modul liegt nicht vollständig auf der Dachfläche.'],
          'panels[0].roofFaceId': ['Diese Dachfläche gibt es bei diesem Haus nicht.'],
        },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(
      [...page.querySelectorAll('.panel-errors li')].map((li) => li.textContent.trim()),
    ).toEqual([
      'Modul 1: Diese Dachfläche gibt es bei diesem Haus nicht.',
      'Modul 2: Das Modul liegt nicht vollständig auf der Dachfläche.',
    ]);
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
