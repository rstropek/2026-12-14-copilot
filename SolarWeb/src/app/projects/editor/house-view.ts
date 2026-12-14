import {
  afterNextRender,
  afterRenderEffect,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { HouseResponse } from '../../api/generated';
import type { HouseScene, SceneColors } from './house-scene';
import { PanelView } from './panel-view';

/** The house in 3D with its roof faces as a list next to it; both select a roof face. Panels are read-only. */
@Component({
  selector: 'app-house-view',
  templateUrl: './house-view.html',
  styleUrl: './house-view.css',
})
export class HouseView {
  readonly house = input.required<HouseResponse>();
  readonly selectedRoofId = input<string>();
  readonly panels = input.required<readonly PanelView[]>();
  readonly selectedPanelIndex = input<number>();
  readonly roofSelected = output<string>();

  protected readonly roofFaces = computed(() =>
    this.house()
      .faces.filter((face) => face.kind === 'Roof')
      .map((face) => ({
        ...face,
        panelCount: this.panels().filter((panel) => panel.roofFaceId === face.id).length,
      })),
  );
  /** False without WebGL, for example in unit tests. */
  protected readonly available = signal(true);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private readonly scene = signal<HouseScene | undefined>(undefined);

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      if (typeof WebGL2RenderingContext === 'undefined') {
        this.available.set(false);
        return;
      }
      void this.createScene(destroyRef);
    });
    afterRenderEffect(() => {
      const scene = this.scene();
      if (scene) {
        scene.setHouse(this.house());
        scene.setSelectedRoof(this.selectedRoofId());
        scene.setPanels(this.panels(), this.selectedPanelIndex());
      }
    });
  }

  /** three.js is loaded only here, so only this page downloads it. */
  private async createScene(destroyRef: DestroyRef): Promise<void> {
    const { HouseScene } = await import('./house-scene');
    if (destroyRef.destroyed) {
      return;
    }
    const canvas = this.canvas().nativeElement;
    let scene: HouseScene;
    try {
      scene = new HouseScene(canvas, this.colors(), (id) => {
        this.roofSelected.emit(id);
      });
    } catch {
      this.available.set(false);
      return;
    }
    const observer = new ResizeObserver(() => {
      scene.resize(canvas.clientWidth, canvas.clientHeight);
    });
    observer.observe(canvas);
    destroyRef.onDestroy(() => {
      observer.disconnect();
      scene.dispose();
    });
    this.scene.set(scene);
  }

  private colors(): SceneColors {
    const style = getComputedStyle(this.host.nativeElement);
    const color = (name: string) => style.getPropertyValue(`--color-${name}`).trim();
    return {
      background: color('surface'),
      ground: color('ground'),
      wall: color('wall'),
      roof: color('roof'),
      roofAlternate: color('roof-alternate'),
      roofSelected: color('roof-selected'),
      panel: color('panel'),
      panelSelected: color('panel-selected'),
      panelConflict: color('panel-conflict'),
      edge: color('edge'),
    };
  }
}
