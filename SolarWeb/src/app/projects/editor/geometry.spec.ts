import { HouseResponse } from '../../api/generated';
import {
  Area,
  centeredAt,
  conflicts,
  dimensions,
  faceFrame,
  faceOutline,
  freeSpot,
  isInside,
  overlaps,
  panelArea,
  Point2,
  snap,
  toHouse,
  turned,
  vertexOf,
} from './geometry';

// The committed houses of data/houses, without walls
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
    { id: 'roof-south', name: 'Dach Süd', kind: 'Roof', vertices: [4, 5, 9, 8] },
    { id: 'roof-north', name: 'Dach Nord', kind: 'Roof', vertices: [6, 7, 8, 9] },
  ],
};

const hipRoof: HouseResponse = {
  id: 'hip-roof',
  name: 'Walmdachhaus',
  vertices: [
    [0, 0, 0],
    [12000, 0, 0],
    [12000, 8000, 0],
    [0, 8000, 0],
    [0, 0, 3000],
    [12000, 0, 3000],
    [12000, 8000, 3000],
    [0, 8000, 3000],
    [4000, 4000, 6000],
    [8000, 4000, 6000],
  ],
  faces: [
    { id: 'roof-south', name: 'Dach Süd', kind: 'Roof', vertices: [4, 5, 9, 8] },
    { id: 'roof-east', name: 'Dach Ost', kind: 'Roof', vertices: [5, 6, 9] },
    { id: 'roof-north', name: 'Dach Nord', kind: 'Roof', vertices: [6, 7, 8, 9] },
    { id: 'roof-west', name: 'Dach West', kind: 'Roof', vertices: [7, 4, 8] },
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

const triangle: Point2[] = [
  { x: 0, y: 0 },
  { x: 8000, y: 0 },
  { x: 4000, y: 5000 },
];
const rectangle: Point2[] = [
  { x: 0, y: 0 },
  { x: 10000, y: 0 },
  { x: 10000, y: 5000 },
  { x: 0, y: 5000 },
];

function face(house: HouseResponse, id: string) {
  const found = house.faces.find((f) => f.id === id);
  if (!found) {
    throw new Error(`No face ${id}`);
  }
  return found;
}

function expectClose(actual: readonly number[], expected: readonly number[]): void {
  expect(actual).toHaveLength(expected.length);
  actual.forEach((value, i) => {
    expect(value).toBeCloseTo(expected[i] ?? NaN, 6);
  });
}

function points(outline: Point2[]): number[] {
  return outline.flatMap((p) => [p.x, p.y]);
}

describe('faceOutline', () => {
  it.each([
    [saddleRoof, 'roof-south', [0, 0, 10000, 0, 10000, 5000, 0, 5000]],
    [saddleRoof, 'roof-north', [0, 0, 10000, 0, 10000, 5000, 0, 5000]],
    [hipRoof, 'roof-south', [0, 0, 12000, 0, 8000, 5000, 4000, 5000]],
    [hipRoof, 'roof-north', [0, 0, 12000, 0, 8000, 5000, 4000, 5000]],
    [hipRoof, 'roof-east', [0, 0, 8000, 0, 4000, 5000]],
    [hipRoof, 'roof-west', [0, 0, 8000, 0, 4000, 5000]],
    [flatRoof, 'roof', [0, 0, 12000, 0, 12000, 9000, 0, 9000]],
  ])('shows %s/%s from outside with the eave at the bottom', (house, id, expected) => {
    expectClose(points(faceOutline(house, face(house, id))), expected);
  });
});

describe('faceFrame and toHouse', () => {
  it('runs along the eave, up the slope and outward', () => {
    const frame = faceFrame(saddleRoof, face(saddleRoof, 'roof-north'));

    expectClose(frame.origin, [10000, 8000, 3000]);
    expectClose(frame.xAxis, [-1, 0, 0]);
    expectClose(frame.yAxis, [0, -0.8, 0.6]);
    expectClose(frame.normal, [0, 0.6, 0.8]);
  });

  it.each([saddleRoof, hipRoof, flatRoof])(
    'puts the outline of every roof face of %s back on its corners',
    (house) => {
      for (const roof of house.faces) {
        const frame = faceFrame(house, roof);
        faceOutline(house, roof).forEach((point, i) => {
          expectClose(toHouse(frame, point), vertexOf(house, roof.vertices[i]));
        });
      }
    },
  );

  it('lifts points along the outward normal', () => {
    const frame = faceFrame(hipRoof, face(hipRoof, 'roof-west'));

    // West roof: the normal points west and up, 3:4 like the slope
    expectClose(toHouse(frame, { x: 0, y: 0 }, 100), [-60, 8000, 3080]);
  });
});

describe('panelArea', () => {
  const size = { widthMm: 1100, heightMm: 1750 };

  it('runs the height up the slope in portrait and across in landscape', () => {
    expect(panelArea({ xMm: 500, yMm: 700, orientation: 'Portrait' }, size)).toEqual({
      x: 500,
      y: 700,
      width: 1100,
      height: 1750,
    });
    expect(panelArea({ xMm: 500, yMm: 700, orientation: 'Landscape' }, size)).toEqual({
      x: 500,
      y: 700,
      width: 1750,
      height: 1100,
    });
  });
});

describe('overlaps', () => {
  const area: Area = { x: 5000, y: 5000, width: 1000, height: 2000 };

  it.each([
    [1000, 0, false],
    [0, 2000, false],
    [-1000, -2000, false],
    [999, 1999, true],
    [-999, 0, true],
    [0, 0, true],
  ])('moved by %i/%i: %s, touching is allowed', (dx, dy, expected) => {
    const moved = { ...area, x: area.x + dx, y: area.y + dy };
    expect(overlaps(area, moved)).toBe(expected);
    expect(overlaps(moved, area)).toBe(expected);
  });
});

describe('isInside', () => {
  it.each([
    // The left edge of the triangle: y = 1.25 x
    [{ x: 2000, y: 0, width: 4000, height: 2500 }, true],
    [{ x: 1999, y: 0, width: 4000, height: 2500 }, false],
    [{ x: 3000, y: 0, width: 2000, height: 3750 }, true],
    [{ x: 3000, y: 0, width: 2000, height: 3751 }, false],
    [{ x: 0, y: -1, width: 100, height: 100 }, false],
  ])('%o on a triangle: %s, the edge counts as inside', (area, expected) => {
    expect(isInside(area, triangle)).toBe(expected);
  });

  it('accepts a panel touching the corners of a rectangle', () => {
    expect(isInside({ x: 0, y: 0, width: 10000, height: 5000 }, rectangle)).toBe(true);
    expect(isInside({ x: 0, y: 0, width: 10001, height: 5000 }, rectangle)).toBe(false);
  });
});

describe('conflicts', () => {
  const outlines = new Map([
    ['south', rectangle],
    ['north', rectangle],
  ]);
  const area: Area = { x: 0, y: 0, width: 1000, height: 1000 };

  it('finds panels that overlap others on the same roof face or are not on their roof', () => {
    const found = conflicts(
      [
        { roofFaceId: 'south', area },
        { roofFaceId: 'south', area: { ...area, x: 999 } },
        { roofFaceId: 'south', area: { ...area, x: 2000 } },
        { roofFaceId: 'north', area },
        { roofFaceId: 'north', area: { ...area, x: 9001 } },
        { roofFaceId: 'north', area: undefined },
      ],
      outlines,
    );

    expect([...found]).toEqual([0, 1, 4]);
  });
});

describe('snap', () => {
  it.each([
    [0, 0],
    [24, 0],
    [25, 50],
    [1274, 1250],
    [-30, 0],
    [123_456, 100_000],
  ])('%i → %i', (mm, expected) => {
    expect(snap(mm)).toBe(expected);
  });
});

describe('centeredAt and turned', () => {
  it('centers an area on a point, on the grid', () => {
    expect(centeredAt({ x: 1010, y: 2000 }, 1100, 1750)).toEqual({ x: 450, y: 1150 });
  });

  it('turns an area around its center', () => {
    expect(turned({ x: 1000, y: 1000, width: 1100, height: 1700 })).toEqual({ x: 700, y: 1300 });
  });
});

describe('freeSpot', () => {
  it('starts at the eave on the left', () => {
    expect(freeSpot(rectangle, [], 1100, 1750)).toEqual({ x: 0, y: 0 });
  });

  it('continues next to and then above occupied areas', () => {
    expect(freeSpot(rectangle, [{ x: 0, y: 0, width: 9000, height: 1000 }], 1100, 1750)).toEqual({
      x: 0,
      y: 1000,
    });
    expect(freeSpot(rectangle, [{ x: 0, y: 0, width: 1100, height: 1750 }], 1100, 1750)).toEqual({
      x: 1100,
      y: 0,
    });
  });

  it('keeps away from sloped edges and finds nothing if nothing fits', () => {
    expect(freeSpot(triangle, [], 1000, 2500)).toEqual({ x: 2000, y: 0 });
    expect(freeSpot(triangle, [], 1000, 5001)).toBeUndefined();
  });
});

describe('dimensions', () => {
  it('measures every edge and labels it outside', () => {
    const found = dimensions(triangle, 100);

    expectClose(
      found.map((d) => d.lengthMm),
      [8000, Math.hypot(4000, 5000), Math.hypot(4000, 5000)],
    );
    expectClose([found[0]?.label.x ?? NaN, found[0]?.label.y ?? NaN], [4000, -100]);
    // The left edge: outside is to the left and up
    expect(found[2]?.label.x).toBeLessThan(2000);
  });
});
