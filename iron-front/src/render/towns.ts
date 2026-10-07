// Every province's seat as a settlement where people can live: a village of a few houses, a market town, or a city of
// blocks around its landmark, in the building style of its region; the capital's palace; factory halls and smoking
// chimneys for each factory level; star-fort ramparts for its fortifications. In the open desert, the ice and the high
// mountains there is no town — only a small post by an oasis, a river or a harbour, or nothing at all. Towns keep a
// fixed physical size (they do not grow as the camera rises; from afar the place names carry them). Foreign cities
// are hidden except the capitals and great cities everyone knows; war and invasion half-reveal them (their industry
// and defences unknown until reconnaissance aircraft photograph them). All towns are merged into a few chunk meshes,
// so drawing the world's towns costs a handful of calls.
import * as THREE from 'three';
import type { View } from '../types';
import { MAP_W, WORLD_PER_PX, WORLD_W, latOfPx, lonOfPx, nearestCopy, pxToWorld, type MapData } from '../map/world';
import { groundY } from './ground';
import type { MapRenderer } from './MapRenderer';

const CHUNK = 256; // map pixels per chunk side

/** World units per town metre: a market town (~40 m across in its own frame) is ~0.14 world units, about 14 km. */
export const TOWN_SCALE = 0.0035;

/**
 * Can a town stand here? 0 = no settlement (open desert, ice, high mountains), 1 = a small post (an oasis, a river
 * crossing, a harbour, a mine), 2 = a village at most, 3 = anything. From the terrain, the coast, rivers and people.
 */
export function habitability(terrain: string, coastal: boolean, river: boolean, popK: number, meanHeight: number, res: string): number {
  const harsh = terrain === 'D' || terrain === 'T' || (terrain === 'M' && meanHeight > 2600);
  if (!harsh) return 3;
  if (popK >= 400) return 3;
  if (coastal || river || popK >= 120) return 2;
  if (res !== 'None' || popK >= 30) return 1;
  return 0;
}

function rng(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Latitude of a map row. */
export const latOf = latOfPx;

type TownStyle = 'europe' | 'mideast' | 'eastasia' | 'tropics' | 'americas';

function townStyle(lat: number, lon: number): TownStyle {
  if (lon > 95 && lat > 18) return 'eastasia';
  if (lon > -20 && lon < 65 && lat > 12 && lat < 40 && !(lon < 30 && lat > 36)) return 'mideast';
  if (Math.abs(lat) < 20) return 'tropics';
  if (lon < -30) return 'americas';
  return 'europe';
}

const WALLS: Record<TownStyle, string[]> = {
  europe: ['#e6dcc8', '#d9ccb1', '#cbb89a', '#efe7d6', '#bfa888'],
  americas: ['#e8e2d4', '#c8b8a0', '#b8a48c', '#d8d0c0'],
  mideast: ['#d8c49c', '#cdb58a', '#e2d2ae', '#c4a878'],
  eastasia: ['#d8d1c2', '#cbc2ae', '#bfb5a0', '#e2dbcc'],
  tropics: ['#d8c8a8', '#c8b088', '#e0d4b8'],
};
const ROOFS: Record<TownStyle, string[]> = {
  europe: ['#b8583c', '#a44a34', '#7a7c84', '#c0643e'],
  americas: ['#5a5654', '#7a4a3a', '#6a6a6e'],
  mideast: [],
  // grey clay tiles, weathered pale (dark slate reads as a black blot from above)
  eastasia: ['#80848c', '#737780', '#8c877d'],
  tropics: ['#8a6a40', '#7a5a36', '#9a7a4a'],
};

interface TownGeo {
  pos: number[];
  nrm: number[];
  col: number[];
  chimneys: number[];
  radius: number;
}

/**
 * A town in its own frame, in "town metres" (a house is 4–8 across). Size follows the population and development:
 * a village (dev 1–2) is a handful of houses, a city (dev 7+) a dense core of taller blocks.
 */
function buildTown(id: number, popK: number, dev: number, ind: number, fort: number, capital: boolean, style: TownStyle, hab = 3): TownGeo {
  if (hab <= 1) return buildPost(id, fort, style);
  if (hab === 2) { popK = Math.min(popK, 60); dev = Math.min(dev, 3); }
  const chimneys: number[] = [];
  const r = rng(id * 7919 + 13);
  const pos: number[] = [], nrm: number[] = [], col: number[] = [];
  const c = new THREE.Color();
  const tri = (a: number[], b: number[], d: number[], hex: string) => {
    const ab = new THREE.Vector3(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
    const ad = new THREE.Vector3(d[0] - a[0], d[1] - a[1], d[2] - a[2]);
    const n = ab.cross(ad).normalize();
    c.set(hex);
    for (const v of [a, b, d]) {
      pos.push(v[0], v[1], v[2]);
      nrm.push(n.x, n.y, n.z);
      col.push(c.r, c.g, c.b);
    }
  };
  const box = (x: number, z: number, w: number, d: number, h: number, rot: number, hex: string, y = 0) => {
    const cs = Math.cos(rot), sn = Math.sin(rot);
    const P = (lx: number, ly: number, lz: number) => [x + lx * cs + lz * sn, y + ly, z - lx * sn + lz * cs];
    const hw = w / 2, hd = d / 2;
    const v = [P(-hw, 0, -hd), P(hw, 0, -hd), P(hw, 0, hd), P(-hw, 0, hd), P(-hw, h, -hd), P(hw, h, -hd), P(hw, h, hd), P(-hw, h, hd)];
    const q = (a: number, b: number, cc: number, dd: number) => { tri(v[a], v[b], v[cc], hex); tri(v[a], v[cc], v[dd], hex); };
    q(4, 7, 6, 5);
    q(3, 2, 6, 7);
    q(1, 0, 4, 5);
    q(2, 1, 5, 6);
    q(0, 3, 7, 4);
  };
  const roof = (x: number, z: number, w: number, d: number, h: number, rot: number, y: number, hex: string) => {
    const cs = Math.cos(rot), sn = Math.sin(rot);
    const P = (lx: number, ly: number, lz: number) => [x + lx * cs + lz * sn, y + ly, z - lx * sn + lz * cs];
    const hw = w / 2 + 0.3, hd = d / 2 + 0.3;
    const a = P(-hw, 0, -hd), b = P(hw, 0, -hd), cc = P(hw, 0, hd), dd = P(-hw, 0, hd), r1 = P(-hw, h, 0), r2 = P(hw, h, 0);
    tri(dd, cc, r2, hex); tri(dd, r2, r1, hex);
    tri(b, a, r1, hex); tri(b, r1, r2, hex);
    tri(a, dd, r1, hex); tri(cc, b, r2, hex);
  };
  const walls = WALLS[style], roofs = ROOFS[style];
  const size = Math.sqrt(Math.max(20, popK)) ;
  const houses = Math.max(5, Math.min(46, Math.round(dev * 2.6 + size * 0.45 + (capital ? 10 : 0))));
  let radius = 8 + dev * 1.6 + size * 0.25 + (capital ? 6 : 0);
  // a Chinese prefectural seat: a square brick wall with gate towers and corner towers round a grid of streets and
  // courtyard houses, the drum tower at the crossing of the two great streets; suburbs outside the gates
  const walled = style === 'eastasia' && hab >= 3 && (dev >= 2 || popK >= 120 || capital);
  if (walled) {
    const S = Math.round(Math.max(13, radius * 0.95));
    const cell = 6.5;
    const fill = Math.min(0.92, 0.45 + dev * 0.07 + (capital ? 0.2 : 0));
    for (let gx = -S + cell * 0.8; gx < S - 2; gx += cell)
      for (let gz = -S + cell * 0.8; gz < S - 2; gz += cell) {
        if (Math.abs(gx) < 3.2 || Math.abs(gz) < 3.2) continue; // the great streets
        if (Math.abs(gx) < 6 && Math.abs(gz) < 6) continue; // the square round the drum tower
        if (r() > fill) continue;
        const w = 4.6 + r() * 0.8, d = 4.6 + r() * 0.8, h = 2.6 + r() * 0.8 + (dev >= 7 && r() < 0.3 ? 3 : 0);
        const rot = (r() < 0.5 ? 0 : Math.PI / 2) + (r() - 0.5) * 0.04;
        box(gx, gz, w, d, h, rot, walls[Math.floor(r() * walls.length)]);
        roof(gx, gz, w, d, 1.5 + w * 0.15, rot, h, roofs[Math.floor(r() * roofs.length)]);
      }
    const fortH = 3.4 + fort * 0.9, thick = 2.2 + fort * 0.5;
    const brick = '#8d867a', top = '#a29a8a', tower = '#9a2f24', tile = '#5c6068';
    for (const [x, z, w, d] of [[0, -S, 2 * S + thick, thick], [0, S, 2 * S + thick, thick], [-S, 0, thick, 2 * S], [S, 0, thick, 2 * S]] as const) {
      box(x, z, w, d, fortH, 0, brick);
      box(x, z, w * (w > d ? 1 : 0.55), d * (d > w ? 1 : 0.55), 0.35, 0, top, fortH);
    }
    for (const [x, z] of [[-S, -S], [S, -S], [-S, S], [S, S]]) {
      box(x, z, thick + 2, thick + 2, fortH + 1.4, 0, brick);
      roof(x, z, thick + 1.4, thick + 1.4, 1.6, 0, fortH + 1.4, tile);
    }
    for (const [x, z, rot] of [[0, -S, 0], [0, S, 0], [-S, 0, Math.PI / 2], [S, 0, Math.PI / 2]]) {
      box(x, z, 6, thick + 1.6, fortH + 0.6, rot, brick);
      box(x, z, 5, thick + 1, 2.4, rot, tower, fortH + 0.6);
      roof(x, z, 5.4, thick + 1.4, 2, rot, fortH + 3, tile);
    }
    // suburbs strung out along the roads from the gates
    const sub = Math.min(18, Math.round(houses * 0.35));
    for (let i = 0; i < sub; i++) {
      const side = i % 4, along = S + 4 + r() * (6 + size * 0.3), across = (r() - 0.5) * 9;
      const [x, z] = side === 0 ? [across, -along] : side === 1 ? [across, along] : side === 2 ? [-along, across] : [along, across];
      const w = 3.8 + r() * 1.4, d = 3.4 + r() * 1.2, h = 2.4 + r() * 0.8, rot = side < 2 ? 0 : Math.PI / 2;
      box(x, z, w, d, h, rot, walls[Math.floor(r() * walls.length)]);
      roof(x, z, w, d, 1.3 + w * 0.15, rot, h, roofs[Math.floor(r() * roofs.length)]);
    }
    radius = S + 6;
  }
  // the core: taller blocks in cities
  for (let i = 0; i < (walled ? 0 : houses); i++) {
    const a = r() * Math.PI * 2, dist = Math.pow(r(), 0.7) * radius;
    const x = Math.cos(a) * dist, z = Math.sin(a) * dist;
    const rot = Math.round(r() * 2) * (Math.PI / 2) + (r() - 0.5) * 0.12;
    const core = dist < radius * 0.45 && dev >= 6;
    const w = core ? 6 + r() * 5 : 4 + r() * 4, d = core ? 5 + r() * 4 : 3.5 + r() * 3;
    const h = core ? 8 + r() * (dev * 1.4) : (style === 'europe' || style === 'americas' ? 4 : 3) + r() * (2 + dev * 0.4);
    box(x, z, w, d, h, rot, walls[Math.floor(r() * walls.length)]);
    if (roofs.length && !core) roof(x, z, w, d, 1.8 + w * 0.22, rot, h, roofs[Math.floor(r() * roofs.length)]);
    else if (core) box(x, z, w * 0.9, d * 0.9, 0.6, rot, '#6a6a6a', h);
  }
  // the town's landmark
  if (style === 'europe' || style === 'americas') {
    box(0, -2, 5, 11, 7, 0, '#d8ceb8');
    roof(0, -2, 5, 11, 3, Math.PI / 2, 7, '#6a6a70');
    box(0, 4, 3, 3, 16, 0, '#d0c4ac');
    tri([-1.5, 16, 5.5], [1.5, 16, 5.5], [0, 23, 4], '#4a5058');
    tri([1.5, 16, 5.5], [1.5, 16, 2.5], [0, 23, 4], '#4a5058');
    tri([1.5, 16, 2.5], [-1.5, 16, 2.5], [0, 23, 4], '#4a5058');
    tri([-1.5, 16, 2.5], [-1.5, 16, 5.5], [0, 23, 4], '#4a5058');
  } else if (style === 'mideast') {
    box(0, 0, 8, 8, 6, 0, '#e0cfa6');
    box(0, 0, 5, 5, 9, 0, '#d4c090');
    box(6, 5, 1.6, 1.6, 17, 0, '#e4d6b4');
  } else if (style === 'eastasia') {
    box(0, 0, 10, 7, 5, 0, '#8a3a2a');
    roof(0, 0, 10, 7, 3.5, 0, 5, '#3a3c42');
    box(0, 0, 7, 5, 3, 0, '#8a3a2a', 8.5);
    roof(0, 0, 7, 5, 2.5, 0, 11.5, '#3a3c42');
  }
  if (capital && style === 'eastasia') {
    // the seat of government: red-walled halls under yellow glazed tiles, one behind another on the axis
    box(-12, 8, 16, 9, 5, 0, '#9a2f24');
    roof(-12, 8, 16, 9, 3.6, 0, 5, '#d4a73a');
    box(-12, 18, 12, 7, 4, 0, '#9a2f24');
    roof(-12, 18, 12, 7, 3, 0, 4, '#d4a73a');
  } else if (capital) {
    // the seat of government: a palace with a dome
    box(-16, 12, 22, 12, 11, 0, '#ece6d6');
    box(-16, 12, 6, 6, 16, 0, '#e4dcc8');
    box(-16, 12, 4.5, 4.5, 2.5, Math.PI / 4, '#7a9a8a', 16);
    if (roofs.length) roof(-16, 12, 22, 12, 3, 0, 11, '#5a6a6a');
  }
  // industry: a hall and a chimney for each factory level, in rows beyond the houses
  const halls = Math.min(10, ind);
  for (let k = 0; k < halls; k++) {
    const row = Math.floor(k / 5), colk = k % 5;
    const fx = walled ? radius + 2 + colk * 12 : radius * 0.75 + colk * 12, fz = 10 + row * 12;
    box(fx, fz, 10, 8, 5.5, 0, k % 2 ? '#b5a18a' : '#a8937a');
    // saw-tooth roof
    for (let s = 0; s < 3; s++) {
      const sx = fx - 3.3 + s * 3.3;
      tri([sx - 1.6, 5.5, fz - 4], [sx + 1.6, 5.5, fz - 4], [sx - 1.6, 8, fz - 4], '#b5a18a');
      tri([sx - 1.6, 5.5, fz + 4], [sx - 1.6, 8, fz + 4], [sx + 1.6, 5.5, fz + 4], '#b5a18a');
      tri([sx - 1.6, 8, fz - 4], [sx + 1.6, 5.5, fz - 4], [sx + 1.6, 5.5, fz + 4], '#8d949c');
      tri([sx - 1.6, 8, fz - 4], [sx + 1.6, 5.5, fz + 4], [sx - 1.6, 8, fz + 4], '#8d949c');
    }
    box(fx + 3.5, fz - 5, 1.5, 1.5, 20, 0, '#9a5a40');
    box(fx + 3.5, fz - 5, 1.8, 1.8, 0.8, 0, '#3a3a3a', 20);
    chimneys.push(fx + 3.5, 20.5, fz - 5);
  }
  // fortifications: a star fort's ramparts around the town, higher and thicker with each level (a walled Chinese city
  // raises its own walls instead)
  if (fort > 0 && !walled) {
    const R = radius + 5 + fort * 2;
    const n = 6;
    const pts: [number, number][] = [];
    for (let i = 0; i < n * 2; i++) {
      const a = (i / (n * 2)) * Math.PI * 2;
      const rr = i % 2 ? R : R * 1.22;
      pts.push([Math.cos(a) * rr, Math.sin(a) * rr]);
    }
    const hgt = 1.2 + fort * 0.8, thick = 1.6 + fort * 0.6;
    for (let i = 0; i < pts.length; i++) {
      const [x0, z0] = pts[i];
      const [x1, z1] = pts[(i + 1) % pts.length];
      const mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
      const len = Math.hypot(x1 - x0, z1 - z0);
      const rot = Math.atan2(x1 - x0, z1 - z0);
      // earth ramparts under turf, faced in stone at the highest level
      box(mx, mz, thick, len + 1, hgt, rot, fort >= 3 ? '#a8a898' : '#8f9a6a');
      box(mx, mz, thick * 0.5, len + 1, 0.4, rot, fort >= 3 ? '#8a8a7c' : '#a6ad80', hgt);
    }
  }
  return { pos, nrm, col, chimneys, radius: Math.max(radius, fort > 0 && !walled ? radius + 7 + fort * 2.4 : radius) };
}

/** A frontier post: a walled caravanserai or blockhouse with a well, a flag and a few huts. */
function buildPost(id: number, fort: number, style: TownStyle): TownGeo {
  const r = rng(id * 131 + 7);
  const pos: number[] = [], nrm: number[] = [], col: number[] = [];
  const c = new THREE.Color();
  const quad = (a: number[], b: number[], d: number[], e: number[], hex: string) => {
    const n = new THREE.Vector3(b[0] - a[0], b[1] - a[1], b[2] - a[2]).cross(new THREE.Vector3(d[0] - a[0], d[1] - a[1], d[2] - a[2])).normalize();
    c.set(hex);
    for (const v of [a, b, d, a, d, e]) { pos.push(v[0], v[1], v[2]); nrm.push(n.x, n.y, n.z); col.push(c.r, c.g, c.b); }
  };
  const box = (x: number, z: number, w: number, d: number, h: number, hex: string) => {
    const hw = w / 2, hd = d / 2;
    quad([x - hw, h, z - hd], [x - hw, h, z + hd], [x + hw, h, z + hd], [x + hw, h, z - hd], hex);
    quad([x - hw, 0, z + hd], [x + hw, 0, z + hd], [x + hw, h, z + hd], [x - hw, h, z + hd], hex);
    quad([x + hw, 0, z - hd], [x - hw, 0, z - hd], [x - hw, h, z - hd], [x + hw, h, z - hd], hex);
    quad([x + hw, 0, z + hd], [x + hw, 0, z - hd], [x + hw, h, z - hd], [x + hw, h, z + hd], hex);
    quad([x - hw, 0, z - hd], [x - hw, 0, z + hd], [x - hw, h, z + hd], [x - hw, h, z - hd], hex);
  };
  const wall = style === 'mideast' ? '#d8c49c' : '#8a8274';
  const s = 9 + fort * 2;
  box(0, -s / 2, s, 1.2, 3, wall); box(0, s / 2, s, 1.2, 3, wall); box(-s / 2, 0, 1.2, s, 3, wall); box(s / 2, 0, 1.2, s, 3, wall);
  box(0, 0, 4, 4, 4.5, style === 'mideast' ? '#e2d2ae' : '#9a8e7a');
  for (let i = 0; i < 3; i++) box(-s / 2 - 4 - r() * 4, (r() - 0.5) * s, 3, 3, 2.2, wall);
  box(s / 2 - 1.5, -s / 2 + 1.5, 0.3, 0.3, 8, '#3a3a3a');
  return { pos, nrm, col, chimneys: [], radius: s };
}

interface Chunk {
  cx: number;
  cy: number;
  key: string;
  mesh: THREE.Mesh | null;
  smoke: THREE.Points | null;
  x: number;
  z: number;
}

export class TownLayer {
  group = new THREE.Group();
  private material: THREE.MeshStandardMaterial;
  private smokeMat: THREE.ShaderMaterial;
  private uniforms = { uTownScale: { value: TOWN_SCALE }, uWorldW: { value: WORLD_W } };
  /** The towns' lights at night, seen from every height (one soft glow each, sized by the town). */
  private glow: THREE.Points | null = null;
  private glowMat: THREE.ShaderMaterial | null = null;
  private chunks = new Map<number, Chunk>();
  /** World units per town metre (fixed). */
  scale = TOWN_SCALE;
  /** Each town's centre and radius in world units (for picking), by province. */
  private sites = new Map<number, { x: number; z: number; y: number; r: number }>();
  private rivers: Set<number> | null = null;
  private ring: THREE.Mesh;
  selected = 0;
  private cat: { provinces: ({ terrain: string; res: string } | null)[] } | null = null;
  setCatalog(cat: { provinces: ({ terrain: string; res: string } | null)[] }) { this.cat = cat; }

  constructor(private r: MapRenderer, private map: MapData) {
    this.material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85 });
    const tu = r.terrain.uniforms;
    this.material.onBeforeCompile = (s) => {
      s.uniforms.uTownScale = this.uniforms.uTownScale;
      Object.assign(s.uniforms, { uHour: tu.uHour, uNightK: tu.uNightK, uFrame: tu.uFrame, uWorldW: this.uniforms.uWorldW });
      s.vertexShader = s.vertexShader
        .replace('#include <common>', '#include <common>\nattribute vec3 aCentre;\nuniform float uTownScale;\nvarying vec3 vLocal;\nvarying float vWall;\nvarying float vCx;')
        .replace('#include <begin_vertex>', 'vec3 transformed = aCentre + position * uTownScale;\nvLocal = position;\nvWall = 1.0 - abs(normal.y);\nvCx = aCentre.x;')
        .replace('#include <beginnormal_vertex>', '#include <beginnormal_vertex>');
      // at night the windows light up, a warm glow over the streets
      s.fragmentShader = s.fragmentShader
        .replace('#include <common>', '#include <common>\nuniform float uHour, uNightK, uWorldW;\nuniform vec4 uFrame;\nvarying vec3 vLocal;\nvarying float vWall;\nvarying float vCx;')
        .replace(
          '#include <emissivemap_fragment>',
          `#include <emissivemap_fragment>
          {
            float u = clamp((vCx + uWorldW * 0.5) / uWorldW, 0.0, 1.0);
            float solar = uHour + (mix(uFrame.x, uFrame.y, u) - 120.0) / 15.0;
            float night = (1.0 - smoothstep(-0.28, 0.18, cos((solar - 12.0) / 24.0 * 6.2831853))) * uNightK;
            vec3 cellp = floor(vLocal * vec3(0.9, 1.1, 0.9));
            float win = step(0.6, fract(sin(dot(cellp, vec3(12.9898, 78.233, 37.719))) * 43758.5453));
            totalEmissiveRadiance += vec3(1.0, 0.66, 0.3) * night * (vWall * win * 1.5 + 0.06);
          }`,
        );
    };
    this.smokeMat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: { uTime: { value: 0 }, uViewH: { value: 900 }, uTownScale: this.uniforms.uTownScale },
      vertexShader: /* glsl */ `
        uniform float uTime; uniform float uViewH; uniform float uTownScale;
        attribute float aPhase;
        attribute vec3 aCentre;
        varying float vAlpha;
        void main() {
          float t = fract(uTime * 0.12 + aPhase);
          // smoke rises ~35 town metres and drifts downwind
          vec3 local = position + vec3(10.0 * t + 3.0 * sin(aPhase * 20.0 + uTime), 2.0 + 28.0 * t, -6.0 * t);
          vec4 mv = modelViewMatrix * vec4(aCentre + local * uTownScale, 1.0);
          gl_Position = projectionMatrix * mv;
          gl_PointSize = uViewH * uTownScale * (6.0 + 16.0 * t) / -mv.z;
          vAlpha = (1.0 - t) * smoothstep(0.0, 0.1, t) * 0.55;
        }`,
      fragmentShader: /* glsl */ `
        varying float vAlpha;
        void main() {
          vec2 d = gl_PointCoord - 0.5;
          float r = length(d);
          if (r > 0.5) discard;
          gl_FragColor = vec4(vec3(0.44, 0.43, 0.42), vAlpha * (1.0 - r * 2.0));
        }`,
    });
    r.scene.add(this.group);
    this.ring = new THREE.Mesh(new THREE.RingGeometry(0.9, 1, 48).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color: '#ffd76a', transparent: true, opacity: 0.9, depthWrite: false }));
    this.ring.renderOrder = 6;
    this.ring.visible = false;
    this.group.add(this.ring);
  }

  /** Provinces a major river runs through (towns grow on rivers even in the desert). */
  private riverProvinces() {
    if (this.rivers) return this.rivers;
    const s = new Set<number>();
    for (const rv of this.map.rivers) {
      if (rv.rank > 7) continue;
      for (let i = 0; i < rv.pts.length; i += 6) {
        const x = Math.floor(((rv.pts[i] % MAP_W) + MAP_W) % MAP_W), y = Math.floor(rv.pts[i + 1]);
        const id = this.map.ids[y * MAP_W + x];
        if (id) s.add(id);
      }
    }
    return (this.rivers = s);
  }

  habitabilityOf(id: number, popK: number) {
    const gp = this.map.provinces[id];
    const d = this.cat?.provinces[id];
    if (!gp || !d) return 3;
    return habitability(d.terrain, gp.coastal, this.riverProvinces().has(id), popK, gp.meanHeight, d.res);
  }

  /** The town under a screen point, if any (its footprint, at least 10 px across). */
  pick(clientX: number, clientY: number, canvas: HTMLCanvasElement): number {
    if (this.r.rig.height > 44) return 0;
    const rect = canvas.getBoundingClientRect();
    const mx = clientX - rect.left, my = clientY - rect.top;
    const camX = this.r.rig.target.x;
    const pxw = this.r.pxWorld();
    let best = 0, bd = Infinity;
    for (const [id, s] of this.sites) {
      const x = nearestCopy(s.x, camX);
      if (Math.abs(x - camX) > this.r.rig.height * 2) continue;
      const pr = this.r.project(new THREE.Vector3(x, s.y + s.r * 0.15, s.z));
      if (!pr.visible) continue;
      const rpx = Math.max(10, (s.r / pxw) * 0.8);
      const d = Math.hypot(pr.x - mx, pr.y - my);
      if (d < rpx && d < bd) { bd = d; best = id; }
    }
    return best;
  }

  setSelected(id: number) {
    this.selected = id;
  }

  /** The night glow of every town we know of (rebuilt with the towns). */
  private buildGlow() {
    if (!this.glowMat) {
      const tu = this.r.terrain.uniforms;
      this.glowMat = new THREE.ShaderMaterial({
        transparent: true,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
        uniforms: { uHour: tu.uHour, uNightK: tu.uNightK, uFrame: tu.uFrame, uWorldW: this.uniforms.uWorldW, uViewH: { value: 900 } },
        vertexShader: /* glsl */ `
          uniform float uHour, uNightK, uWorldW, uViewH;
          uniform vec4 uFrame;
          attribute float aSize;
          varying float vA;
          void main() {
            float u = clamp((position.x + uWorldW * 0.5) / uWorldW, 0.0, 1.0);
            float solar = uHour + (mix(uFrame.x, uFrame.y, u) - 120.0) / 15.0;
            vA = (1.0 - smoothstep(-0.28, 0.18, cos((solar - 12.0) / 24.0 * 6.2831853))) * uNightK;
            vec4 mv = modelViewMatrix * vec4(position + vec3(0.0, 0.01, 0.0), 1.0);
            gl_Position = projectionMatrix * mv;
            gl_PointSize = clamp(uViewH * aSize * 7.0 / -mv.z, 6.0, 90.0);
            if (vA < 0.01) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
          }`,
        fragmentShader: /* glsl */ `
          varying float vA;
          void main() {
            float r = length(gl_PointCoord - 0.5) * 2.0;
            float a = (1.0 - smoothstep(0.0, 1.0, r)) * vA;
            gl_FragColor = vec4(vec3(1.0, 0.64, 0.28) * (a * 1.4 + pow(max(0.0, 1.0 - r), 6.0) * vA * 1.2), a);
          }`,
      });
    }
    const pos: number[] = [], size: number[] = [];
    for (const s of this.sites.values()) { pos.push(s.x, s.y, s.z); size.push(s.r); }
    if (this.glow) { this.group.remove(this.glow); this.glow.geometry.dispose(); this.glow = null; }
    if (!pos.length) return;
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    g.setAttribute('aSize', new THREE.Float32BufferAttribute(size, 1));
    this.glow = new THREE.Points(g, this.glowMat);
    this.glow.renderOrder = 8;
    this.glow.frustumCulled = false;
    this.group.add(this.glow);
  }

  /** Rebuild the chunks whose towns changed (development, industry, forts, capitals, what we know of them). */
  update(v: View, force = false) {
    const capitals = new Set(Object.values(v.nations).filter((n) => n.alive).map((n) => n.capital));
    const cityVis = v.city ?? '';
    const byChunk = new Map<number, number[]>();
    const rows: string[] = [];
    for (let id = 1; id < v.prov.length; id++) {
      const row = v.prov[id];
      const gp = this.map.provinces[id];
      if (!row || !gp || !gp.area) continue;
      rows[id] = `${Math.round(Math.log2(1 + row[2]))}|${row[3]}|${row[4]}|${row[5]}|${capitals.has(id) ? 1 : 0}|${cityVis[id] ?? '3'}`;
      const k = Math.floor(gp.seedY / CHUNK) * 64 + Math.floor(gp.seedX / CHUNK);
      let l = byChunk.get(k);
      if (!l) byChunk.set(k, (l = []));
      l.push(id);
    }
    let rebuilt = false;
    for (const [k, ids] of byChunk) {
      const key = ids.map((id) => rows[id]).join(';');
      let ch = this.chunks.get(k);
      if (ch && ch.key === key && !force) continue;
      if (!ch) {
        ch = { cx: k % 64, cy: Math.floor(k / 64), key: '', mesh: null, smoke: null, x: 0, z: 0 };
        this.chunks.set(k, ch);
      }
      ch.key = key;
      this.buildChunk(ch, ids, v, capitals);
      rebuilt = true;
    }
    if (rebuilt || !this.glow) this.buildGlow();
  }

  private buildChunk(ch: Chunk, ids: number[], v: View, capitals: Set<number>) {
    const cityVis = v.city ?? '';
    if (ch.mesh) { this.group.remove(ch.mesh); ch.mesh.geometry.dispose(); }
    if (ch.smoke) { this.group.remove(ch.smoke); ch.smoke.geometry.dispose(); }
    const pos: number[] = [], nrm: number[] = [], col: number[] = [], cen: number[] = [];
    const spos: number[] = [], sph: number[] = [], scen: number[] = [];
    let sx = 0, sz = 0;
    let built = 0;
    for (const id of ids) {
      const row = v.prov[id]!;
      const gp = this.map.provinces[id]!;
      // foreign cities we know nothing of are not drawn; half-known ones without their industry and defences
      const vis = +(cityVis[id] ?? '3');
      const hab = this.habitabilityOf(id, row[2]);
      this.sites.delete(id);
      if (vis === 0 || (hab === 0 && row[5] <= 0)) continue;
      const ind = vis >= 3 ? row[4] : vis === 2 ? Math.max(0, row[4]) : 0;
      const fort = vis >= 2 ? Math.max(0, row[5]) : 0;
      const lat = latOf(gp.seedY), lon = lonOfPx(gp.seedX);
      const t = buildTown(id, row[2], row[3], Math.max(0, ind), fort, capitals.has(id), townStyle(lat, lon), hab);
      const [x, z] = pxToWorld(gp.seedX, gp.seedY);
      const y = groundY(gp.seedX, gp.seedY) - 0.002;
      this.sites.set(id, { x, z, y, r: t.radius * TOWN_SCALE });
      built++;
      sx += x;
      sz += z;
      for (let i = 0; i < t.pos.length; i += 3) cen.push(x, y, z);
      pos.push(...t.pos);
      nrm.push(...t.nrm);
      col.push(...t.col);
      for (let c = 0; c < t.chimneys.length; c += 3)
        for (let k = 0; k < 4; k++) {
          spos.push(t.chimneys[c], t.chimneys[c + 1], t.chimneys[c + 2]);
          sph.push(k / 4 + c * 0.13 + id * 0.07);
          scen.push(x, y, z);
        }
    }
    ch.x = sx / Math.max(1, built);
    ch.z = sz / Math.max(1, built);
    if (!built) { ch.mesh = null; ch.smoke = null; return; }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    g.setAttribute('normal', new THREE.Float32BufferAttribute(nrm, 3));
    g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
    g.setAttribute('aCentre', new THREE.Float32BufferAttribute(cen, 3));
    g.boundingSphere = new THREE.Sphere(new THREE.Vector3(ch.x, 0, ch.z), CHUNK * WORLD_PER_PX * 0.9);
    ch.mesh = new THREE.Mesh(g, this.material);
    ch.mesh.renderOrder = 1;
    this.group.add(ch.mesh);
    if (spos.length) {
      const sg = new THREE.BufferGeometry();
      sg.setAttribute('position', new THREE.Float32BufferAttribute(spos, 3));
      sg.setAttribute('aPhase', new THREE.Float32BufferAttribute(sph, 1));
      sg.setAttribute('aCentre', new THREE.Float32BufferAttribute(scen, 3));
      sg.boundingSphere = g.boundingSphere.clone();
      ch.smoke = new THREE.Points(sg, this.smokeMat);
      ch.smoke.renderOrder = 7;
      this.group.add(ch.smoke);
    } else ch.smoke = null;
  }

  /** Keep each chunk on the copy of the world nearest the camera; show the towns while they are big enough to see. */
  frame(t: number, h: number, viewportH: number, _figure: number) {
    this.scale = TOWN_SCALE;
    this.uniforms.uTownScale.value = TOWN_SCALE;
    // a market town is ~0.14 world units: drawn while that is at least ~7 pixels
    const show = 0.14 / this.r.pxWorld() > 7 && h < 44;
    const camX = this.r.rig.target.x;
    for (const ch of this.chunks.values()) {
      if (!ch.mesh) continue;
      const off = nearestCopy(ch.x, camX) - ch.x;
      ch.mesh.visible = show;
      ch.mesh.position.x = off;
      // centres live in the vertices: the bounding sphere must follow the offset for culling
      ch.mesh.geometry.boundingSphere!.center.x = ch.x;
      if (ch.smoke) {
        ch.smoke.visible = show && h < 60;
        ch.smoke.position.x = off;
      }
    }
    this.smokeMat.uniforms.uTime.value = t;
    this.smokeMat.uniforms.uViewH.value = viewportH * 1.1;
    if (this.glowMat) this.glowMat.uniforms.uViewH.value = viewportH;
    const site = this.selected ? this.sites.get(this.selected) : undefined;
    this.ring.visible = !!site && show;
    if (site) {
      this.ring.position.set(nearestCopy(site.x, camX), site.y + 0.004, site.z);
      this.ring.scale.setScalar(site.r * 1.15);
    }
  }
}
