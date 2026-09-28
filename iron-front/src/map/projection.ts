// Miller cylindrical projection onto a fixed-size pixel grid.
// The same grid is used for the province bitmap, the textures and the 3D map plane.

export const MAP_W = 4096;
export const LAT_TOP = 80;
export const LAT_BOTTOM = -58;

const DEG = Math.PI / 180;

export function millerY(latDeg: number): number {
  return 1.25 * Math.log(Math.tan(Math.PI / 4 + 0.4 * latDeg * DEG));
}

const Y_TOP = millerY(LAT_TOP);
const Y_BOTTOM = millerY(LAT_BOTTOM);

export const PX_PER_RAD = MAP_W / (2 * Math.PI);
export const MAP_H = Math.ceil(((Y_TOP - Y_BOTTOM) * PX_PER_RAD) / 2) * 2;

/** lon/lat (degrees) → map pixel coordinates (x right, y down). */
export function project(lon: number, lat: number): [number, number] {
  const x = ((lon + 180) / 360) * MAP_W;
  const y = (Y_TOP - millerY(Math.max(-89, Math.min(89, lat)))) * PX_PER_RAD;
  return [x, y];
}

/** map pixel coordinates → lon/lat (degrees). */
export function unproject(x: number, y: number): [number, number] {
  const lon = (x / MAP_W) * 360 - 180;
  const my = Y_TOP - y / PX_PER_RAD;
  const lat = (Math.atan(Math.exp(my / 1.25)) - Math.PI / 4) / 0.4 / DEG;
  return [lon, lat];
}

/** World units per map pixel for the 3D scene. */
export const WORLD_PER_PX = 0.1;
export const WORLD_W = MAP_W * WORLD_PER_PX;
export const WORLD_H = MAP_H * WORLD_PER_PX;

export function pxToWorld(x: number, y: number): [number, number] {
  return [x * WORLD_PER_PX - WORLD_W / 2, y * WORLD_PER_PX - WORLD_H / 2];
}

export function worldToPx(wx: number, wz: number): [number, number] {
  return [(wx + WORLD_W / 2) / WORLD_PER_PX, (wz + WORLD_H / 2) / WORLD_PER_PX];
}
