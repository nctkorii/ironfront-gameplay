// Small procedural models the baked set lacks: a steam locomotive and goods wagons for troops moving by rail, a
// troopship for convoys, and the earthworks of a dug-in division. Built in model metres facing −Z (like the baked
// models), with vertex colours, merged into one geometry each.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';

const cache = new Map<string, THREE.BufferGeometry>();

function tint(g: THREE.BufferGeometry, hex: string) {
  const c = new THREE.Color(hex).convertSRGBToLinear();
  const n = g.getAttribute('position').count;
  const col = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { col[i * 3] = c.r; col[i * 3 + 1] = c.g; col[i * 3 + 2] = c.b; }
  g.setAttribute('color', new THREE.BufferAttribute(col, 3));
  if (!g.getAttribute('uv')) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(n * 2), 2));
  return g.index ? g.toNonIndexed() : g;
}

const box = (w: number, h: number, d: number, x: number, y: number, z: number, col: string) =>
  tint(new THREE.BoxGeometry(w, h, d).translate(x, y, z), col);
const cyl = (r: number, len: number, x: number, y: number, z: number, col: string, axis: 'x' | 'y' | 'z' = 'y', seg = 10) => {
  const g = new THREE.CylinderGeometry(r, r, len, seg);
  if (axis === 'z') g.rotateX(Math.PI / 2);
  if (axis === 'x') g.rotateZ(Math.PI / 2);
  return tint(g.translate(x, y, z), col);
};

function loco() {
  const parts: THREE.BufferGeometry[] = [];
  // frame and running gear
  parts.push(box(1.5, 0.35, 5, 0, 0.55, 0, '#26221f'));
  for (const z of [-1.6, -0.5, 0.6, 1.7]) for (const x of [-0.72, 0.72]) parts.push(cyl(0.42, 0.12, x, 0.45, z, '#7a1f1a', 'x', 12));
  // boiler, smokebox, chimney, dome
  parts.push(cyl(0.62, 3.1, 0, 1.35, -0.9, '#2e3b35', 'z', 14));
  parts.push(cyl(0.66, 0.35, 0, 1.35, -2.45, '#1c2220', 'z', 14));
  parts.push(cyl(0.2, 0.75, 0, 2.2, -1.95, '#101214'));
  parts.push(cyl(0.26, 0.35, 0, 2.05, -0.6, '#8a6a2a'));
  // cab and tender
  parts.push(box(1.6, 1.5, 1.3, 0, 1.55, 1.1, '#3d5a3d'));
  parts.push(box(1.7, 0.12, 1.5, 0, 2.35, 1.1, '#15191a'));
  parts.push(box(1.5, 0.9, 1.1, 0, 1.2, 2.2, '#2a2622'));
  // buffer beam
  parts.push(box(1.6, 0.3, 0.12, 0, 0.75, -2.55, '#9a2a1e'));
  return mergeGeometries(parts)!;
}

function wagon() {
  const parts: THREE.BufferGeometry[] = [];
  parts.push(box(1.45, 0.3, 4, 0, 0.55, 0, '#24201c'));
  for (const z of [-1.3, 1.3]) for (const x of [-0.7, 0.7]) parts.push(cyl(0.34, 0.1, x, 0.42, z, '#2b2622', 'x', 10));
  parts.push(box(1.55, 1.45, 3.8, 0, 1.45, 0, '#9a5a3a'));
  parts.push(box(1.65, 0.14, 3.9, 0, 2.22, 0, '#8a8a84'));
  for (const z of [-1.2, 0, 1.2]) parts.push(box(1.58, 1.3, 0.06, 0, 1.45, z, '#7a4a2e'));
  return mergeGeometries(parts)!;
}

function ship() {
  const parts: THREE.BufferGeometry[] = [];
  // hull: a tapered box (narrow at the bow, −Z)
  const hull = new THREE.BoxGeometry(2.2, 1.1, 11, 1, 1, 6);
  const pos = hull.getAttribute('position') as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    const z = pos.getZ(i);
    const f = z < -2 ? 1 - Math.min(1, (-z - 2) / 3.6) * 0.85 : z > 4 ? 1 - (z - 4) / 6 : 1;
    pos.setX(i, pos.getX(i) * f);
    if (pos.getY(i) < 0) pos.setX(i, pos.getX(i) * 0.8);
  }
  hull.computeVertexNormals();
  parts.push(tint(hull.translate(0, 0.25, 0), '#5a646c'));
  parts.push(box(2.0, 0.12, 9.2, 0, 0.84, 0.3, '#8a7a62'));
  // superstructure, bridge, funnels, masts
  parts.push(box(1.5, 0.8, 3.2, 0, 1.3, 0.6, '#e6e0d2'));
  parts.push(box(1.3, 0.5, 1.2, 0, 1.95, -0.5, '#e6e0d2'));
  parts.push(cyl(0.28, 1.2, 0, 2.2, 0.8, '#1a1a1a'));
  parts.push(cyl(0.28, 1.2, 0, 2.2, 1.9, '#1a1a1a'));
  parts.push(cyl(0.3, 0.3, 0, 2.7, 0.8, '#9e2b20'));
  parts.push(cyl(0.3, 0.3, 0, 2.7, 1.9, '#9e2b20'));
  parts.push(cyl(0.05, 2.6, 0, 2.1, -3.2, '#2a2a2a'));
  parts.push(cyl(0.05, 2.2, 0, 1.9, 4.2, '#2a2a2a'));
  // lifeboats
  for (const x of [-0.85, 0.85]) parts.push(box(0.25, 0.2, 0.9, x, 1.45, -0.3, '#d8d0c0'));
  return mergeGeometries(parts)!;
}

function trench() {
  const parts: THREE.BufferGeometry[] = [];
  const n = 14;
  for (let i = 0; i < n; i++) {
    const a = (i / n) * Math.PI * 2;
    const r = 2.1 + (i % 2) * 0.25;
    const g = new THREE.BoxGeometry(1.05, 0.28, 0.45).rotateY(-a).translate(Math.cos(a) * r, 0.1, Math.sin(a) * r);
    parts.push(tint(g, i % 3 === 0 ? '#8a7a55' : '#4a3b2a'));
  }
  // sandbag emplacements at the front
  for (const x of [-0.9, 0, 0.9]) parts.push(box(0.7, 0.35, 0.4, x, 0.18, -2.5, '#a8966a'));
  return mergeGeometries(parts)!;
}

const BUILDERS: Record<string, () => THREE.BufferGeometry> = {
  'proc:loco': loco,
  'proc:wagon': wagon,
  'proc:ship': ship,
  'proc:trench': trench,
};

export function procGeometry(key: string): THREE.BufferGeometry | null {
  let g = cache.get(key);
  if (g) return g;
  const b = BUILDERS[key];
  if (!b) return null;
  g = b();
  g.computeBoundingSphere();
  cache.set(key, g);
  return g;
}
