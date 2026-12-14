import { inputBinding, outputBinding, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PanelTypeResponse } from '../../api/generated';
import { Point2 } from './geometry';
import { PanelView } from './panel-view';
import { PanelMove, PanelPlacement, RoofEditor } from './roof-editor';

const triangle: Point2[] = [
  { x: 0, y: 0 },
  { x: 8000, y: 0 },
  { x: 4000, y: 5000 },
];

const kompakt: PanelTypeResponse = {
  id: 'kompakt-300',
  name: 'Kompakt 300',
  widthMm: 1000,
  heightMm: 1400,
  powerWp: 300,
  weightKg: 16,
  priceEur: 79,
  efficiencyPercent: 21.4,
};

const panel: PanelView = {
  index: 4,
  roofFaceId: 'roof-east',
  panelTypeName: 'Kompakt 300',
  area: { x: 2000, y: 0, width: 1000, height: 1400 },
  conflict: false,
};

describe('RoofEditor', () => {
  let fixture: ComponentFixture<RoofEditor>;
  let editor: HTMLElement;
  const panels = signal<PanelView[]>([panel]);
  const selectedIndex = signal<number | undefined>(undefined);
  let events: { name: string; value: unknown }[];

  beforeEach(async () => {
    events = [];
    panels.set([panel]);
    selectedIndex.set(undefined);
    const record = (name: string) => (value: unknown) => {
      events.push({ name, value });
    };
    fixture = TestBed.createComponent(RoofEditor, {
      bindings: [
        inputBinding('roofName', () => 'Dach Ost'),
        inputBinding('outline', () => triangle),
        inputBinding('panelTypes', () => [kompakt]),
        inputBinding('panels', panels),
        inputBinding('selectedIndex', selectedIndex),
        outputBinding<PanelPlacement>('placed', record('placed')),
        outputBinding<PanelMove>('moved', record('moved')),
        outputBinding<PanelMove>('turned', record('turned')),
        outputBinding<number>('removed', record('removed')),
        outputBinding<number | undefined>('selected', record('selected')),
      ],
    });
    editor = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  function panelElement(name: string): SVGRectElement {
    const found = [...editor.querySelectorAll<SVGRectElement>('rect[role=button]')].find((rect) =>
      rect.getAttribute('aria-label')?.startsWith(name),
    );
    if (!found) {
      throw new Error(`No panel ${name}`);
    }
    return found;
  }

  function button(name: string): HTMLButtonElement {
    const found = [...editor.querySelectorAll('button')].find((b) =>
      b.textContent.trim().startsWith(name),
    );
    if (!found) {
      throw new Error(`No button ${name}`);
    }
    return found;
  }

  function press(key: string): void {
    panelElement('Modul 5').dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
  }

  async function select(): Promise<void> {
    selectedIndex.set(panel.index);
    await fixture.whenStable();
  }

  it('draws the roof face from outside, eave at the bottom, with the length of every edge', () => {
    expect(editor.querySelector('polygon')?.getAttribute('points')).toBe('0,0 8000,0 4000,-5000');
    expect([...editor.querySelectorAll('text.dimension')].map((t) => t.textContent.trim())).toEqual(
      ['8,000 mm', '6,403 mm', '6,403 mm', 'Höhe 5,000 mm'],
    );
  });

  it('draws panels in SVG coordinates and marks the ones that cannot be saved', async () => {
    const rect = panelElement('Modul 5: Kompakt 300');
    expect(['x', 'y', 'width', 'height'].map((a) => rect.getAttribute(a))).toEqual([
      '2000',
      '-1400',
      '1000',
      '1400',
    ]);
    expect(rect.parentElement?.classList.contains('conflict')).toBe(false);

    panels.set([{ ...panel, conflict: true }]);
    await fixture.whenStable();

    const conflicting = panelElement('Modul 5: Kompakt 300, überlappt');
    expect(conflicting.parentElement?.classList.contains('conflict')).toBe(true);
  });

  it('selects a panel when it gets the focus', () => {
    panelElement('Modul 5').focus();

    expect(events).toEqual([{ name: 'selected', value: 4 }]);
  });

  it('places a clicked panel type at the first free spot from the eave', () => {
    button('Kompakt 300').click();

    // x = 2000 is taken; at 3000 the panel still fits under the right edge of the triangle
    expect(events).toEqual([
      { name: 'placed', value: { panelTypeId: 'kompakt-300', xMm: 3000, yMm: 0 } },
    ]);
  });

  it('turns, moves and removes the selected panel with the keyboard', async () => {
    await select();

    press('r');
    press('ArrowUp');
    press('ArrowLeft');
    press('Delete');

    expect(events).toEqual([
      // Turned around its center (2500, 700): 1400 wide, 1000 high
      { name: 'turned', value: { index: 4, xMm: 1800, yMm: 200 } },
      { name: 'moved', value: { index: 4, xMm: 2000, yMm: 50 } },
      { name: 'moved', value: { index: 4, xMm: 1950, yMm: 0 } },
      { name: 'removed', value: 4 },
    ]);
  });

  it('turns and removes with the buttons, which need a selected panel', async () => {
    expect(button('Drehen').disabled).toBe(true);
    expect(button('Entfernen').disabled).toBe(true);
    await select();

    button('Drehen').click();
    button('Entfernen').click();

    expect(events.map((e) => e.name)).toEqual(['turned', 'removed']);
  });
});
