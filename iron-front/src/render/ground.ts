// The ground: world heights from the real elevation, shared by the terrain mesh, the borders and rivers laid on it,
// the armies, cities and trees standing on it, and picking.
import * as THREE from 'three';
import { MAP_H, MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, WRAPS, worldToPx, type MapData } from '../map/world';

/** World units per metre of elevation: about ×7 exaggeration, so ranges read at map scale. */
export const V_SCALE = 0.00007;
/** Dry land always stands a little above the sea. */
export const LAND_LIFT = 0.004;
/** Terrain grid: one vertex every this many map pixels. */
export const STEP = 4;

let map: MapData;
let gw = 0, gh = 0;
let grid: Float32Array;

/** Signed distance to the coast in map pixels (positive on land). */
export function coastDistance(px: number, py: number) {
  const x = Math.min(map.coastW - 1, Math.max(0, Math.floor((px / MAP_W) * map.coastW)));
  const y = Math.min(map.coastH - 1, Math.max(0, Math.floor((py / MAP_H) * map.coastH)));
  return (map.coast[(y * map.coastW + x) * 2] - 128) / 16;
}

function heightTexel(x: number, y: number) {
  x = WRAPS ? ((x % map.heightW) + map.heightW) % map.heightW : Math.max(0, Math.min(map.heightW - 1, x));
  y = Math.max(0, Math.min(map.heightH - 1, y));
  return map.heights[y * map.heightW + x];
}

/** Bilinear elevation in metres at map pixel coordinates. */
export function elevation(px: number, py: number) {
  const s = map.width / map.heightW;
  const hx = px / s - 0.5, hy = py / s - 0.5;
  const x0 = Math.floor(hx), y0 = Math.floor(hy);
  const fx = hx - x0, fy = hy - y0;
  const a = heightTexel(x0, y0), b = heightTexel(x0 + 1, y0), c = heightTexel(x0, y0 + 1), d = heightTexel(x0 + 1, y0 + 1);
  return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
}

/** Build the vertex grid the terrain mesh is made of (world y per vertex). */
export function initGround(m: MapData) {
  map = m;
  gw = MAP_W / STEP + 1;
  gh = Math.ceil(MAP_H / STEP) + 1;
  grid = new Float32Array(gw * gh);
  for (let j = 0; j < gh; j++)
    for (let i = 0; i < gw; i++) {
      const px = Math.min(i * STEP, MAP_W - 0.01), py = Math.min(j * STEP, MAP_H - 1);
      let h = 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) h += elevation(px + dx * 1.5, py + dy * 1.5);
      h /= 9;
      const sd = coastDistance(px, py);
      let y: number;
      if (sd >= 0) y = Math.max(0, h) * V_SCALE + LAND_LIFT * Math.min(1, sd / 2 + 0.5);
      else y = -0.02; // the sea (and lakes) lie flat; the shader draws the water
      grid[j * gw + i] = y;
    }
  return { gw, gh, grid };
}

/** World height of the ground at map pixel coordinates (wraps east–west on a world map). */
export function groundY(px: number, py: number) {
  const gx = px / STEP, gy = Math.max(0, Math.min(gh - 1.001, py / STEP));
  let x0 = Math.floor(gx);
  const y0 = Math.floor(gy);
  const fx = gx - x0, fy = gy - y0;
  const col = (x: number) => (WRAPS ? ((x % (gw - 1)) + (gw - 1)) % (gw - 1) : Math.max(0, Math.min(gw - 1, x)));
  const x1 = col(x0 + 1);
  x0 = col(x0);
  const a = grid[y0 * gw + x0], b = grid[y0 * gw + x1], c = grid[(y0 + 1) * gw + x0], d = grid[(y0 + 1) * gw + x1];
  return Math.max(0, (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy);
}

/** World height under a world (x, z). */
export function groundAt(x: number, z: number) {
  const [px, py] = worldToPx(x, z);
  return groundY(px, py);
}

/** Intersect a ray with the ground by marching, then bisecting. Returns the world point or null. */
export function raycastGround(ray: THREE.Ray): THREE.Vector3 | null {
  const top = 0.6;
  if (Math.abs(ray.direction.y) < 1e-6) return null;
  let t0 = (top - ray.origin.y) / ray.direction.y;
  const t1 = (-0.001 - ray.origin.y) / ray.direction.y;
  if (t1 < 0) return null;
  t0 = Math.max(0, t0);
  const step = Math.max(0.01, (t1 - t0) / 300);
  const p = new THREE.Vector3();
  let prev = t0;
  for (let t = t0; t <= t1 + step; t += step) {
    ray.at(t, p);
    if (p.y <= groundAt(p.x, p.z)) {
      let lo = prev, hi = t;
      for (let k = 0; k < 18; k++) {
        const mid = (lo + hi) / 2;
        ray.at(mid, p);
        if (p.y <= groundAt(p.x, p.z)) hi = mid;
        else lo = mid;
      }
      return ray.at(hi, new THREE.Vector3());
    }
    prev = t;
  }
  return ray.at(t1, new THREE.Vector3());
}

export const worldSize = () => ({ w: WORLD_W, h: WORLD_H, perPx: WORLD_PER_PX });

/** The vertex grid of the terrain (world y per vertex, one every STEP map pixels), for layers that stand on it. */
export const groundGrid = () => ({ gw, gh, grid });
