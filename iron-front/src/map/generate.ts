// Builds the province bitmap and everything derived from it (adjacency, borders,
// coast distance field, prop sample points) from real coastlines + authored seeds.
//
// Provinces are grown from their seed city with a noisy weighted flood fill that is
// confined to the modern country the seed sits in. Modern borders therefore act as
// "walls" (most colonial / old borders survive as modern ones), while historical
// borders that no longer exist emerge from which power owns which seed.

import { feature } from 'topojson-client';
import type { Topology, GeometryCollection } from 'topojson-specification';
import { MAP_W, MAP_H, project } from './projection';
import { fillPolygon } from './rasterize';

export interface SeedPoint {
  lon: number;
  lat: number;
}

export interface GenProvince {
  id: number;
  seedX: number;
  seedY: number;
  snapDist: number;
  region: string;
  area: number;
  cx: number;
  cy: number;
  poleX: number;
  poleY: number;
  minX: number;
  minY: number;
  maxX: number;
  maxY: number;
  coastal: boolean;
  waterBodies: number[];
  neighbors: number[];
  straits: number[];
  samples: Float32Array;
}

export interface GenBorder {
  a: number;
  b: number;
  pts: Float32Array; // x,y pairs in map pixels
}

export interface MapData {
  width: number;
  height: number;
  ids: Uint16Array; // province id per pixel (0 = water or unclaimed land)
  renderIds: Uint16Array; // ids dilated a few pixels into the sea (for coastline anti-aliasing)
  land: Uint8Array;
  coast: Uint8Array; // RG: signed coast distance (128 = coastline), sea depth
  provinces: GenProvince[]; // index = id, [0] is a dummy
  borders: GenBorder[];
  oceanBody: number;
  warnings: string[];
  timings: Record<string, number>;
}

type Progress = (stage: string) => void;

const W = MAP_W;
const H = MAP_H;

function hash2(x: number, y: number, seed: number): number {
  let h = (x * 374761393 + y * 668265263 + seed * 2147483647) | 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  h ^= h >>> 16;
  return (h >>> 0) / 4294967296;
}

function valueNoise(x: number, y: number, seed: number): number {
  const xi = Math.floor(x), yi = Math.floor(y);
  const fx = x - xi, fy = y - yi;
  const sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
  const a = hash2(xi, yi, seed), b = hash2(xi + 1, yi, seed);
  const c = hash2(xi, yi + 1, seed), d = hash2(xi + 1, yi + 1, seed);
  return a + (b - a) * sx + (c - a) * sy + (a - b - c + d) * sx * sy;
}

function mulberry32(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

class BucketQueue {
  buckets: Int32Array[];
  sizes: Int32Array;
  total = 0;
  constructor(n: number) {
    this.buckets = Array.from({ length: n }, () => new Int32Array(4096));
    this.sizes = new Int32Array(n);
  }
  push(b: number, v: number) {
    let arr = this.buckets[b];
    if (this.sizes[b] === arr.length) {
      const bigger = new Int32Array(arr.length * 2);
      bigger.set(arr);
      this.buckets[b] = arr = bigger;
    }
    arr[this.sizes[b]++] = v;
    this.total++;
  }
  pop(b: number): number {
    this.total--;
    return this.buckets[b][--this.sizes[b]];
  }
}

class IntQueue {
  data: Int32Array;
  head = 0;
  tail = 0;
  constructor(cap = 1 << 16) {
    this.data = new Int32Array(cap);
  }
  push(v: number) {
    if (this.tail === this.data.length) {
      if (this.head > this.data.length / 2) {
        this.data.copyWithin(0, this.head, this.tail);
        this.tail -= this.head;
        this.head = 0;
      } else {
        const bigger = new Int32Array(this.data.length * 2);
        bigger.set(this.data);
        this.data = bigger;
      }
    }
    this.data[this.tail++] = v;
  }
  shift(): number {
    return this.data[this.head++];
  }
  get length() {
    return this.tail - this.head;
  }
  clear() {
    this.head = this.tail = 0;
  }
}

/** Two-pass chamfer distance transform (weights 10/14). Distance to the nearest source pixel, ×10. */
function chamfer(isSource: Uint8Array): Uint16Array {
  const INF = 65000;
  const d = new Uint16Array(W * H);
  for (let i = 0; i < W * H; i++) d[i] = isSource[i] ? 0 : INF;
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      let v = d[i];
      if (v === 0) continue;
      if (x > 0 && d[i - 1] + 10 < v) v = d[i - 1] + 10;
      if (y > 0) {
        const u = i - W;
        if (d[u] + 10 < v) v = d[u] + 10;
        if (x > 0 && d[u - 1] + 14 < v) v = d[u - 1] + 14;
        if (x < W - 1 && d[u + 1] + 14 < v) v = d[u + 1] + 14;
      }
      d[i] = v;
    }
  }
  for (let y = H - 1; y >= 0; y--) {
    for (let x = W - 1; x >= 0; x--) {
      const i = y * W + x;
      let v = d[i];
      if (v === 0) continue;
      if (x < W - 1 && d[i + 1] + 10 < v) v = d[i + 1] + 10;
      if (y < H - 1) {
        const u = i + W;
        if (d[u] + 10 < v) v = d[u] + 10;
        if (x < W - 1 && d[u + 1] + 14 < v) v = d[u + 1] + 14;
        if (x > 0 && d[u - 1] + 14 < v) v = d[u - 1] + 14;
      }
      d[i] = v;
    }
  }
  return d;
}

// --- border polyline helpers -------------------------------------------------

function smoothPolyline(pts: number[], closed: boolean): number[] {
  // 1. staircase → midpoints (turns pixel steps into diagonals)
  const n = pts.length / 2;
  if (n < 2) return pts;
  let out: number[] = [];
  if (closed) {
    for (let i = 0; i < n; i++) {
      const j = (i + 1) % n;
      out.push((pts[i * 2] + pts[j * 2]) / 2, (pts[i * 2 + 1] + pts[j * 2 + 1]) / 2);
    }
  } else {
    out.push(pts[0], pts[1]);
    for (let i = 0; i < n - 1; i++) {
      out.push((pts[i * 2] + pts[i * 2 + 2]) / 2, (pts[i * 2 + 1] + pts[i * 2 + 3]) / 2);
    }
    out.push(pts[(n - 1) * 2], pts[(n - 1) * 2 + 1]);
  }
  // 2. one Chaikin pass
  const m = out.length / 2;
  if (m >= 3) {
    const c: number[] = [];
    if (!closed) c.push(out[0], out[1]);
    const segs = closed ? m : m - 1;
    for (let i = 0; i < segs; i++) {
      const j = (i + 1) % m;
      const ax = out[i * 2], ay = out[i * 2 + 1], bx = out[j * 2], by = out[j * 2 + 1];
      c.push(ax * 0.75 + bx * 0.25, ay * 0.75 + by * 0.25, ax * 0.25 + bx * 0.75, ay * 0.25 + by * 0.75);
    }
    if (!closed) c.push(out[(m - 1) * 2], out[(m - 1) * 2 + 1]);
    out = c;
  }
  return simplify(out, closed ? 0.12 : 0.12, closed);
}

function simplify(pts: number[], eps: number, closed: boolean): number[] {
  const n = pts.length / 2;
  if (n <= 3) return pts;
  const keep = new Uint8Array(n);
  keep[0] = 1;
  keep[n - 1] = 1;
  const stack: number[] = [0, n - 1];
  const eps2 = eps * eps;
  while (stack.length) {
    const b = stack.pop()!;
    const a = stack.pop()!;
    const ax = pts[a * 2], ay = pts[a * 2 + 1], bx = pts[b * 2], by = pts[b * 2 + 1];
    const dx = bx - ax, dy = by - ay;
    const len2 = dx * dx + dy * dy || 1e-9;
    let best = -1, bestD = eps2;
    for (let i = a + 1; i < b; i++) {
      const px = pts[i * 2] - ax, py = pts[i * 2 + 1] - ay;
      const t = Math.max(0, Math.min(1, (px * dx + py * dy) / len2));
      const ex = px - t * dx, ey = py - t * dy;
      const d2 = ex * ex + ey * ey;
      if (d2 > bestD) {
        bestD = d2;
        best = i;
      }
    }
    if (best >= 0) {
      keep[best] = 1;
      stack.push(a, best, best, b);
    }
  }
  const out: number[] = [];
  for (let i = 0; i < n; i++) if (keep[i]) out.push(pts[i * 2], pts[i * 2 + 1]);
  if (closed) out.push(out[0], out[1]);
  return out;
}

// -----------------------------------------------------------------------------

export function generateMap(
  topology: Topology,
  seeds: SeedPoint[],
  onProgress: Progress = () => {},
  rngSeed = 1900,
): MapData {
  const timings: Record<string, number> = {};
  const warnings: string[] = [];
  let t0 = performance.now();
  const mark = (name: string) => {
    const t = performance.now();
    timings[name] = Math.round(t - t0);
    t0 = t;
  };
  const N = W * H;

  // 1. rasterize modern countries → region index (1-based)
  onProgress('Charting coastlines');
  const countries = feature(topology, topology.objects.countries as GeometryCollection) as unknown as {
    features: { properties: { name: string }; geometry: { type: string; coordinates: any } | null }[];
  };
  const region = new Uint8Array(N);
  const regionNames: string[] = [''];
  countries.features.forEach((f, idx) => {
    regionNames.push(f.properties.name);
    const g = f.geometry;
    if (!g) return;
    const polys: number[][][][] = g.type === 'Polygon' ? [g.coordinates] : g.coordinates;
    for (const poly of polys) {
      // Unwrap longitudes so rings that jump across the antimeridian stay continuous,
      // then also draw shifted copies for whatever spills past the map edge.
      let minX = Infinity, maxX = -Infinity;
      const rings = poly.map((ring) => {
        const flat = new Float64Array(ring.length * 2);
        let shift = 0;
        let prevLon = ring[0][0];
        for (let i = 0; i < ring.length; i++) {
          const lon = ring[i][0];
          if (i > 0) {
            if (lon - prevLon > 180) shift -= 360;
            else if (lon - prevLon < -180) shift += 360;
          }
          prevLon = lon;
          const [x, y] = project(lon + shift, ring[i][1]);
          flat[i * 2] = x;
          flat[i * 2 + 1] = y;
          if (x < minX) minX = x;
          if (x > maxX) maxX = x;
        }
        return flat;
      });
      fillPolygon(rings, W, H, region, idx + 1);
      for (const off of [-W, W]) {
        if ((off > 0 && minX >= 0) || (off < 0 && maxX <= W)) continue;
        const shifted = rings.map((r) => {
          const s = new Float64Array(r);
          for (let i = 0; i < s.length; i += 2) s[i] += off;
          return s;
        });
        fillPolygon(shifted, W, H, region, idx + 1);
      }
    }
  });
  const land = new Uint8Array(N);
  for (let i = 0; i < N; i++) land[i] = region[i] > 0 ? 1 : 0;
  mark('rasterize');

  // 2. noisy step costs so province borders wiggle naturally
  onProgress('Surveying terrain');
  const costO = new Uint8Array(N);
  const costD = new Uint8Array(N);
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      if (!land[i]) continue;
      const n = 0.6 * valueNoise(x / 22, y / 22, rngSeed) + 0.4 * valueNoise(x / 8, y / 8, rngSeed + 7);
      const f = 0.55 + 0.9 * n;
      costO[i] = Math.max(1, Math.round(10 * f));
      costD[i] = Math.max(1, Math.round(14 * f));
    }
  }
  mark('noise');

  // 3. place seeds
  const P = seeds.length + 1;
  const owner = new Uint16Array(N);
  const dist = new Uint32Array(N).fill(0xffffffff);
  const provRegion = new Uint8Array(P);
  const seedPix = new Int32Array(P).fill(-1);
  const snapDist = new Float32Array(P);
  for (let s = 0; s < seeds.length; s++) {
    const id = s + 1;
    const [fx, fy] = project(seeds[s].lon, seeds[s].lat);
    let sx = Math.min(W - 1, Math.max(0, Math.floor(fx)));
    let sy = Math.min(H - 1, Math.max(0, Math.floor(fy)));
    let found = -1;
    if (land[sy * W + sx] && !owner[sy * W + sx]) found = sy * W + sx;
    else {
      let bestD = Infinity;
      for (let r = 1; r <= 14 && found < 0; r++) {
        for (let dy = -r; dy <= r; dy++) {
          for (let dx = -r; dx <= r; dx++) {
            if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
            const x = (sx + dx + W) % W, y = sy + dy;
            if (y < 0 || y >= H) continue;
            const i = y * W + x;
            if (!land[i] || owner[i]) continue;
            const d = dx * dx + dy * dy;
            if (d < bestD) {
              bestD = d;
              found = i;
            }
          }
        }
      }
    }
    if (found < 0) {
      warnings.push(`seed ${id} (${seeds[s].lat},${seeds[s].lon}) found no land nearby`);
      continue;
    }
    snapDist[id] = Math.hypot((found % W) - sx, Math.floor(found / W) - sy);
    seedPix[id] = found;
    owner[found] = id;
    dist[found] = 0;
    provRegion[id] = region[found];
  }

  const dxs = [-1, 1, 0, 0, -1, 1, -1, 1];
  const dys = [0, 0, -1, 1, -1, -1, 1, 1];

  const flood = (starts: number[], constrained: boolean) => {
    const B = 64;
    const q = new BucketQueue(B);
    for (const s of starts) q.push(dist[s] & (B - 1), s);
    let d = 0;
    let guard = 0;
    while (q.total > 0 && guard < 1e8) {
      const b = d & (B - 1);
      while (q.sizes[b] > 0) {
        const p = q.pop(b);
        if (dist[p] !== d) continue;
        const id = owner[p];
        const reg = provRegion[id];
        const x = p % W;
        const y = (p - x) / W;
        for (let k = 0; k < 8; k++) {
          const ny = y + dys[k];
          if (ny < 0 || ny >= H) continue;
          let nx = x + dxs[k];
          if (nx < 0) nx += W;
          else if (nx >= W) nx -= W;
          const n = ny * W + nx;
          if (!land[n]) continue;
          if (constrained && region[n] !== reg) continue;
          const nd = d + (k < 4 ? costO[n] : costD[n]);
          if (nd < dist[n]) {
            dist[n] = nd;
            owner[n] = id;
            q.push(nd & (B - 1), n);
          }
        }
      }
      d++;
      guard++;
    }
  };

  onProgress('Drawing provinces');
  const starts: number[] = [];
  for (let id = 1; id < P; id++) if (seedPix[id] >= 0) starts.push(seedPix[id]);
  flood(starts, true);
  mark('flood1');

  // pass 2: countries without seeds are split among neighbouring provinces
  const starts2: number[] = [];
  for (let i = 0; i < N; i++) {
    if (!land[i]) continue;
    if (owner[i]) {
      dist[i] = 0;
    } else dist[i] = 0xffffffff;
  }
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      if (!owner[i]) continue;
      let touches = false;
      for (let k = 0; k < 4 && !touches; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) continue;
        const nx = (x + dxs[k] + W) % W;
        const n = ny * W + nx;
        if (land[n] && !owner[n]) touches = true;
      }
      if (touches) starts2.push(i);
    }
  }
  flood(starts2, false);
  mark('flood2');

  // pass 3: nearby unseeded islands join the closest province across the water
  onProgress('Charting islands');
  {
    const R = 22;
    const stamp = new Int32Array(N);
    const wd = new Uint8Array(N);
    const wsrc = new Uint16Array(N);
    let frontier: number[] = [];
    for (let i = 0; i < N; i++) {
      if (!owner[i]) continue;
      const x = i % W, y = (i - x) / W;
      for (let k = 0; k < 4; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) continue;
        const n = ny * W + ((x + dxs[k] + W) % W);
        if (!land[n]) {
          frontier.push(i);
          break;
        }
      }
    }
    const q = new IntQueue(1 << 20);
    const comp = new IntQueue(1 << 12);
    for (let iter = 1; iter <= 80 && frontier.length; iter++) {
      q.clear();
      for (const p of frontier) q.push(p);
      const next: number[] = [];
      while (q.length) {
        const p = q.shift();
        const src = land[p] ? owner[p] : wsrc[p];
        const dcur = land[p] ? 0 : wd[p];
        const x = p % W, y = (p - x) / W;
        for (let k = 0; k < 4; k++) {
          const ny = y + dys[k];
          if (ny < 0 || ny >= H) continue;
          const n = ny * W + ((x + dxs[k] + W) % W);
          if (!land[n]) {
            if (stamp[n] !== iter && dcur + 1 <= R) {
              stamp[n] = iter;
              wd[n] = dcur + 1;
              wsrc[n] = src;
              q.push(n);
            }
          } else if (!owner[n]) {
            // claim the whole unowned island
            comp.clear();
            comp.push(n);
            owner[n] = src;
            while (comp.length) {
              const c = comp.shift();
              const cx = c % W, cy = (c - cx) / W;
              let coastalPix = false;
              for (let kk = 0; kk < 8; kk++) {
                const my = cy + dys[kk];
                if (my < 0 || my >= H) continue;
                const m = my * W + ((cx + dxs[kk] + W) % W);
                if (land[m]) {
                  if (!owner[m]) {
                    owner[m] = src;
                    comp.push(m);
                  }
                } else if (kk < 4) coastalPix = true;
              }
              if (coastalPix) next.push(c);
            }
          }
        }
      }
      frontier = next;
    }
  }
  mark('islands');

  // 4. province stats
  onProgress('Measuring provinces');
  const area = new Float64Array(P);
  const sumDX = new Float64Array(P);
  const sumY = new Float64Array(P);
  const minX = new Float64Array(P).fill(Infinity);
  const minY = new Float64Array(P).fill(Infinity);
  const maxX = new Float64Array(P).fill(-Infinity);
  const maxY = new Float64Array(P).fill(-Infinity);
  const coastal = new Uint8Array(P);
  const boundary = new Uint8Array(N);
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      const id = owner[i];
      if (!land[i]) {
        boundary[i] = 1;
        continue;
      }
      if (!id) {
        boundary[i] = 1;
        continue;
      }
      area[id]++;
      const sx = seedPix[id] % W;
      let dx = x - sx;
      if (dx > W / 2) dx -= W;
      else if (dx < -W / 2) dx += W;
      sumDX[id] += dx;
      sumY[id] += y;
      if (x < minX[id]) minX[id] = x;
      if (x > maxX[id]) maxX[id] = x;
      if (y < minY[id]) minY[id] = y;
      if (y > maxY[id]) maxY[id] = y;
      for (let k = 0; k < 4; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) {
          boundary[i] = 1;
          continue;
        }
        const n = ny * W + ((x + dxs[k] + W) % W);
        if (owner[n] !== id) boundary[i] = 1;
        if (!land[n]) coastal[id] = 1;
      }
    }
  }
  const inner = chamfer(boundary);
  const poleBest = new Int32Array(P).fill(-1);
  const poleVal = new Int32Array(P).fill(-1);
  for (let i = 0; i < N; i++) {
    const id = owner[i];
    if (!id || !land[i]) continue;
    if (inner[i] > poleVal[id]) {
      poleVal[id] = inner[i];
      poleBest[id] = i;
    }
  }
  mark('stats');

  // 5. coast distance field
  onProgress('Filling the oceans');
  const water = new Uint8Array(N);
  for (let i = 0; i < N; i++) water[i] = land[i] ? 0 : 1;
  const toWater = chamfer(water);
  const toLand = chamfer(land);
  const coast = new Uint8Array(N * 2);
  for (let i = 0; i < N; i++) {
    let s: number;
    if (land[i]) s = toWater[i] / 10 - 0.5;
    else s = -(toLand[i] / 10 - 0.5);
    coast[i * 2] = Math.max(0, Math.min(255, Math.round(128 + s * 16)));
    coast[i * 2 + 1] = land[i] ? 0 : Math.min(255, Math.round((toLand[i] / 10) * 3));
  }
  mark('sdf');

  // 6. ids dilated into water for coastline shading
  const renderIds = new Uint16Array(owner);
  {
    const q = new IntQueue(1 << 20);
    const depth = new Uint8Array(N);
    for (let i = 0; i < N; i++) if (land[i]) q.push(i);
    while (q.length) {
      const p = q.shift();
      if (depth[p] >= 6) continue;
      const x = p % W, y = (p - x) / W;
      for (let k = 0; k < 4; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) continue;
        const n = ny * W + ((x + dxs[k] + W) % W);
        if (land[n] || depth[n]) continue;
        depth[n] = depth[p] + 1;
        renderIds[n] = renderIds[p];
        q.push(n);
      }
    }
  }
  mark('dilate');

  // 7. adjacency + border edges
  onProgress('Tracing borders');
  const pairEdges = new Map<number, number[]>();
  const adjLen = new Map<number, number>();
  const CW = W + 1;
  const addEdge = (a: number, b: number, c0: number, c1: number) => {
    const lo = a < b ? a : b, hi = a < b ? b : a;
    const key = lo * 65536 + hi;
    let arr = pairEdges.get(key);
    if (!arr) pairEdges.set(key, (arr = []));
    arr.push(c0, c1);
  };
  const addAdj = (a: number, b: number) => {
    if (!a || !b) return;
    const lo = a < b ? a : b, hi = a < b ? b : a;
    const key = lo * 65536 + hi;
    adjLen.set(key, (adjLen.get(key) || 0) + 1);
  };
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      if (!land[i]) continue;
      const a = owner[i];
      if (x < W - 1) {
        const j = i + 1;
        if (land[j] && owner[j] !== a) {
          addEdge(a, owner[j], y * CW + x + 1, (y + 1) * CW + x + 1);
          addAdj(a, owner[j]);
        }
      } else {
        const j = y * W; // seam wrap: adjacency only
        if (land[j] && owner[j] !== a) addAdj(a, owner[j]);
      }
      if (y < H - 1) {
        const j = i + W;
        if (land[j] && owner[j] !== a) {
          addEdge(a, owner[j], (y + 1) * CW + x, (y + 1) * CW + x + 1);
          addAdj(a, owner[j]);
        }
      }
    }
  }

  const borders: GenBorder[] = [];
  for (const [key, edges] of pairEdges) {
    const a = Math.floor(key / 65536), b = key % 65536;
    const m = edges.length / 2;
    const adj = new Map<number, number[]>();
    for (let e = 0; e < m; e++) {
      for (const c of [edges[e * 2], edges[e * 2 + 1]]) {
        let l = adj.get(c);
        if (!l) adj.set(c, (l = []));
        l.push(e);
      }
    }
    const used = new Uint8Array(m);
    const walk = (start: number, firstEdge: number): { pts: number[]; closed: boolean } => {
      const pts: number[] = [start % CW, Math.floor(start / CW)];
      let cur = start;
      let e = firstEdge;
      for (;;) {
        used[e] = 1;
        const nextC = edges[e * 2] === cur ? edges[e * 2 + 1] : edges[e * 2];
        pts.push(nextC % CW, Math.floor(nextC / CW));
        cur = nextC;
        if (cur === start) return { pts, closed: true };
        const l = adj.get(cur)!;
        if (l.length !== 2) break;
        const ne = used[l[0]] ? l[1] : l[0];
        if (used[ne]) break;
        e = ne;
      }
      return { pts, closed: false };
    };
    const emit = (r: { pts: number[]; closed: boolean }) => {
      let pts = r.pts;
      if (r.closed) pts = pts.slice(0, pts.length - 2);
      const sm = smoothPolyline(pts, r.closed);
      if (sm.length >= 4) borders.push({ a, b, pts: new Float32Array(sm) });
    };
    for (const [c, l] of adj) {
      if (l.length === 2) continue;
      for (const e of l) if (!used[e]) emit(walk(c, e));
    }
    for (let e = 0; e < m; e++) {
      if (used[e]) continue;
      emit(walk(edges[e * 2], e));
    }
  }
  mark('borders');

  // 8. water bodies + straits
  onProgress('Mapping sea lanes');
  const body = new Int32Array(N).fill(-1);
  const bodySizes: number[] = [];
  {
    const q = new IntQueue(1 << 20);
    for (let i = 0; i < N; i++) {
      if (land[i] || body[i] >= 0) continue;
      const id = bodySizes.length;
      let size = 0;
      body[i] = id;
      q.clear();
      q.push(i);
      while (q.length) {
        const p = q.shift();
        size++;
        const x = p % W, y = (p - x) / W;
        for (let k = 0; k < 4; k++) {
          const ny = y + dys[k];
          if (ny < 0 || ny >= H) continue;
          const n = ny * W + ((x + dxs[k] + W) % W);
          if (land[n] || body[n] >= 0) continue;
          body[n] = id;
          q.push(n);
        }
      }
      bodySizes.push(size);
    }
  }
  let oceanBody = 0;
  for (let b = 1; b < bodySizes.length; b++) if (bodySizes[b] > bodySizes[oceanBody]) oceanBody = b;
  const provBodies: Set<number>[] = Array.from({ length: P }, () => new Set<number>());
  for (let i = 0; i < N; i++) {
    const id = owner[i];
    if (!id) continue;
    const x = i % W, y = (i - x) / W;
    for (let k = 0; k < 4; k++) {
      const ny = y + dys[k];
      if (ny < 0 || ny >= H) continue;
      const n = ny * W + ((x + dxs[k] + W) % W);
      if (!land[n] && bodySizes[body[n]] >= 400) provBodies[id].add(body[n]);
    }
  }

  const straitSet = new Set<number>();
  {
    const R = 12;
    const wd = new Uint8Array(N);
    const wsrc = new Uint16Array(N);
    const q = new IntQueue(1 << 20);
    for (let i = 0; i < N; i++) {
      if (!owner[i]) continue;
      const x = i % W, y = (i - x) / W;
      for (let k = 0; k < 4; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) continue;
        const n = ny * W + ((x + dxs[k] + W) % W);
        if (!land[n] && !wsrc[n]) {
          wsrc[n] = owner[i];
          wd[n] = 1;
          q.push(n);
        }
      }
    }
    while (q.length) {
      const p = q.shift();
      const src = wsrc[p];
      const x = p % W, y = (p - x) / W;
      for (let k = 0; k < 4; k++) {
        const ny = y + dys[k];
        if (ny < 0 || ny >= H) continue;
        const n = ny * W + ((x + dxs[k] + W) % W);
        if (land[n]) {
          const o = owner[n];
          if (o && o !== src) {
            const lo = Math.min(o, src), hi = Math.max(o, src);
            straitSet.add(lo * 65536 + hi);
          }
        } else if (wsrc[n]) {
          const o = wsrc[n];
          if (o !== src && wd[n] + wd[p] <= R) {
            const lo = Math.min(o, src), hi = Math.max(o, src);
            straitSet.add(lo * 65536 + hi);
          }
        } else if (wd[p] < R) {
          wsrc[n] = src;
          wd[n] = wd[p] + 1;
          q.push(n);
        }
      }
    }
  }
  mark('water');

  // 9. prop sample points (reservoir sampling)
  const rng = mulberry32(rngSeed);
  const K = new Int32Array(P);
  for (let id = 1; id < P; id++) K[id] = Math.max(2, Math.min(80, Math.round(area[id] / 45)));
  const samp: Float32Array[] = Array.from({ length: P }, (_, id) => new Float32Array(K[id] * 2));
  const seen = new Int32Array(P);
  for (let i = 0; i < N; i++) {
    const id = owner[i];
    if (!id) continue;
    if (inner[i] < 10) continue; // keep props off the borders
    const c = seen[id]++;
    const x = (i % W) + rng(), y = Math.floor(i / W) + rng();
    if (c < K[id]) {
      samp[id][c * 2] = x;
      samp[id][c * 2 + 1] = y;
    } else {
      const r = Math.floor(rng() * (c + 1));
      if (r < K[id]) {
        samp[id][r * 2] = x;
        samp[id][r * 2 + 1] = y;
      }
    }
  }
  mark('samples');

  // 10. assemble
  const neighbors: number[][] = Array.from({ length: P }, () => []);
  for (const key of adjLen.keys()) {
    const a = Math.floor(key / 65536), b = key % 65536;
    neighbors[a].push(b);
    neighbors[b].push(a);
  }
  const straits: number[][] = Array.from({ length: P }, () => []);
  for (const key of straitSet) {
    if (adjLen.has(key)) continue;
    const a = Math.floor(key / 65536), b = key % 65536;
    straits[a].push(b);
    straits[b].push(a);
  }

  const provinces: GenProvince[] = [];
  for (let id = 0; id < P; id++) {
    const sp = seedPix[id];
    const ar = area[id];
    if (id > 0 && sp >= 0 && ar === 0) warnings.push(`province ${id} has no area`);
    if (id > 0 && sp < 0) warnings.push(`province ${id} was not placed`);
    const sx = sp >= 0 ? sp % W : 0;
    const sy = sp >= 0 ? Math.floor(sp / W) : 0;
    let cx = ar ? sx + sumDX[id] / ar : sx;
    cx = ((cx % W) + W) % W;
    const pb = poleBest[id];
    provinces.push({
      id,
      seedX: sx + 0.5,
      seedY: sy + 0.5,
      snapDist: snapDist[id],
      region: regionNames[provRegion[id]] || '',
      area: ar,
      cx: cx + 0.5,
      cy: ar ? sumY[id] / ar + 0.5 : sy + 0.5,
      poleX: pb >= 0 ? (pb % W) + 0.5 : sx + 0.5,
      poleY: pb >= 0 ? Math.floor(pb / W) + 0.5 : sy + 0.5,
      minX: minX[id],
      minY: minY[id],
      maxX: maxX[id],
      maxY: maxY[id],
      coastal: !!coastal[id],
      waterBodies: [...provBodies[id]],
      neighbors: neighbors[id].sort((x, y) => x - y),
      straits: straits[id].sort((x, y) => x - y),
      samples: samp[id].subarray(0, Math.min(K[id], seen[id]) * 2),
    });
  }

  return {
    width: W,
    height: H,
    ids: owner,
    renderIds,
    land,
    coast,
    provinces,
    borders,
    oceanBody,
    warnings,
    timings,
  };
}
