// Route geometry shared by the road network, the armies marching along it and the convoys at sea: the surveyed
// (or player-drawn) road between two provinces as a polyline with its running length, positions at any fraction of
// the way along it, and sea lanes around the coasts for troop transports.
import type { MapData } from '../map/world';
import { MAP_W, pairKey } from '../map/world';
import type { RoadLink } from '../types';

export interface Route {
  /** x, y pairs in map pixels, unwrapped (consecutive points never jump across the date line). */
  pts: Float32Array;
  /** Running length at each point (pixels). */
  cum: Float32Array;
  len: number;
}

let map: MapData;
const cache = new Map<number, Route>();
let custom = new Map<number, Float32Array>();
const seaCache = new Map<number, Route>();

export function initRoutes(m: MapData) {
  map = m;
}

/** Player-drawn shapes from the engine's road network (they replace the surveyed route). */
export function setCustomShapes(links: RoadLink[]) {
  const next = new Map<number, Float32Array>();
  for (const l of links) if (l[9]) next.set(pairKey(l[0], l[1]), new Float32Array(l[9]));
  let changed = next.size !== custom.size;
  if (!changed) for (const [k, v] of next) if (custom.get(k)?.length !== v.length) changed = true;
  custom = next;
  if (changed) cache.clear();
}

export function seat(id: number): [number, number] {
  const p = map.provinces[id];
  return p ? [p.seedX, p.seedY] : [0, 0];
}

/** A route from a flat list of map-pixel points (x, y pairs). */
export function routeFromPts(src: ArrayLike<number>): Route {
  return build(src);
}

function build(src: ArrayLike<number>): Route {
  const n = src.length / 2;
  const pts = new Float32Array(src.length);
  const cum = new Float32Array(n);
  let len = 0;
  for (let i = 0; i < n; i++) {
    let x = src[i * 2];
    const y = src[i * 2 + 1];
    if (i > 0) {
      const px = pts[(i - 1) * 2];
      if (x - px > MAP_W / 2) x -= MAP_W;
      else if (px - x > MAP_W / 2) x += MAP_W;
      len += Math.hypot(x - px, y - pts[(i - 1) * 2 + 1]);
    }
    pts[i * 2] = x;
    pts[i * 2 + 1] = y;
    cum[i] = len;
  }
  return { pts, cum, len: Math.max(len, 1e-3) };
}

function reversed(src: ArrayLike<number>) {
  const r = new Float32Array(src.length);
  for (let i = 0; i < src.length; i += 2) {
    r[i] = src[src.length - 2 - i];
    r[i + 1] = src[src.length - 1 - i];
  }
  return r;
}

/** The road from province a to province b (map pixels, starting at a's seat). */
export function route(a: number, b: number): Route {
  const key = a * 65536 + b;
  let r = cache.get(key);
  if (r) return r;
  const src = custom.get(pairKey(a, b)) ?? map.routes.get(pairKey(a, b));
  if (src && src.length >= 4) r = build(a < b ? src : reversed(src));
  else {
    const [ax, ay] = seat(a);
    const [bx, by] = seat(b);
    r = build([ax, ay, bx, by]);
  }
  cache.set(key, r);
  return r;
}

/** Point at fraction t (0–1) of the way along a route, and the direction of travel there. */
export function along(r: Route, t: number): { x: number; y: number; dx: number; dy: number } {
  const d = Math.max(0, Math.min(1, t)) * r.len;
  const n = r.cum.length;
  let lo = 0, hi = n - 1;
  while (hi - lo > 1) {
    const mid = (lo + hi) >> 1;
    if (r.cum[mid] <= d) lo = mid;
    else hi = mid;
  }
  const seg = r.cum[hi] - r.cum[lo] || 1;
  const f = Math.max(0, Math.min(1, (d - r.cum[lo]) / seg));
  const x0 = r.pts[lo * 2], y0 = r.pts[lo * 2 + 1], x1 = r.pts[hi * 2], y1 = r.pts[hi * 2 + 1];
  const dx = x1 - x0, dy = y1 - y0, l = Math.hypot(dx, dy) || 1;
  return { x: x0 + dx * f, y: y0 + dy * f, dx: dx / l, dy: dy / l };
}

/** The part of a route between two fractions, as a polyline. */
export function slice(r: Route, t0: number, t1: number): number[] {
  const out: number[] = [];
  const a = along(r, t0);
  out.push(a.x, a.y);
  const d0 = t0 * r.len, d1 = t1 * r.len;
  for (let i = 0; i < r.cum.length; i++) if (r.cum[i] > d0 && r.cum[i] < d1) out.push(r.pts[i * 2], r.pts[i * 2 + 1]);
  const b = along(r, t1);
  out.push(b.x, b.y);
  return out;
}

// ---- sea lanes --------------------------------------------------------------------------------------------

const SEA_STEP = 8;
let seaW = 0, seaH = 0;
let water: Uint8Array | null = null;

/** A coarse water grid from the coast field (1 = open sea), built on first use. */
function waterGrid() {
  if (water) return water;
  seaW = Math.floor(map.width / SEA_STEP);
  seaH = Math.floor(map.height / SEA_STEP);
  water = new Uint8Array(seaW * seaH);
  for (let y = 0; y < seaH; y++)
    for (let x = 0; x < seaW; x++) {
      const cx = Math.min(map.coastW - 1, Math.floor(((x + 0.5) * SEA_STEP * map.coastW) / map.width));
      const cy = Math.min(map.coastH - 1, Math.floor(((y + 0.5) * SEA_STEP * map.coastH) / map.height));
      const sd = (map.coast[(cy * map.coastW + cx) * 2] - 128) / 16;
      water[y * seaW + x] = sd < -0.6 ? 1 : 0;
    }
  return water;
}

function nearestWater(px: number, py: number): number {
  const w = waterGrid();
  const gx = Math.floor(px / SEA_STEP), gy = Math.floor(py / SEA_STEP);
  for (let r = 0; r < 12; r++)
    for (let dy = -r; dy <= r; dy++)
      for (let dx = -r; dx <= r; dx++) {
        if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
        const x = (((gx + dx) % seaW) + seaW) % seaW, y = gy + dy;
        if (y < 0 || y >= seaH) continue;
        if (w[y * seaW + x]) return y * seaW + x;
      }
  return -1;
}

/** A convoy's course from one coastal province to another, around the land (straight if no lane is found). */
export function seaRoute(from: number, to: number): Route {
  const key = from * 65536 + to;
  let r = seaCache.get(key);
  if (r) return r;
  const [ax, ay] = seat(from);
  const [bx, by] = seat(to);
  const w = waterGrid();
  const s = nearestWater(ax, ay), t = nearestWater(bx, by);
  let pts: number[] | null = null;
  if (s >= 0 && t >= 0) {
    const n = seaW * seaH;
    const cost = new Float32Array(n).fill(Infinity);
    const prev = new Int32Array(n).fill(-1);
    const open: number[] = [s];
    const key2 = new Float32Array(n).fill(Infinity);
    cost[s] = 0;
    const tx = t % seaW, ty = Math.floor(t / seaW);
    const heur = (i: number) => {
      let dx = Math.abs((i % seaW) - tx);
      if (dx > seaW / 2) dx = seaW - dx;
      return Math.hypot(dx, Math.floor(i / seaW) - ty);
    };
    key2[s] = heur(s);
    let found = false;
    let guard = 0;
    while (open.length && guard++ < 200000) {
      // small open lists: a linear scan is fine at this resolution
      let bi = 0;
      for (let i = 1; i < open.length; i++) if (key2[open[i]] < key2[open[bi]]) bi = i;
      const cur = open[bi];
      open[bi] = open[open.length - 1];
      open.pop();
      if (cur === t) { found = true; break; }
      const cx = cur % seaW, cy = Math.floor(cur / seaW);
      for (let dy = -1; dy <= 1; dy++)
        for (let dx = -1; dx <= 1; dx++) {
          if (!dx && !dy) continue;
          const nx = (cx + dx + seaW) % seaW, ny = cy + dy;
          if (ny < 0 || ny >= seaH) continue;
          const ni = ny * seaW + nx;
          if (!w[ni]) continue;
          const nc = cost[cur] + (dx && dy ? 1.414 : 1);
          if (nc >= cost[ni]) continue;
          if (cost[ni] === Infinity) open.push(ni);
          cost[ni] = nc;
          prev[ni] = cur;
          key2[ni] = nc + heur(ni);
        }
    }
    if (found) {
      const cells: number[] = [];
      for (let c = t; c >= 0; c = prev[c]) cells.push(c);
      cells.reverse();
      pts = [ax, ay];
      for (let i = 0; i < cells.length; i += 2) pts.push((cells[i] % seaW + 0.5) * SEA_STEP, (Math.floor(cells[i] / seaW) + 0.5) * SEA_STEP);
      pts.push(bx, by);
      // round the corners
      for (let pass = 0; pass < 2; pass++) {
        const o: number[] = [pts[0], pts[1]];
        for (let i = 0; i + 3 < pts.length; i += 2) {
          const x0 = pts[i], y0 = pts[i + 1];
          let x1 = pts[i + 2];
          const y1 = pts[i + 3];
          if (x1 - x0 > MAP_W / 2) x1 -= MAP_W;
          else if (x0 - x1 > MAP_W / 2) x1 += MAP_W;
          o.push(0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1, 0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1);
        }
        o.push(pts[pts.length - 2], pts[pts.length - 1]);
        pts = o;
      }
    }
  }
  r = build(pts ?? [ax, ay, bx, by]);
  seaCache.set(key, r);
  return r;
}
