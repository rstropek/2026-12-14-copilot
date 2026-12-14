import { DecimalPipe } from '@angular/common';
import { Component, computed, ElementRef, input, output, signal, viewChild } from '@angular/core';
import { PanelTypeResponse } from '../../api/generated';
import {
  Area,
  bounds,
  centeredAt,
  dimensions,
  freeSpot,
  gridMm,
  Point2,
  snap,
  turned,
} from './geometry';
import { PanelView } from './panel-view';

/** Where a panel goes on the roof face, in mm. */
export interface PanelMove {
  readonly index: number;
  readonly xMm: number;
  readonly yMm: number;
}

export interface PanelPlacement {
  readonly panelTypeId: string;
  readonly xMm: number;
  readonly yMm: number;
}

type Drag =
  | { kind: 'move'; index: number; offset: Point2 }
  | { kind: 'place'; panelType: PanelTypeResponse; start: Point2; moved: boolean };

/** Pointer movement in px from which a press on a panel type is a drag, not a click. */
const dragThresholdPx = 4;

/**
 * One roof face in 2D, seen from outside with the eave at the bottom. SVG user units are mm; SVG y runs down,
 * so a point (x, y) of the roof face is drawn at (x, -y).
 */
@Component({
  selector: 'app-roof-editor',
  imports: [DecimalPipe],
  templateUrl: './roof-editor.html',
  styleUrl: './roof-editor.css',
})
export class RoofEditor {
  readonly roofName = input.required<string>();
  readonly outline = input.required<readonly Point2[]>();
  readonly panelTypes = input.required<readonly PanelTypeResponse[]>();
  /** The panels on this roof face. */
  readonly panels = input.required<readonly PanelView[]>();
  readonly selectedIndex = input<number>();

  readonly placed = output<PanelPlacement>();
  readonly moved = output<PanelMove>();
  /** Turned by 90° around its center: the new position, the orientation changes. */
  readonly turned = output<PanelMove>();
  readonly removed = output<number>();
  readonly selected = output<number | undefined>();

  protected readonly view = computed(() => {
    const outline = this.outline();
    const { minX, minY, maxX, maxY } = bounds(outline);
    const span = Math.max(maxX - minX, maxY - minY);
    const margin = span * 0.12;
    const fontSize = span / 36;
    const hasVerticalEdge = outline.some((from, i) => {
      const to = outline[(i + 1) % outline.length] ?? from;
      return Math.abs(to.x - from.x) < 1 && Math.abs(to.y - from.y) >= 1;
    });
    return {
      viewBox: `${minX - margin} ${-maxY - margin} ${maxX - minX + 2 * margin} ${maxY - minY + 2 * margin}`,
      points: outline.map((p) => `${p.x},${-p.y}`).join(' '),
      fontSize,
      dimensions: dimensions(outline, fontSize * 1.2).map((d) => {
        const degrees = (Math.atan2(-(d.to.y - d.from.y), d.to.x - d.from.x) * 180) / Math.PI;
        const readable = degrees > 90 ? degrees - 180 : degrees <= -90 ? degrees + 180 : degrees;
        return { ...d, transform: `rotate(${readable} ${d.label.x} ${-d.label.y})` };
      }),
      // A trapezoid or triangle: its height is not the length of an edge
      height: hasVerticalEdge
        ? undefined
        : { x: minX - fontSize * 1.2, y: (minY + maxY) / 2, lengthMm: maxY - minY },
    };
  });

  protected readonly selectedPanel = computed(() =>
    this.panels().find((panel) => panel.index === this.selectedIndex()),
  );
  /** A panel type dragged over the roof face. */
  protected readonly preview = signal<Area | undefined>(undefined);
  protected readonly gridMm = gridMm;

  private readonly svg = viewChild.required<ElementRef<SVGSVGElement>>('svg');
  private drag: Drag | undefined;
  private suppressClick = false;

  protected startMove(event: PointerEvent, panel: PanelView): void {
    if (event.button !== 0) {
      return;
    }
    const target = event.currentTarget as SVGElement;
    target.setPointerCapture(event.pointerId);
    target.focus();
    this.selected.emit(panel.index);
    const point = this.toRoof(event);
    if (point) {
      this.drag = {
        kind: 'move',
        index: panel.index,
        offset: { x: point.x - panel.area.x, y: point.y - panel.area.y },
      };
    }
  }

  protected continueMove(event: PointerEvent): void {
    const drag = this.drag;
    const point = this.toRoof(event);
    const panel = this.panels().find((p) => p.index === (drag?.kind === 'move' ? drag.index : -1));
    if (drag?.kind !== 'move' || !point || !panel) {
      return;
    }
    const xMm = snap(point.x - drag.offset.x);
    const yMm = snap(point.y - drag.offset.y);
    if (xMm !== panel.area.x || yMm !== panel.area.y) {
      this.moved.emit({ index: panel.index, xMm, yMm });
    }
  }

  protected endDrag(): void {
    this.drag = undefined;
  }

  protected startPlace(event: PointerEvent, panelType: PanelTypeResponse): void {
    this.suppressClick = false;
    if (event.button !== 0) {
      return;
    }
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    this.drag = {
      kind: 'place',
      panelType,
      start: { x: event.clientX, y: event.clientY },
      moved: false,
    };
  }

  protected continuePlace(event: PointerEvent): void {
    const drag = this.drag;
    if (drag?.kind !== 'place') {
      return;
    }
    drag.moved ||=
      Math.hypot(event.clientX - drag.start.x, event.clientY - drag.start.y) > dragThresholdPx;
    if (drag.moved) {
      this.preview.set(this.dropArea(event, drag.panelType));
    }
  }

  protected endPlace(event: PointerEvent): void {
    const drag = this.drag;
    this.drag = undefined;
    this.preview.set(undefined);
    if (drag?.kind !== 'place' || !drag.moved) {
      return;
    }
    this.suppressClick = true;
    const area = this.dropArea(event, drag.panelType);
    if (area) {
      this.place(drag.panelType, area);
    }
  }

  /** For keyboard users, and a click without dragging: the first free spot from the eave. */
  protected addAtFreeSpot(panelType: PanelTypeResponse): void {
    if (this.suppressClick) {
      this.suppressClick = false;
      return;
    }
    const occupied = this.panels().map((panel) => panel.area);
    const spot = freeSpot(this.outline(), occupied, panelType.widthMm, panelType.heightMm) ?? {
      x: 0,
      y: 0,
    };
    this.place(panelType, { ...spot, width: panelType.widthMm, height: panelType.heightMm });
  }

  protected deselect(event: PointerEvent): void {
    if (
      event.target === event.currentTarget ||
      (event.target as Element).classList.contains('roof')
    ) {
      this.selected.emit(undefined);
    }
  }

  protected turn(): void {
    const panel = this.selectedPanel();
    if (panel) {
      const { x, y } = turned(panel.area);
      this.turned.emit({ index: panel.index, xMm: x, yMm: y });
    }
  }

  protected remove(): void {
    const panel = this.selectedPanel();
    if (panel) {
      // The focused panel disappears; keep the focus in the editor
      this.svg().nativeElement.focus();
      this.removed.emit(panel.index);
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    const panel = this.selectedPanel();
    if (!panel) {
      return;
    }
    const steps: Record<string, Point2> = {
      ArrowLeft: { x: -gridMm, y: 0 },
      ArrowRight: { x: gridMm, y: 0 },
      ArrowUp: { x: 0, y: gridMm },
      ArrowDown: { x: 0, y: -gridMm },
    };
    const step = steps[event.key];
    if (event.key === 'r' || event.key === 'R') {
      this.turn();
    } else if (event.key === 'Delete' || event.key === 'Backspace') {
      this.remove();
    } else if (event.key === 'Escape') {
      this.selected.emit(undefined);
    } else if (step) {
      this.moved.emit({
        index: panel.index,
        xMm: snap(panel.area.x + step.x),
        yMm: snap(panel.area.y + step.y),
      });
    } else {
      return;
    }
    event.preventDefault();
  }

  private place(panelType: PanelTypeResponse, area: Area): void {
    this.svg().nativeElement.focus();
    this.placed.emit({ panelTypeId: panelType.id, xMm: area.x, yMm: area.y });
  }

  /** The snapped area of a panel type centered under the pointer, if the pointer is over the editor. */
  private dropArea(event: PointerEvent, panelType: PanelTypeResponse): Area | undefined {
    const svg = this.svg().nativeElement.getBoundingClientRect();
    const over =
      event.clientX >= svg.left &&
      event.clientX <= svg.right &&
      event.clientY >= svg.top &&
      event.clientY <= svg.bottom;
    const point = over ? this.toRoof(event) : undefined;
    return point
      ? {
          ...centeredAt(point, panelType.widthMm, panelType.heightMm),
          width: panelType.widthMm,
          height: panelType.heightMm,
        }
      : undefined;
  }

  private toRoof(event: PointerEvent): Point2 | undefined {
    const matrix = this.svg().nativeElement.getScreenCTM();
    if (!matrix) {
      return undefined;
    }
    const point = new DOMPoint(event.clientX, event.clientY).matrixTransform(matrix.inverse());
    return { x: point.x, y: -point.y };
  }
}
