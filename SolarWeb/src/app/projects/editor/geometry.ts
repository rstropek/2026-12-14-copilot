import { HouseFaceResponse, HouseResponse, PanelOrientation } from '../../api/generated';

/** Positions of panels snap to this grid, in mm. */
export const gridMm = 50;

/** The backend accepts coordinates up to this value, in mm. */
const maxCoordinateMm = 100_000;

/** In mm. Outlines are computed with square roots; far below the 1 mm resolution of positions. */
const toleranceMm = 0.001;

/** A point on a face, in mm: x along the eave, y up the slope. */
export interface Point2 {
  readonly x: number;
  readonly y: number;
}

/** A point or direction of the house in mm: x → east, y → north, z → up. */
export type Vector3 = readonly [number, number, number];

/**
 * The 2D coordinate system of a face in 3D, see data/houses/README.md: origin = first vertex, x along the
 * eave, y up the slope, normal pointing outward. Axes are unit vectors.
 */
export interface FaceFrame {
  readonly origin: Vector3;
  readonly xAxis: Vector3;
  readonly yAxis: Vector3;
  readonly normal: Vector3;
}

/** The rectangle a panel covers on its roof face, in mm. Its sides run along the axes. */
export interface Area {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

export interface PanelSize {
  readonly widthMm: number;
  readonly heightMm: number;
}

export interface PanelPosition {
  readonly xMm: number;
  readonly yMm: number;
  readonly orientation: PanelOrientation;
}

/** A panel with its area, or without one if its panel type is unknown. */
export interface PanelOnRoof {
  readonly roofFaceId: string;
  readonly area: Area | undefined;
}

/** An edge of an outline with its length, and where to write the length: outside, next to its middle. */
export interface Dimension {
  readonly from: Point2;
  readonly to: Point2;
  readonly lengthMm: number;
  readonly label: Point2;
}

export function vertexOf(house: HouseResponse, index: number | undefined): Vector3 {
  const [x, y, z] = (index === undefined ? undefined : house.vertices[index]) ?? [];
  if (x === undefined || y === undefined || z === undefined) {
    throw new Error(`House ${house.id}: vertex ${index} is missing.`);
  }
  return [x, y, z];
}

/** Faces are flat, strictly convex and counter-clockwise from outside: the first three vertices define the frame. */
export function faceFrame(house: HouseResponse, face: HouseFaceResponse): FaceFrame {
  const [first, second, third] = face.vertices;
  const origin = vertexOf(house, first);
  const eave = subtract(vertexOf(house, second), origin);
  const normal = cross(eave, subtract(vertexOf(house, third), origin));
  return {
    origin,
    xAxis: normalize(eave),
    yAxis: normalize(cross(normal, eave)),
    normal: normalize(normal),
  };
}

/** The corners of a face in its 2D coordinate system, counter-clockwise: seen from outside, eave at the bottom. */
export function faceOutline(house: HouseResponse, face: HouseFaceResponse): Point2[] {
  const frame = faceFrame(house, face);
  return face.vertices.map((index) => {
    const point = subtract(vertexOf(house, index), frame.origin);
    return { x: dot(point, frame.xAxis), y: dot(point, frame.yAxis) };
  });
}

/** A point on a face in 3D, `heightMm` above the face along its normal. */
export function toHouse(frame: FaceFrame, point: Point2, heightMm = 0): Vector3 {
  const { origin: o, xAxis: u, yAxis: v, normal: n } = frame;
  return [
    o[0] + point.x * u[0] + point.y * v[0] + heightMm * n[0],
    o[1] + point.x * u[1] + point.y * v[1] + heightMm * n[1],
    o[2] + point.x * u[2] + point.y * v[2] + heightMm * n[2],
  ];
}

/** Portrait: the height of the panel type runs up the slope. Landscape: its width does. */
export function panelArea(panel: PanelPosition, size: PanelSize): Area {
  const landscape = panel.orientation === 'Landscape';
  return {
    x: panel.xMm,
    y: panel.yMm,
    width: landscape ? size.heightMm : size.widthMm,
    height: landscape ? size.widthMm : size.heightMm,
  };
}

/** Whether two areas share more than an edge. Touching is allowed. */
export function overlaps(a: Area, b: Area): boolean {
  return a.x < b.x + b.width && b.x < a.x + a.width && a.y < b.y + b.height && b.y < a.y + a.height;
}

/** Whether an area lies completely on a convex, counter-clockwise outline. On the edge counts as inside. */
export function isInside(area: Area, outline: readonly Point2[]): boolean {
  const corners: Point2[] = [
    { x: area.x, y: area.y },
    { x: area.x + area.width, y: area.y },
    { x: area.x + area.width, y: area.y + area.height },
    { x: area.x, y: area.y + area.height },
  ];
  return outline.every((from, i) => {
    const to = outline[(i + 1) % outline.length] ?? from;
    const length = Math.hypot(to.x - from.x, to.y - from.y);
    // Distance of each corner to the left of the edge
    return corners.every(
      (corner) =>
        ((to.x - from.x) * (corner.y - from.y) - (to.y - from.y) * (corner.x - from.x)) / length >=
        -toleranceMm,
    );
  });
}

/**
 * The indexes of the panels that overlap another panel on the same roof face or do not lie completely on their
 * roof face. The backend rejects a project with such panels.
 */
export function conflicts(
  panels: readonly PanelOnRoof[],
  outlines: ReadonlyMap<string, readonly Point2[]>,
): Set<number> {
  const found = new Set<number>();
  panels.forEach(({ roofFaceId, area }, index) => {
    const outline = outlines.get(roofFaceId);
    if (area === undefined || outline === undefined) {
      return;
    }
    const overlapping = panels.some(
      (other, otherIndex) =>
        otherIndex !== index &&
        other.roofFaceId === roofFaceId &&
        other.area !== undefined &&
        overlaps(area, other.area),
    );
    if (overlapping || !isInside(area, outline)) {
      found.add(index);
    }
  });
  return found;
}

/** To the nearest grid line, within the coordinates the backend accepts. */
export function snap(mm: number): number {
  return Math.min(Math.max(Math.round(mm / gridMm) * gridMm, 0), maxCoordinateMm);
}

/** The snapped lower left corner of an area of the given size, centered on a point. */
export function centeredAt(center: Point2, width: number, height: number): Point2 {
  return { x: snap(center.x - width / 2), y: snap(center.y - height / 2) };
}

/** The snapped lower left corner after turning an area by 90° around its center. */
export function turned(area: Area): Point2 {
  return centeredAt(
    { x: area.x + area.width / 2, y: area.y + area.height / 2 },
    area.height,
    area.width,
  );
}

/** The first grid position, row by row from the eave, where an area fits without overlapping others. */
export function freeSpot(
  outline: readonly Point2[],
  occupied: readonly Area[],
  width: number,
  height: number,
): Point2 | undefined {
  const { maxX, maxY } = bounds(outline);
  for (let y = 0; y + height <= maxY + toleranceMm; y += gridMm) {
    for (let x = 0; x + width <= maxX + toleranceMm; x += gridMm) {
      const area = { x, y, width, height };
      if (isInside(area, outline) && !occupied.some((other) => overlaps(area, other))) {
        return { x, y };
      }
    }
  }
  return undefined;
}

export interface Bounds {
  readonly minX: number;
  readonly minY: number;
  readonly maxX: number;
  readonly maxY: number;
}

export function bounds(outline: readonly Point2[]): Bounds {
  const xs = outline.map((point) => point.x);
  const ys = outline.map((point) => point.y);
  return {
    minX: Math.min(...xs),
    minY: Math.min(...ys),
    maxX: Math.max(...xs),
    maxY: Math.max(...ys),
  };
}

/** Every edge of a counter-clockwise outline, with its label `distanceMm` outside of its middle. */
export function dimensions(outline: readonly Point2[], distanceMm: number): Dimension[] {
  return outline.map((from, i) => {
    const to = outline[(i + 1) % outline.length] ?? from;
    const lengthMm = Math.hypot(to.x - from.x, to.y - from.y);
    // The face lies left of each edge, so its right side is outside
    return {
      from,
      to,
      lengthMm,
      label: {
        x: (from.x + to.x) / 2 + ((to.y - from.y) / lengthMm) * distanceMm,
        y: (from.y + to.y) / 2 - ((to.x - from.x) / lengthMm) * distanceMm,
      },
    };
  });
}

function subtract(a: Vector3, b: Vector3): Vector3 {
  return [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
}

function dot(a: Vector3, b: Vector3): number {
  return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
}

function cross(a: Vector3, b: Vector3): Vector3 {
  return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
}

function normalize(v: Vector3): Vector3 {
  const length = Math.hypot(...v);
  return [v[0] / length, v[1] / length, v[2] / length];
}
