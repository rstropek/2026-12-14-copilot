import {
  AmbientLight,
  BoxGeometry,
  BufferGeometry,
  CircleGeometry,
  Color,
  DirectionalLight,
  EdgesGeometry,
  Float32BufferAttribute,
  Group,
  LineBasicMaterial,
  LineSegments,
  Matrix4,
  Mesh,
  MeshLambertMaterial,
  Object3D,
  PerspectiveCamera,
  Raycaster,
  Scene,
  Vector2,
  Vector3,
  WebGLRenderer,
} from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { HouseResponse } from '../../api/generated';
import { faceFrame, toHouse, vertexOf } from './geometry';
import { PanelView } from './panel-view';

/** CSS colors, read from tokens.css. */
export interface SceneColors {
  readonly background: string;
  readonly ground: string;
  readonly wall: string;
  readonly roof: string;
  readonly roofAlternate: string;
  readonly roofSelected: string;
  readonly panel: string;
  readonly panelSelected: string;
  readonly panelConflict: string;
  readonly edge: string;
}

/** The scene works in meters; the house in mm. */
const metersPerMm = 0.001;
const panelThicknessMm = 40;
/** Space between roof and panel: the mounting rails. */
const panelGapMm = 60;
/** Drawn smaller than they are, so that touching panels stay apart. Only in 3D. */
const panelInsetMm = 30;
/** Pointer movement in px up to which a press is a click, not a rotation. */
const clickTolerancePx = 4;

/**
 * The house in 3D: z is up like in the house files. Rotate and zoom with the mouse; a click on a roof face or
 * a panel reports the roof face. Renders only when something changes.
 */
export class HouseScene {
  private readonly renderer: WebGLRenderer;
  private readonly camera = new PerspectiveCamera(40, 1, 0.1, 500);
  private readonly controls: OrbitControls;
  private readonly scene = new Scene();
  private readonly house = new Group();
  private readonly panels = new Group();
  private readonly raycaster = new Raycaster();
  private readonly panelBox = new BoxGeometry(1, 1, 1);
  /** A lawn under the house, scaled to it. */
  private readonly ground = new Mesh(new CircleGeometry(1, 96));
  private readonly materials: Record<
    | 'ground'
    | 'wall'
    | 'roof'
    | 'roofAlternate'
    | 'roofSelected'
    | 'panel'
    | 'panelSelected'
    | 'panelConflict',
    MeshLambertMaterial
  >;
  private readonly edgeMaterial: LineBasicMaterial;
  private roofMeshes: Mesh[] = [];
  private currentHouse: HouseResponse | undefined;
  private selectedRoofId: string | undefined;
  private pressedAt: Vector2 | undefined;
  private frameRequested = false;

  constructor(
    private readonly canvas: HTMLCanvasElement,
    colors: SceneColors,
    private readonly onRoofClick: (roofFaceId: string) => void,
  ) {
    this.renderer = new WebGLRenderer({ canvas, antialias: true });
    this.renderer.setPixelRatio(window.devicePixelRatio);
    this.scene.background = new Color(colors.background);
    // Pushed back a little, so that the edges drawn on top of the faces do not flicker
    const material = (color: string) =>
      new MeshLambertMaterial({
        color,
        polygonOffset: true,
        polygonOffsetFactor: 1,
        polygonOffsetUnits: 1,
      });
    this.materials = {
      ground: material(colors.ground),
      wall: material(colors.wall),
      roof: material(colors.roof),
      roofAlternate: material(colors.roofAlternate),
      roofSelected: material(colors.roofSelected),
      panel: material(colors.panel),
      panelSelected: material(colors.panelSelected),
      panelConflict: material(colors.panelConflict),
    };
    this.edgeMaterial = new LineBasicMaterial({ color: colors.edge });

    this.ground.material = this.materials.ground;
    this.ground.position.z = -0.01;
    this.scene.add(this.ground, this.house, this.panels);
    this.scene.add(new AmbientLight('white', 1.2));
    const sun = new DirectionalLight('white', 2);
    sun.position.set(-20, -30, 40);
    this.scene.add(sun);

    this.camera.up.set(0, 0, 1);
    this.controls = new OrbitControls(this.camera, canvas);
    this.controls.maxPolarAngle = Math.PI / 2 - 0.05;
    this.controls.minDistance = 5;
    this.controls.maxDistance = 80;
    this.controls.addEventListener('change', this.requestRender);
    canvas.addEventListener('pointerdown', this.onPointerDown);
    canvas.addEventListener('pointerup', this.onPointerUp);
    canvas.addEventListener('pointermove', this.onPointerMove);
  }

  /** Replaces the house and looks at it from the south-east. */
  setHouse(house: HouseResponse): void {
    if (house.id === this.currentHouse?.id) {
      return;
    }
    this.currentHouse = house;
    this.clear(this.house);
    this.roofMeshes = [];
    let roofCount = 0;
    for (const face of house.faces) {
      const points = face.vertices.map((index) => vertexOf(house, index));
      // Faces are convex and counter-clockwise from outside, like the front faces of three.js
      const positions = points
        .slice(1, -1)
        .flatMap((point, i) => [...(points[0] ?? point), ...point, ...(points[i + 2] ?? point)]);
      const geometry = new BufferGeometry();
      geometry.setAttribute(
        'position',
        new Float32BufferAttribute(
          positions.map((mm) => mm * metersPerMm),
          3,
        ),
      );
      geometry.computeVertexNormals();
      const isRoof = face.kind === 'Roof';
      const mesh = new Mesh(geometry, this.materials.wall);
      if (isRoof) {
        mesh.userData = { roofFaceId: face.id, alternate: roofCount++ % 2 === 1 };
        this.roofMeshes.push(mesh);
      }
      this.house.add(mesh, new LineSegments(new EdgesGeometry(geometry), this.edgeMaterial));
    }
    this.colorRoofs();
    this.lookAtHouse(house);
  }

  setSelectedRoof(roofFaceId: string | undefined): void {
    this.selectedRoofId = roofFaceId;
    this.colorRoofs();
  }

  /** Thin boxes on their roof faces, following every change. */
  setPanels(panels: readonly PanelView[], selectedIndex: number | undefined): void {
    this.panels.clear();
    const house = this.currentHouse;
    if (!house) {
      return;
    }
    const frames = new Map(
      house.faces.filter((f) => f.kind === 'Roof').map((f) => [f.id, faceFrame(house, f)]),
    );
    for (const panel of panels) {
      const frame = frames.get(panel.roofFaceId);
      if (!frame) {
        continue;
      }
      const { x, y, width, height } = panel.area;
      const center = toHouse(
        frame,
        { x: x + width / 2, y: y + height / 2 },
        panelGapMm + panelThicknessMm / 2,
      );
      const material = panel.conflict
        ? this.materials.panelConflict
        : panel.index === selectedIndex
          ? this.materials.panelSelected
          : this.materials.panel;
      const box = new Mesh(this.panelBox, material);
      box.userData = { roofFaceId: panel.roofFaceId };
      box.quaternion.setFromRotationMatrix(
        new Matrix4().makeBasis(
          new Vector3(...frame.xAxis),
          new Vector3(...frame.yAxis),
          new Vector3(...frame.normal),
        ),
      );
      box.position.set(...center).multiplyScalar(metersPerMm);
      box.scale
        .set(width - panelInsetMm, height - panelInsetMm, panelThicknessMm)
        .multiplyScalar(metersPerMm);
      this.panels.add(box);
    }
    this.requestRender();
  }

  resize(width: number, height: number): void {
    this.renderer.setSize(width, height, false);
    this.camera.aspect = width / Math.max(height, 1);
    this.camera.updateProjectionMatrix();
    this.requestRender();
  }

  dispose(): void {
    this.canvas.removeEventListener('pointerdown', this.onPointerDown);
    this.canvas.removeEventListener('pointerup', this.onPointerUp);
    this.canvas.removeEventListener('pointermove', this.onPointerMove);
    this.controls.dispose();
    this.clear(this.house);
    this.panelBox.dispose();
    this.ground.geometry.dispose();
    Object.values(this.materials).forEach((material) => {
      material.dispose();
    });
    this.edgeMaterial.dispose();
    this.renderer.dispose();
  }

  private colorRoofs(): void {
    for (const mesh of this.roofMeshes) {
      const { roofFaceId, alternate } = mesh.userData as { roofFaceId: string; alternate: boolean };
      mesh.material =
        roofFaceId === this.selectedRoofId
          ? this.materials.roofSelected
          : alternate
            ? this.materials.roofAlternate
            : this.materials.roof;
    }
    this.requestRender();
  }

  private lookAtHouse(house: HouseResponse): void {
    const points = house.vertices.map(([x = 0, y = 0, z = 0]) =>
      new Vector3(x, y, z).multiplyScalar(metersPerMm),
    );
    const min = points.reduce((a, b) => a.clone().min(b), points[0] ?? new Vector3());
    const max = points.reduce((a, b) => a.clone().max(b), points[0] ?? new Vector3());
    const center = min.clone().add(max).multiplyScalar(0.5);
    const size = max.distanceTo(min);
    this.ground.scale.setScalar(size * 0.9);
    this.ground.position.set(center.x, center.y, -0.01);
    this.controls.target.copy(center);
    this.controls.maxDistance = size * 4;
    this.camera.position
      .copy(center)
      .add(new Vector3(0.9, -1.4, 1).normalize().multiplyScalar(size * 1.35));
    this.controls.update();
  }

  private clear(group: Group): void {
    group.traverse((child: Object3D) => {
      if (child instanceof Mesh || child instanceof LineSegments) {
        (child.geometry as BufferGeometry).dispose();
      }
    });
    group.clear();
  }

  private readonly requestRender = (): void => {
    if (this.frameRequested) {
      return;
    }
    this.frameRequested = true;
    requestAnimationFrame(() => {
      this.frameRequested = false;
      this.renderer.render(this.scene, this.camera);
    });
  };

  private readonly onPointerDown = (event: PointerEvent): void => {
    this.pressedAt = new Vector2(event.clientX, event.clientY);
  };

  private readonly onPointerUp = (event: PointerEvent): void => {
    const pressedAt = this.pressedAt;
    this.pressedAt = undefined;
    if (
      pressedAt &&
      pressedAt.distanceTo(new Vector2(event.clientX, event.clientY)) <= clickTolerancePx
    ) {
      const roofFaceId = this.roofAt(event);
      if (roofFaceId !== undefined) {
        this.onRoofClick(roofFaceId);
      }
    }
  };

  private readonly onPointerMove = (event: PointerEvent): void => {
    if (event.buttons === 0) {
      this.canvas.style.cursor = this.roofAt(event) === undefined ? 'grab' : 'pointer';
    }
  };

  private roofAt(event: PointerEvent): string | undefined {
    const rect = this.canvas.getBoundingClientRect();
    this.raycaster.setFromCamera(
      new Vector2(
        ((event.clientX - rect.left) / rect.width) * 2 - 1,
        -((event.clientY - rect.top) / rect.height) * 2 + 1,
      ),
      this.camera,
    );
    const hit = this.raycaster
      .intersectObjects([this.house, this.panels], true)
      .find((intersection) => intersection.object instanceof Mesh);
    const roofFaceId = (hit?.object.userData as { roofFaceId?: string } | undefined)?.roofFaceId;
    return roofFaceId;
  }
}
