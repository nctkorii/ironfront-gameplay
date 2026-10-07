// Bridges where the roads and railways cross rivers and narrow water: masonry arches on stone piers for the roads, steel
// truss girders on concrete piers for the railways. Each is laid along the road at the crossing and spans the river as it
// is drawn close up (or the gap of water the road crosses). They belong to the close views, as the towns do; one
// instanced mesh per kind, rebuilt when the network changes.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { MAP_H, MAP_W, WORLD_PER_PX, pxToWorld, type MapData } from '../map/world';
import { groundY } from './ground';
import { smoothLine } from './lines';
import type { RoadLink } from '../types';

function tint(g: THREE.BufferGeometry, hex: string) {
  const c = new THREE.Color(hex);
  const geo = g.index ? g.toNonIndexed() : g;
  const n = geo.getAttribute('position').count;
  const col = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { col[i * 3] = c.r; col[i * 3 + 1] = c.g; col[i * 3 + 2] = c.b; }
  geo.setAttribute('color', new THREE.BufferAttribute(col, 3));
  geo.deleteAttribute('uv');
  return geo;
}

/** A box from (x0, y0, z0) to (x1, y1, z1). */
const block = (x0: number, x1: number, y0: number, y1: number, z0: number, z1: number, col: string) =>
  tint(new THREE.BoxGeometry(x1 - x0, y1 - y0, z1 - z0).translate((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), col);

// Model units: the span runs along x from −0.5 to 0.5; the deck is one unit wide (z); heights are in deck widths (the
// instance scales y and z alike), so piers and parapets keep their proportions whatever the span.
const STONE = '#b3ab99', STONE2 = '#958c78', DECK = '#6f6b63', STEEL = '#4a5056', STEEL2 = '#33383c', CONCRETE = '#b0aca2';

/** A masonry road bridge: a deck with parapets on a row of arches (piers with arched heads), abutments at either end. */
function roadBridge() {
  const parts: THREE.BufferGeometry[] = [];
  parts.push(block(-0.5, 0.5, 0.42, 0.52, -0.5, 0.5, DECK));
  parts.push(block(-0.5, 0.5, 0.52, 0.66, -0.5, -0.4, STONE), block(-0.5, 0.5, 0.52, 0.66, 0.4, 0.5, STONE));
  parts.push(block(-0.5, 0.5, 0.3, 0.42, -0.46, 0.46, STONE2));
  const piers = 4;
  for (let i = 0; i <= piers; i++) {
    const x = -0.5 + i / piers;
    const w = i === 0 || i === piers ? 0.07 : 0.045;
    parts.push(block(x - w, x + w, -0.8, 0.3, -0.55, 0.55, i === 0 || i === piers ? STONE2 : STONE));
    // cutwaters on the upstream and downstream faces
    if (i > 0 && i < piers) parts.push(tint(new THREE.ConeGeometry(w * 1.1, 0.25, 4).rotateX(Math.PI / 2).translate(x, -0.25, 0.65), STONE), tint(new THREE.ConeGeometry(w * 1.1, 0.25, 4).rotateX(-Math.PI / 2).translate(x, -0.25, -0.65), STONE));
  }
  // the arches' haunches: a lighter band under the deck between the piers
  for (let i = 0; i < piers; i++) {
    const x0 = -0.5 + i / piers, x1 = -0.5 + (i + 1) / piers, m = (x0 + x1) / 2, half = (x1 - x0) / 2;
    for (let k = 1; k <= 3; k++) {
      const f = k / 4, y = 0.3 - Math.sqrt(Math.max(0, 1 - f * f)) * 0.22;
      parts.push(block(m - half, m - half * f, y, 0.3, -0.46, 0.46, STONE2), block(m + half * f, m + half, y, 0.3, -0.46, 0.46, STONE2));
    }
  }
  return mergeGeometries(parts)!;
}

/** A railway girder bridge: a deck between two lattice trusses, on concrete piers. */
function railBridge() {
  const parts: THREE.BufferGeometry[] = [];
  parts.push(block(-0.5, 0.5, 0.36, 0.46, -0.5, 0.5, DECK));
  const spans = 3;
  for (let i = 0; i <= spans; i++) {
    const x = -0.5 + i / spans;
    parts.push(block(x - 0.035, x + 0.035, -0.8, 0.36, -0.5, 0.5, CONCRETE));
  }
  for (const z of [-0.5, 0.5]) {
    const zz = z < 0 ? [-0.52, -0.44] : [0.44, 0.52];
    // bottom and top chords
    parts.push(block(-0.5, 0.5, 0.36, 0.42, zz[0], zz[1], STEEL2));
    parts.push(block(-0.48, 0.48, 0.92, 0.98, zz[0], zz[1], STEEL));
    // verticals and diagonals of a Warren truss in each span
    for (let s = 0; s < spans; s++) {
      const x0 = -0.5 + s / spans, x1 = -0.5 + (s + 1) / spans;
      const panels = 4;
      for (let p = 0; p <= panels; p++) {
        const x = x0 + ((x1 - x0) * p) / panels;
        parts.push(block(x - 0.008, x + 0.008, 0.42, 0.92, zz[0], zz[1], STEEL));
      }
      for (let p = 0; p < panels; p++) {
        const xa = x0 + ((x1 - x0) * p) / panels, xb = x0 + ((x1 - x0) * (p + 1)) / panels;
        const len = Math.hypot(xb - xa, 0.5), ang = Math.atan2(0.5, xb - xa) * (p % 2 ? -1 : 1);
        const g = new THREE.BoxGeometry(len, 0.016, zz[1] - zz[0]).rotateZ(ang).translate((xa + xb) / 2, 0.67, (zz[0] + zz[1]) / 2);
        parts.push(tint(g, STEEL));
      }
    }
  }
  // cross bracing overhead
  for (let i = 0; i <= 6; i++) {
    const x = -0.48 + (0.96 * i) / 6;
    parts.push(block(x - 0.01, x + 0.01, 0.92, 0.96, -0.5, 0.5, STEEL2));
  }
  return mergeGeometries(parts)!;
}

interface Crossing { x: number; y: number; dx: number; dy: number; len: number; rail: boolean }

/** Where segment p0–p1 crosses q0–q1 (map pixels), or null. */
function cross(p0x: number, p0y: number, p1x: number, p1y: number, q0x: number, q0y: number, q1x: number, q1y: number): [number, number] | null {
  const rx = p1x - p0x, ry = p1y - p0y, sx = q1x - q0x, sy = q1y - q0y;
  const d = rx * sy - ry * sx;
  if (Math.abs(d) < 1e-9) return null;
  const t = ((q0x - p0x) * sy - (q0y - p0y) * sx) / d;
  const u = ((q0x - p0x) * ry - (q0y - p0y) * rx) / d;
  if (t < 0 || t > 1 || u < 0 || u > 1) return null;
  return [p0x + rx * t, p0y + ry * t];
}

/** The river as drawn close up (both banks): the ribbon's width by rank, in world units. */
const riverWidth = (rank: number) => 2 * 0.006 * (rank <= 2 ? 2.2 : rank <= 4 ? 1.5 : 0.9);

export class BridgeLayer {
  group = new THREE.Group();
  // (drawn after the road and river ribbons, which lie a hair above the ground, so a bridge stands over its road)
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85, metalness: 0.05, transparent: true, opacity: 1 });
  private meshes: { road: THREE.InstancedMesh | null; rail: THREE.InstancedMesh | null } = { road: null, rail: null };
  private geo = { road: roadBridge(), rail: railBridge() };
  /** River segments by grid cell (CELL map pixels square): [x0, y0, x1, y1, rank]. */
  private cells = new Map<number, number[]>();
  private key = '';
  private static CELL = 24;

  constructor(private map: MapData) {
    const C = BridgeLayer.CELL;
    for (const r of map.rivers) {
      const p = smoothLine(r.pts, 2);
      for (let i = 0; i + 3 < p.length; i += 2) {
        const x0 = p[i], y0 = p[i + 1], x1 = p[i + 2], y1 = p[i + 3];
        const cx0 = Math.floor(Math.min(x0, x1) / C), cx1 = Math.floor(Math.max(x0, x1) / C);
        const cy0 = Math.floor(Math.min(y0, y1) / C), cy1 = Math.floor(Math.max(y0, y1) / C);
        for (let cy = cy0; cy <= cy1; cy++)
          for (let cx = cx0; cx <= cx1; cx++) {
            const k = cy * 4096 + cx;
            let list = this.cells.get(k);
            if (!list) this.cells.set(k, (list = []));
            list.push(x0, y0, x1, y1, r.rank);
          }
      }
    }
    this.group.visible = false;
  }

  /** Rebuild from the network: every road or railway link (not ferries) and the route it follows. */
  update(links: RoadLink[], routeOf: (a: number, b: number) => Float32Array) {
    const key = links.filter((l) => (l[2] || l[3]) && !l[4]).map((l) => `${l[0]}:${l[1]}:${l[3] ? 1 : 0}`).join(',');
    if (key === this.key) return;
    this.key = key;
    const out: Crossing[] = [];
    const C = BridgeLayer.CELL, ids = this.map.ids, W = MAP_W, H = MAP_H;
    const wet = (x: number, y: number) => {
      const ix = Math.floor(x), iy = Math.floor(y);
      return ix >= 0 && iy >= 0 && ix < W && iy < H && ids[iy * W + ix] === 0;
    };
    for (const l of links) {
      const [a, b, road, rail, ferry] = l;
      if ((!road && !rail) || ferry) continue;
      const isRail = !!rail;
      const pts = routeOf(a, b);
      const n = pts.length / 2;
      const found: Crossing[] = [];
      // rivers: where the route crosses a river line
      for (let i = 0; i + 1 < n; i++) {
        const x0 = pts[i * 2], y0 = pts[i * 2 + 1], x1 = pts[i * 2 + 2], y1 = pts[i * 2 + 3];
        const seen = new Set<number[]>();
        for (let cy = Math.floor(Math.min(y0, y1) / C); cy <= Math.floor(Math.max(y0, y1) / C); cy++)
          for (let cx = Math.floor(Math.min(x0, x1) / C); cx <= Math.floor(Math.max(x0, x1) / C); cx++) {
            const list = this.cells.get(cy * 4096 + cx);
            if (!list || seen.has(list)) continue;
            seen.add(list);
            for (let k = 0; k < list.length; k += 5) {
              const hit = cross(x0, y0, x1, y1, list[k], list[k + 1], list[k + 2], list[k + 3]);
              if (!hit) continue;
              if (found.some((f) => Math.hypot(f.x - hit[0], f.y - hit[1]) < 4)) continue;
              const len = Math.hypot(x1 - x0, y1 - y0) || 1;
              found.push({ x: hit[0], y: hit[1], dx: (x1 - x0) / len, dy: (y1 - y0) / len, len: Math.max(0.075, riverWidth(list[k + 4]) * 3), rail: isRail });
            }
          }
      }
      // narrow water the road was surveyed across (a river mouth, a channel): from shore to shore
      let total = 0;
      const cum = [0];
      for (let i = 0; i + 1 < n; i++) cum.push((total += Math.hypot(pts[i * 2 + 2] - pts[i * 2], pts[i * 2 + 3] - pts[i * 2 + 1])));
      const at = (d: number): [number, number, number, number] => {
        let i = 0;
        while (i + 1 < cum.length - 1 && cum[i + 1] < d) i++;
        const seg = cum[i + 1] - cum[i] || 1, f = Math.max(0, Math.min(1, (d - cum[i]) / seg));
        const x0 = pts[i * 2], y0 = pts[i * 2 + 1], x1 = pts[i * 2 + 2], y1 = pts[i * 2 + 3];
        const l = Math.hypot(x1 - x0, y1 - y0) || 1;
        return [x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, (x1 - x0) / l, (y1 - y0) / l];
      };
      let runStart = -1;
      const quay = 2.5;
      for (let d = quay; d <= total - quay; d += 0.5) {
        const [x, y] = at(d);
        const w = wet(x, y);
        if (w && runStart < 0) runStart = d;
        else if (!w && runStart >= 0) {
          const span = d - runStart;
          if (span <= 10) {
            const [mx, my, dx, dy] = at((runStart + d) / 2);
            if (!found.some((f) => Math.hypot(f.x - mx, f.y - my) < 4)) found.push({ x: mx, y: my, dx, dy, len: (span + 1.2) * WORLD_PER_PX, rail: isRail });
          }
          runStart = -1;
        }
      }
      out.push(...found);
    }
    this.build(out);
  }

  private build(list: Crossing[]) {
    for (const k of ['road', 'rail'] as const) {
      const old = this.meshes[k];
      if (old) { this.group.remove(old); old.dispose(); }
      const items = list.filter((c) => c.rail === (k === 'rail'));
      if (!items.length) { this.meshes[k] = null; continue; }
      const mesh = new THREE.InstancedMesh(this.geo[k], this.material, items.length);
      const m = new THREE.Matrix4(), q = new THREE.Quaternion(), s = new THREE.Vector3(), p = new THREE.Vector3();
      const up = new THREE.Vector3(0, 1, 0);
      items.forEach((c, i) => {
        const [x, z] = pxToWorld(c.x, c.y);
        const half = c.len / 2 / WORLD_PER_PX;
        // the deck rests on the higher bank, so it never dips into the valley floor
        const y = Math.max(groundY(c.x, c.y), groundY(c.x - c.dx * half, c.y - c.dy * half), groundY(c.x + c.dx * half, c.y + c.dy * half));
        const width = k === 'rail' ? 0.024 : 0.021;
        p.set(x, y + 0.0012, z);
        q.setFromAxisAngle(up, -Math.atan2(c.dy, c.dx));
        s.set(c.len, width, width);
        mesh.setMatrixAt(i, m.compose(p, q, s));
      });
      mesh.instanceMatrix.needsUpdate = true;
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.frustumCulled = false;
      mesh.renderOrder = 8;
      this.group.add(mesh);
      this.meshes[k] = mesh;
    }
  }

  /** Close up only, like the towns. */
  frame(height: number) {
    this.group.visible = height < 13;
  }
}
