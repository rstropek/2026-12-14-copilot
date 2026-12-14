# Houses

Hand-written 3D models, one JSON file per house. Read-only for the app.

- Lengths are integer millimeters. Right-handed axes: x → east, y → north, z → up; the ground is z = 0.
- A face lists vertex indexes counter-clockwise as seen from outside, so its normal points outward.
- Faces are flat and convex. Together they enclose the house (no floor face).
- **The first two vertices of a roof face are its eave, left to right as seen from outside.** This defines
  the 2D coordinate system of the roof face: origin = first vertex, x along the eave, y up the slope.
  On a flat roof, the south edge takes the role of the eave.
