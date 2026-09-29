// Warships and aircraft, built procedurally from shared archetypes and painted in each nation's livery with its own
// markings: hull and deck colours, funnel bands, a stern flag; camouflage greys and olive drab on the aircraft with
// national insignia (roundels, crosses, discs, stars) on the wings. Models face −Z in model metres, like the rest;
// one merged geometry per archetype and nation (so a fleet or a wing is one instanced draw).
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';

type Insignia = { kind: 'roundel' | 'cross' | 'disc' | 'star' | 'crescent'; c: string[] };

interface Livery {
  hull: string;
  deck: string;
  superstructure: string;
  funnel: string;
  band: string;
  plane: string;
  planeUnder: string;
  insignia: Insignia;
  flag: string[];
}

const LIVERIES: Record<string, Partial<Livery>> = {
  GBR: { hull: '#5d656c', superstructure: '#8a9096', funnel: '#3e4246', band: '#a8342c', plane: '#6a6a48', planeUnder: '#b8b8a8', insignia: { kind: 'roundel', c: ['#2f4f8a', '#e8e2d4', '#b33a2c'] }, flag: ['#2f4f8a', '#b33a2c', '#e8e2d4'] },
  FRA: { hull: '#5a646e', superstructure: '#8e979e', funnel: '#3a3e44', band: '#2f4f8a', plane: '#7a7a5a', planeUnder: '#c0c4c4', insignia: { kind: 'roundel', c: ['#b33a2c', '#e8e2d4', '#2f4f8a'] }, flag: ['#2f4f8a', '#e8e2d4', '#b33a2c'] },
  GER: { hull: '#6a6e70', superstructure: '#9a9ea0', funnel: '#4a4e50', band: '#1a1a1a', plane: '#5a6448', planeUnder: '#9aaab8', insignia: { kind: 'cross', c: ['#161616', '#e8e2d4'] }, flag: ['#161616', '#e8e2d4', '#b33a2c'] },
  AUH: { hull: '#646a70', superstructure: '#9aa0a4', funnel: '#c9a23a', band: '#b33a2c', plane: '#6a6e58', planeUnder: '#aab4b8', insignia: { kind: 'cross', c: ['#161616', '#e8e2d4'] }, flag: ['#b33a2c', '#e8e2d4', '#b33a2c'] },
  RUS: { hull: '#5a6064', superstructure: '#8a9094', funnel: '#2a2c2e', band: '#e8e2d4', plane: '#5e6a46', planeUnder: '#9ab0b8', insignia: { kind: 'roundel', c: ['#e8e2d4', '#2f4f8a', '#b33a2c'] }, flag: ['#e8e2d4', '#2f4f8a', '#b33a2c'] },
  SOV: { insignia: { kind: 'star', c: ['#b33a2c', '#e8e2d4'] } },
  ITA: { hull: '#6a7078', superstructure: '#a0a6aa', funnel: '#3e4246', band: '#b33a2c', plane: '#7a7454', planeUnder: '#b4b8b0', insignia: { kind: 'roundel', c: ['#2d7a3a', '#e8e2d4', '#b33a2c'] }, flag: ['#2d7a3a', '#e8e2d4', '#b33a2c'] },
  USA: { hull: '#5e6670', superstructure: '#8c949c', funnel: '#34383c', band: '#2f4f8a', plane: '#5e6444', planeUnder: '#a8aca4', insignia: { kind: 'star', c: ['#2f4f8a', '#e8e2d4'] }, flag: ['#2f4f8a', '#b33a2c', '#e8e2d4'] },
  JAP: { hull: '#646a6e', superstructure: '#8e9498', funnel: '#2a2c2e', band: '#e8e2d4', plane: '#6a7454', planeUnder: '#b8b8a8', insignia: { kind: 'disc', c: ['#c8322a', '#e8e2d4'] }, flag: ['#e8e2d4', '#c8322a', '#e8e2d4'] },
  OTT: { hull: '#646a6e', superstructure: '#94989a', funnel: '#3a3c3e', band: '#b33a2c', plane: '#7a7454', planeUnder: '#b8b8a8', insignia: { kind: 'crescent', c: ['#b33a2c', '#e8e2d4'] }, flag: ['#b33a2c', '#e8e2d4', '#b33a2c'] },
};

function livery(tag: string, nationColor: string): Livery {
  const l = LIVERIES[tag] ?? {};
  const c = new THREE.Color(nationColor);
  const dark = '#' + c.clone().multiplyScalar(0.55).getHexString();
  return {
    hull: l.hull ?? '#62686e',
    deck: l.deck ?? '#8a7a62',
    superstructure: l.superstructure ?? '#949a9e',
    funnel: l.funnel ?? '#3a3c3e',
    band: l.band ?? dark,
    plane: l.plane ?? '#6e6c50',
    planeUnder: l.planeUnder ?? '#b0b4ac',
    insignia: l.insignia ?? { kind: 'roundel', c: ['#' + c.getHexString(), '#e8e2d4', dark] },
    flag: l.flag ?? ['#' + c.getHexString(), '#e8e2d4', dark],
  };
}

function tint(g: THREE.BufferGeometry, hex: string) {
  const c = new THREE.Color(hex).convertSRGBToLinear();
  const n = g.getAttribute('position').count;
  const col = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { col[i * 3] = c.r; col[i * 3 + 1] = c.g; col[i * 3 + 2] = c.b; }
  g.setAttribute('color', new THREE.BufferAttribute(col, 3));
  if (!g.getAttribute('uv')) g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(n * 2), 2));
  return g.index ? g.toNonIndexed() : g;
}

const box = (w: number, h: number, d: number, x: number, y: number, z: number, col: string) => tint(new THREE.BoxGeometry(w, h, d).translate(x, y, z), col);
const cyl = (r: number, len: number, x: number, y: number, z: number, col: string, axis: 'x' | 'y' | 'z' = 'y', seg = 10, r2 = r) => {
  const g = new THREE.CylinderGeometry(r2, r, len, seg);
  if (axis === 'z') g.rotateX(Math.PI / 2);
  if (axis === 'x') g.rotateZ(Math.PI / 2);
  return tint(g.translate(x, y, z), col);
};

/** A tapered hull: narrow bow (−Z), rounded stern. */
function hull(len: number, beam: number, height: number, col: string) {
  const g = new THREE.BoxGeometry(beam, height, len, 1, 1, 8);
  const pos = g.getAttribute('position') as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    const z = pos.getZ(i) / (len / 2);
    let f = z < -0.35 ? 1 - Math.pow((-z - 0.35) / 0.65, 1.4) * 0.92 : z > 0.7 ? 1 - (z - 0.7) * 0.9 : 1;
    if (pos.getY(i) < 0) f *= 0.72;
    pos.setX(i, pos.getX(i) * Math.max(0.05, f));
    if (z < -0.8 && pos.getY(i) > 0) pos.setY(i, pos.getY(i) + (-z - 0.8) * height * 0.6);
  }
  g.computeVertexNormals();
  return tint(g, col);
}

function turret(x: number, y: number, z: number, s: number, L: Livery, facing = -1) {
  const p: THREE.BufferGeometry[] = [];
  p.push(cyl(0.9 * s, 0.6 * s, x, y + 0.3 * s, z, L.superstructure, 'y', 12));
  for (const dx of [-0.28, 0.28]) p.push(cyl(0.1 * s, 2.4 * s, x + dx * s, y + 0.45 * s, z + facing * 1.4 * s, '#3a3c3e', 'z', 6));
  return p;
}

function flagOn(x: number, y: number, z: number, L: Livery, s = 1) {
  const p: THREE.BufferGeometry[] = [];
  L.flag.forEach((c, i) => p.push(box(0.04 * s, 0.22 * s, 0.9 * s, x, y - i * 0.22 * s, z, c)));
  return p;
}

const SHIPS: Record<string, (L: Livery) => THREE.BufferGeometry> = {
  // a dreadnought: long hull, two funnels, four twin turrets, a tripod mast
  bb: (L) => {
    const p: THREE.BufferGeometry[] = [hull(26, 4.2, 2.2, L.hull), box(3.9, 0.12, 22, 0, 1.12, 0.6, L.deck)];
    p.push(box(2.8, 1.6, 6.5, 0, 2.0, 0.5, L.superstructure), box(2.2, 1.4, 2.6, 0, 3.3, -1.8, L.superstructure));
    for (const z of [-0.2, 2.6]) { p.push(cyl(0.55, 2.6, 0, 3.8, z, L.funnel, 'y', 10)); p.push(cyl(0.58, 0.4, 0, 4.9, z, L.band, 'y', 10)); }
    p.push(...turret(0, 1.2, -9, 1, L), ...turret(0, 1.6, -6, 1, L), ...turret(0, 1.6, 6.5, 1, L, 1), ...turret(0, 1.2, 9.5, 1, L, 1));
    p.push(cyl(0.12, 5, 0, 5.5, -2.8, '#2a2a2a'), box(1.2, 0.5, 1.2, 0, 7.8, -2.8, L.superstructure));
    p.push(...flagOn(0, 3.2, 12.4, L));
    return mergeGeometries(p)!;
  },
  // a cruiser: slimmer, faster lines, three funnels, single turrets
  cr: (L) => {
    const p: THREE.BufferGeometry[] = [hull(18, 2.6, 1.6, L.hull), box(2.4, 0.1, 15, 0, 0.82, 0.4, L.deck)];
    p.push(box(1.8, 1.2, 5, 0, 1.5, 0.2, L.superstructure), box(1.4, 1, 1.8, 0, 2.5, -2, L.superstructure));
    for (const z of [-0.4, 1.2, 2.8]) { p.push(cyl(0.38, 2, 0, 2.9, z, L.funnel, 'y', 8)); p.push(cyl(0.4, 0.3, 0, 3.7, z, L.band, 'y', 8)); }
    p.push(...turret(0, 0.9, -6, 0.7, L), ...turret(0, 0.9, 6.5, 0.7, L, 1));
    p.push(cyl(0.08, 4, 0, 3.6, -3, '#2a2a2a'));
    p.push(...flagOn(0, 2.4, 8.6, L, 0.8));
    return mergeGeometries(p)!;
  },
  // a submarine awash: low hull, conning tower, deck gun
  sub: (L) => {
    const g = cyl(0.7, 12, 0, 0.1, 0, '#3e4448', 'z', 12);
    const pos = g.getAttribute('position') as THREE.BufferAttribute;
    for (let i = 0; i < pos.count; i++) { const z = pos.getZ(i) / 6; const f = 1 - Math.pow(Math.abs(z), 3) * 0.8; pos.setX(i, pos.getX(i) * f); pos.setY(i, 0.1 + (pos.getY(i) - 0.1) * f); }
    g.computeVertexNormals();
    const p: THREE.BufferGeometry[] = [g, box(0.9, 0.12, 9, 0, 0.72, 0, '#4a4e50'), box(0.8, 1.4, 1.8, 0, 1.3, -0.6, '#3a3e42')];
    p.push(cyl(0.05, 1.6, 0, 2.4, -0.4, '#2a2a2a'), cyl(0.06, 1.2, 0, 1.1, -3, '#2a2a2a', 'z'));
    p.push(box(0.84, 0.3, 0.4, 0, 1.8, -0.6, L.band));
    return mergeGeometries(p)!;
  },
  // a carrier: a flat deck, an island on the starboard side
  cv: (L) => {
    const p: THREE.BufferGeometry[] = [hull(26, 4.2, 2.4, L.hull), box(5.2, 0.25, 27, 0, 2.6, 0.3, '#6a6660')];
    for (const z of [-10, -5, 0, 5, 10]) p.push(box(0.3, 0.02, 2.4, 0, 2.74, z, '#d8d0b8'));
    p.push(box(1.2, 2.4, 5, 2.4, 3.9, 1.5, L.superstructure), cyl(0.5, 1.6, 2.4, 5.6, 2.6, L.funnel, 'y', 8), cyl(0.1, 3, 2.4, 6.1, 0.6, '#2a2a2a'));
    p.push(...flagOn(2.4, 7.2, 0.6, L));
    return mergeGeometries(p)!;
  },
  // a troopship: a liner in wartime grey, two funnels and lifeboats
  tr: (L) => {
    const p: THREE.BufferGeometry[] = [hull(16, 3, 1.8, '#5a646c'), box(2.8, 0.12, 13, 0, 0.92, 0.3, '#8a7a62')];
    p.push(box(2.3, 1.2, 7, 0, 1.6, 0.8, '#e0dacb'), box(2, 0.8, 2.4, 0, 2.6, -0.8, '#e0dacb'));
    for (const z of [0.4, 2.4]) { p.push(cyl(0.42, 1.8, 0, 3, z, '#1a1a1a', 'y', 8)); p.push(cyl(0.44, 0.35, 0, 3.7, z, L.band, 'y', 8)); }
    for (const x of [-1.2, 1.2]) for (const z of [-1.5, 0.5, 2.5]) p.push(box(0.3, 0.25, 1.1, x, 1.9, z, '#d8d0c0'));
    p.push(...flagOn(0, 2.6, 7.6, L, 0.8));
    return mergeGeometries(p)!;
  },
};

/** Wing insignia as flat discs and shapes lying on the wing's top (and under-) surface. */
function insignia(ins: Insignia, x: number, y: number, z: number, r: number, under = false) {
  const p: THREE.BufferGeometry[] = [];
  const disc = (rad: number, col: string, dy: number) => {
    const g = new THREE.CircleGeometry(rad, 16).rotateX(under ? Math.PI / 2 : -Math.PI / 2).translate(x, y + (under ? -dy : dy), z);
    p.push(tint(g, col));
  };
  switch (ins.kind) {
    case 'roundel':
      disc(r, ins.c[2] ?? ins.c[0], 0.012); disc(r * 0.66, ins.c[1], 0.02); disc(r * 0.33, ins.c[0], 0.028);
      break;
    case 'disc':
      disc(r * 0.8, ins.c[0], 0.015);
      break;
    case 'star':
      disc(r, ins.c[0], 0.012);
      {
        const s = new THREE.Shape();
        for (let i = 0; i < 10; i++) {
          const a = (i / 10) * Math.PI * 2 - Math.PI / 2, rr = i % 2 ? r * 0.35 : r * 0.85;
          i ? s.lineTo(Math.cos(a) * rr, Math.sin(a) * rr) : s.moveTo(Math.cos(a) * rr, Math.sin(a) * rr);
        }
        p.push(tint(new THREE.ShapeGeometry(s).rotateX(under ? Math.PI / 2 : -Math.PI / 2).translate(x, y + (under ? -0.022 : 0.022), z), ins.c[1]));
      }
      break;
    case 'cross':
      p.push(box(r * 1.9, 0.02, r * 0.55, x, y + (under ? -0.015 : 0.015), z, ins.c[1]), box(r * 0.55, 0.02, r * 1.9, x, y + (under ? -0.015 : 0.015), z, ins.c[1]));
      p.push(box(r * 1.6, 0.03, r * 0.34, x, y + (under ? -0.022 : 0.022), z, ins.c[0]), box(r * 0.34, 0.03, r * 1.6, x, y + (under ? -0.022 : 0.022), z, ins.c[0]));
      break;
    case 'crescent':
      disc(r, ins.c[0], 0.012); disc(r * 0.5, ins.c[1], 0.02);
      break;
  }
  return p;
}

function wing(span: number, chord: number, x: number, y: number, z: number, col: string, under: string) {
  return [box(span, 0.12, chord, x, y, z, col), box(span * 0.98, 0.02, chord * 0.96, x, y - 0.07, z, under)];
}

const PLANES: Record<string, (L: Livery, mono: boolean) => THREE.BufferGeometry> = {
  // a single-seat fighter: biplane in the Great War, a monoplane later
  ftr: (L, mono) => {
    const p: THREE.BufferGeometry[] = [cyl(0.42, 5, 0, 0, 0, L.plane, 'z', 10, 0.3), cyl(0.44, 0.5, 0, 0, -2.4, '#3a3a3a', 'z', 10)];
    p.push(box(0.08, 1.9, 0.12, 0, 0, -2.7, '#6a5a44')); // propeller
    p.push(...wing(mono ? 7 : 6.6, mono ? 1.5 : 1.1, 0, mono ? -0.2 : 0.55, -0.6, L.plane, L.planeUnder));
    if (!mono) { p.push(...wing(6.2, 1.1, 0, -0.35, -0.5, L.plane, L.planeUnder)); for (const x of [-2.2, 2.2]) p.push(box(0.06, 0.9, 0.06, x, 0.1, -0.5, '#4a4436')); }
    p.push(box(2.4, 0.1, 0.8, 0, 0.05, 2.2, L.plane), box(0.1, 0.9, 0.8, 0, 0.45, 2.3, L.plane));
    p.push(cyl(0.24, 0.3, 0, 0.42, -0.2, '#2a2e30', 'y', 8));
    p.push(...insignia(L.insignia, 2.4, mono ? -0.13 : 0.62, -0.6, 0.45), ...insignia(L.insignia, -2.4, mono ? -0.13 : 0.62, -0.6, 0.45));
    return mergeGeometries(p)!;
  },
  // a bomber: twin engines (four late in the period), glazed nose
  bmb: (L, mono) => {
    const p: THREE.BufferGeometry[] = [cyl(0.7, 10, 0, 0, 0, L.plane, 'z', 10, 0.45), cyl(0.5, 0.8, 0, 0, -5, '#9ab0b8', 'z', 10, 0.7)];
    p.push(...wing(16, 2.4, 0, 0.1, -0.8, L.plane, L.planeUnder));
    const engines = mono ? [-5.2, -2.4, 2.4, 5.2] : [-3, 3];
    for (const x of engines) { p.push(cyl(0.36, 2.2, x, 0, -1.8, L.plane, 'z', 8)); p.push(box(0.06, 1.6, 0.08, x, 0, -2.95, '#6a5a44')); }
    p.push(box(5, 0.1, 1.4, 0, 0.1, 4.4, L.plane), box(0.1, 1.6, 1.2, 0, 0.8, 4.6, L.plane));
    p.push(...insignia(L.insignia, 5.8, 0.18, -0.8, 0.7), ...insignia(L.insignia, -5.8, 0.18, -0.8, 0.7));
    return mergeGeometries(p)!;
  },
  // a reconnaissance two-seater with a long wing
  rcn: (L, mono) => {
    const p: THREE.BufferGeometry[] = [cyl(0.4, 6, 0, 0, 0, L.plane, 'z', 10, 0.25), box(0.08, 1.8, 0.12, 0, 0, -3.1, '#6a5a44')];
    p.push(...wing(9, 1.3, 0, mono ? 0.4 : 0.55, -0.6, L.plane, L.planeUnder));
    if (!mono) p.push(...wing(8, 1.2, 0, -0.35, -0.5, L.plane, L.planeUnder));
    p.push(box(2.6, 0.1, 0.8, 0, 0.05, 2.6, L.plane), box(0.1, 0.9, 0.8, 0, 0.45, 2.7, L.plane));
    p.push(...insignia(L.insignia, 3.1, mono ? 0.47 : 0.62, -0.6, 0.45), ...insignia(L.insignia, -3.1, mono ? 0.47 : 0.62, -0.6, 0.45));
    return mergeGeometries(p)!;
  },
  // a flying boat: a hull for a fuselage, floats under the wing
  nav: (L) => {
    const p: THREE.BufferGeometry[] = [box(1.3, 1.1, 10, 0, 0, 0, L.plane), box(1.2, 0.3, 9, 0, -0.6, 0, '#4a4e50')];
    p.push(...wing(18, 2.2, 0, 1.3, -0.5, L.plane, L.planeUnder));
    for (const x of [-2.6, 2.6]) { p.push(cyl(0.34, 2.2, x, 1.3, -1.6, L.plane, 'z', 8)); p.push(box(0.06, 1.6, 0.08, x, 1.3, -2.75, '#6a5a44')); }
    for (const x of [-7, 7]) p.push(box(0.4, 0.3, 1.4, x, 0.2, -0.5, L.plane));
    p.push(box(4.6, 0.1, 1.2, 0, 0.6, 4.6, L.plane), box(0.1, 1.6, 1.2, 0, 1.3, 4.7, L.plane));
    p.push(...insignia(L.insignia, 6.2, 1.38, -0.5, 0.7), ...insignia(L.insignia, -6.2, 1.38, -0.5, 0.7));
    return mergeGeometries(p)!;
  },
  // a transport: a stubby airliner in military paint
  trn: (L) => {
    const p: THREE.BufferGeometry[] = [cyl(0.9, 10, 0, 0, 0, L.plane, 'z', 10, 0.55), ...wing(15, 2.4, 0, -0.35, -0.6, L.plane, L.planeUnder)];
    for (const x of [-2.8, 2.8]) { p.push(cyl(0.4, 1.8, x, -0.3, -1.5, L.plane, 'z', 8)); p.push(box(0.06, 1.8, 0.08, x, -0.3, -2.5, '#6a5a44')); }
    p.push(box(5, 0.1, 1.4, 0, 0.2, 4.4, L.plane), box(0.1, 1.8, 1.4, 0, 1, 4.5, L.plane));
    p.push(...insignia(L.insignia, 5, -0.27, -0.6, 0.65), ...insignia(L.insignia, -5, -0.27, -0.6, 0.65));
    return mergeGeometries(p)!;
  },
};

const cache = new Map<string, THREE.BufferGeometry>();

/** A ship of a class ('bb', 'cr', 'sub', 'cv', 'tr') in a nation's livery. */
export function shipGeometry(cls: string, tag: string, nationColor: string): THREE.BufferGeometry | null {
  const key = `ship:${cls}:${tag}`;
  let g = cache.get(key);
  if (g) return g;
  const b = SHIPS[cls];
  if (!b) return null;
  g = b(livery(tag, nationColor));
  g.computeBoundingSphere();
  cache.set(key, g);
  return g;
}

/** An aircraft of a type ('ftr', 'bmb', 'rcn', 'nav', 'trn') in a nation's colours; monoplanes from the 1930s. */
export function planeGeometry(type: string, tag: string, nationColor: string, year: number, communist = false): THREE.BufferGeometry | null {
  const mono = year >= 1934;
  const key = `plane:${type}:${tag}:${mono ? 1 : 0}:${communist ? 1 : 0}`;
  let g = cache.get(key);
  if (g) return g;
  const b = PLANES[type];
  if (!b) return null;
  const L = livery(tag, nationColor);
  if (communist && tag === 'RUS') L.insignia = LIVERIES.SOV.insignia!;
  g = b(L, mono);
  g.computeBoundingSphere();
  cache.set(key, g);
  return g;
}
