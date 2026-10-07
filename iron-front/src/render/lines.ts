// Borders, rivers and road/rail networks as ribbons laid over the relief. Each vertex carries its centre-line point,
// a mitred side direction and the side (−1/+1); the shaders widen the ribbon for the camera distance, so lines keep
// the same weight on screen. On a wrapping world map everything is built three times side by side.
import * as THREE from 'three';
import { MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, WRAPS, colPx, copies, type MapData } from '../map/world';
import { groundY } from './ground';
import { PROV_TEX_W } from './terrain';

export interface LineSpec {
  pts: ArrayLike<number>; // x, y pairs in map pixels
  a?: number;
  b?: number;
  width?: number;
  color?: [number, number, number, number];
  kind?: number; // free per-layer attribute (rail = 1, dashed…)
}

/** Build ribbon geometry from polylines in map pixels, lifted onto the ground. */
/** Split polylines where they jump across the date line (the map wraps; the jump is not a line). */
function splitAtWrap(lines: LineSpec[]): LineSpec[] {
  if (!WRAPS) return lines;
  const out: LineSpec[] = [];
  for (const l of lines) {
    let cur: number[] = [];
    for (let i = 0; i < l.pts.length / 2; i++) {
      const x = l.pts[i * 2], y = l.pts[i * 2 + 1];
      if (cur.length && Math.abs(x - cur[cur.length - 2]) > MAP_W / 2) {
        if (cur.length >= 4) out.push({ ...l, pts: cur });
        cur = [];
      }
      cur.push(x, y);
    }
    if (cur.length >= 4) out.push({ ...l, pts: cur });
  }
  return out;
}

export function ribbons(input: LineSpec[], maxSeg = 3): THREE.BufferGeometry {
  const lines = splitAtWrap(input);
  const pos: number[] = [], dir: number[] = [], extra: number[] = [], col: number[] = [], idx: number[] = [];
  for (const l of lines) {
    // densify so the ribbon follows the ground
    const src = l.pts, pts: number[] = [];
    for (let i = 0; i < src.length / 2; i++) {
      const x = src[i * 2], y = src[i * 2 + 1];
      if (i > 0) {
        const px = pts[pts.length - 2], py = pts[pts.length - 1];
        const len = Math.hypot(x - px, y - py);
        if (len < 0.05) continue;
        const k = Math.ceil(len / maxSeg);
        for (let s = 1; s < k; s++) pts.push(px + ((x - px) * s) / k, py + ((y - py) * s) / k);
      }
      pts.push(x, y);
    }
    const n = pts.length / 2;
    if (n < 2) continue;
    const base = pos.length / 3;
    let along = 0;
    for (let i = 0; i < n; i++) {
      const pi = Math.max(0, i - 1), ni = Math.min(n - 1, i + 1);
      let dx1 = pts[i * 2] - pts[pi * 2], dz1 = pts[i * 2 + 1] - pts[pi * 2 + 1];
      let dx2 = pts[ni * 2] - pts[i * 2], dz2 = pts[ni * 2 + 1] - pts[i * 2 + 1];
      const l1 = Math.hypot(dx1, dz1) || 1, l2 = Math.hypot(dx2, dz2) || 1;
      dx1 /= l1; dz1 /= l1; dx2 /= l2; dz2 /= l2;
      if (i === 0) { dx1 = dx2; dz1 = dz2; }
      if (i === n - 1) { dx2 = dx1; dz2 = dz1; }
      let tx = dx1 + dx2, tz = dz1 + dz2;
      const tl = Math.hypot(tx, tz) || 1;
      tx /= tl; tz /= tl;
      let nx = -tz, nz = tx;
      const dot = nx * -dz1 + nz * dx1;
      const sc = 1 / Math.max(0.5, Math.abs(dot) || 1);
      nx *= sc; nz *= sc;
      if (i > 0) along += Math.hypot(pts[i * 2] - pts[pi * 2], pts[i * 2 + 1] - pts[pi * 2 + 1]) * WORLD_PER_PX;
      const x = pts[i * 2] * WORLD_PER_PX - WORLD_W / 2, z = pts[i * 2 + 1] * WORLD_PER_PX - WORLD_H / 2;
      const y = groundY(colPx(pts[i * 2]), pts[i * 2 + 1]);
      for (const s of [-1, 1]) {
        pos.push(x, y, z);
        dir.push(nx, nz, s, along);
        extra.push(l.a ?? l.width ?? 1, l.b ?? l.kind ?? 0);
        const c = l.color ?? [1, 1, 1, 1];
        col.push(c[0], c[1], c[2], c[3]);
      }
    }
    for (let i = 0; i < n - 1; i++) {
      const a = base + i * 2;
      idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2);
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  g.setAttribute('aDir', new THREE.Float32BufferAttribute(dir, 4));
  g.setAttribute('aExtra', new THREE.Float32BufferAttribute(extra, 2));
  g.setAttribute('aColor', new THREE.Float32BufferAttribute(col, 4));
  g.setIndex(idx);
  g.boundingSphere = new THREE.Sphere(new THREE.Vector3(0, 0, 0), WORLD_W);
  return g;
}

/** Meshes (west, centre, east when the map wraps) sharing a geometry and material. */
export function tripled(geo: THREE.BufferGeometry, mat: THREE.Material, order: number): THREE.Group {
  const grp = new THREE.Group();
  for (const off of copies()) {
    const m = new THREE.Mesh(geo, mat);
    m.position.x = off;
    m.renderOrder = order;
    m.frustumCulled = false;
    grp.add(m);
  }
  return grp;
}

const RIBBON_VERT = /* glsl */ `
attribute vec4 aDir;
attribute vec2 aExtra;
attribute vec4 aColor;
uniform float uPx;
varying float vSide;
varying float vAlong;
varying vec2 vExtra;
varying vec4 vColor;
WIDTH_FN
void main() {
  float w = ribbonWidth();
  vec3 p = position + vec3(aDir.x, 0.0, aDir.y) * aDir.z * w;
  p.y += 0.004 + uPx * 0.6;
  vSide = aDir.z;
  vAlong = aDir.w;
  vExtra = aExtra;
  vColor = aColor;
  // (pulled towards the camera along the line of sight, so the line never sinks under a coarser patch of terrain)
  vec4 mv = modelViewMatrix * vec4(p, 1.0);
  mv.xyz *= 0.995;
  gl_Position = projectionMatrix * mv;
}
`;

/**
 * Round off a polyline traced along map pixels (Chaikin corner cutting, `n` times): the staircase of pixel edges
 * becomes a smooth curve through its middle. The ends stay where they are, so borders still meet at their junctions.
 */
export function smoothLine(src: ArrayLike<number>, n: number): number[] {
  let p = Array.from(src);
  for (let it = 0; it < n; it++) {
    const m = p.length / 2;
    if (m < 3) break;
    const q: number[] = [p[0], p[1]];
    for (let i = 0; i < m - 1; i++) {
      const x0 = p[i * 2], y0 = p[i * 2 + 1], x1 = p[i * 2 + 2], y1 = p[i * 2 + 3];
      // across the date line the segment is a jump, not a line: keep it as it is
      if (Math.abs(x1 - x0) > MAP_W / 2) { q.push(x0, y0, x1, y1); continue; }
      if (i > 0) q.push(0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1);
      if (i < m - 2) q.push(0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1);
    }
    q.push(p[p.length - 2], p[p.length - 1]);
    p = q;
  }
  return p;
}

// ---- borders ----------------------------------------------------------------------------------------

export function borderLayer(map: MapData, provB: THREE.Texture) {
  // (a closed loop only a few pixels across is a speck of an enclave: outlined, it reads as a ring on the map)
  const speck = (p: ArrayLike<number>) => {
    let x0 = Infinity, x1 = -Infinity, y0 = Infinity, y1 = -Infinity;
    for (let i = 0; i < p.length; i += 2) { x0 = Math.min(x0, p[i]); x1 = Math.max(x1, p[i]); y0 = Math.min(y0, p[i + 1]); y1 = Math.max(y1, p[i + 1]); }
    const closed = Math.hypot(p[0] - p[p.length - 2], p[1] - p[p.length - 1]) < 0.01;
    return closed && Math.max(x1 - x0, y1 - y0) < 4;
  };
  const lines: LineSpec[] = map.borders.filter((b) => !speck(b.pts)).map((b) => ({ pts: smoothLine(b.pts, 3), a: b.a, b: b.b }));
  const mat = new THREE.ShaderMaterial({
    glslVersion: THREE.GLSL3,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -2,
    polygonOffsetUnits: -2,
    uniforms: { uProvB: { value: provB }, uPx: { value: 0.1 }, uSelected: { value: 0 }, uFar: { value: 1 }, uTime: { value: 0 } },
    vertexShader: RIBBON_VERT.replace(
      'WIDTH_FN',
      /* glsl */ `
      uniform sampler2D uProvB;
      uniform float uSelected;
      varying float vKind;
      float ownerOf(float id) { int i = int(id + 0.5); return texelFetch(uProvB, ivec2(i % ${PROV_TEX_W}, i / ${PROV_TEX_W}), 0).a; }
      float ribbonWidth() {
        bool realm = aExtra.x < 0.5 || aExtra.y < 0.5 || abs(ownerOf(aExtra.x) - ownerOf(aExtra.y)) > 0.001;
        bool sel = uSelected > 0.5 && (abs(aExtra.x - uSelected) < 0.5 || abs(aExtra.y - uSelected) < 0.5);
        vKind = sel ? 2.0 : realm ? 1.0 : 0.0;
        float w = realm ? max(0.02, uPx * 1.6) : max(0.008, uPx * 0.6);
        return sel ? max(w, max(0.02, uPx * 1.6)) * 1.3 : w;
      }`,
    ),
    fragmentShader: /* glsl */ `
      precision highp float;
      uniform float uFar;
      uniform float uTime;
      in float vSide;
      in float vKind;
      out vec4 fragColor;
      void main() {
        float d = abs(vSide);
        float aa = max(fwidth(vSide) * 1.5, 0.05);
        float a = 1.0 - smoothstep(1.0 - aa, 1.0, d);
        vec4 c;
        if (vKind > 1.5) c = vec4(1.0, 0.82 + 0.1 * sin(uTime * 3.0), 0.35, a);
        else if (vKind > 0.5) c = vec4(0.04, 0.035, 0.03, a * 0.85);
        else c = vec4(0.05, 0.045, 0.04, a * 0.4 * (1.0 - smoothstep(0.55, 0.9, uFar)));
        if (c.a < 0.01) discard;
        fragColor = c;
      }`,
  });
  // the fragment's varyings come from the vertex prelude
  mat.vertexShader = mat.vertexShader.replace('varying float vKind;', 'out float vKind;');
  return { group: tripled(ribbons(lines), mat, 3), material: mat };
}

// ---- rivers -----------------------------------------------------------------------------------------

export function riverLayer(map: MapData) {
  const lines: LineSpec[] = map.rivers.map((r) => ({ pts: smoothLine(r.pts, 2), width: r.rank <= 2 ? 2.2 : r.rank <= 4 ? 1.5 : 0.9 }));
  const mat = new THREE.ShaderMaterial({
    glslVersion: THREE.GLSL3,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -1,
    polygonOffsetUnits: -1,
    uniforms: { uPx: { value: 0.1 }, uFar: { value: 1 }, uTime: { value: 0 } },
    vertexShader: RIBBON_VERT.replace('WIDTH_FN', 'float ribbonWidth() { return max(0.006, uPx * 0.9) * aExtra.x; }'),
    fragmentShader: /* glsl */ `
      precision highp float;
      uniform float uFar;
      uniform float uTime;
      in float vSide;
      in float vAlong;
      in vec2 vExtra;
      out vec4 fragColor;
      void main() {
        float d = abs(vSide);
        float aa = max(fwidth(vSide) * 1.5, 0.08);
        float a = 1.0 - smoothstep(1.0 - aa, 1.0, d);
        float keep = vExtra.x > 1.8 ? 1.0 : 1.0 - smoothstep(0.35, 0.75, uFar);
        float flow = sin(vAlong * 8.0 - uTime * 2.0 + vSide) * 0.5 + 0.5;
        // a clear blue line with darker banks and a lighter current down the middle
        vec3 c = mix(vec3(0.07, 0.17, 0.25), vec3(0.24, 0.43, 0.56), smoothstep(0.0, 0.85, 1.0 - d)) + flow * 0.03 * (1.0 - d);
        a *= 0.9 * keep;
        if (a < 0.01) discard;
        fragColor = vec4(c, a);
      }`,
  });
  return { group: tripled(ribbons(lines), mat, 2), material: mat };
}

// ---- roads and railways -------------------------------------------------------------------------------

/**
 * The transport network: road links drawn in greys and ochres by class, railways dark with sleepers (a dashed inner
 * line reads as track), and in the traffic views the width and colour carry the flow.
 */
export function networkMaterial() {
  return new THREE.ShaderMaterial({
    glslVersion: THREE.GLSL3,
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -3,
    polygonOffsetUnits: -3,
    uniforms: { uPx: { value: 0.1 }, uAlpha: { value: 1 }, uTime: { value: 0 } },
    vertexShader: RIBBON_VERT.replace('WIDTH_FN', 'float ribbonWidth() { return max(0.004, uPx * aExtra.x * 0.5); }'),
    fragmentShader: /* glsl */ `
      precision highp float;
      uniform float uAlpha;
      uniform float uPx;
      uniform float uTime;
      in float vSide;
      in float vAlong;
      in vec2 vExtra;
      in vec4 vColor;
      out vec4 fragColor;
      void main() {
        float d = abs(vSide);
        float aa = max(fwidth(vSide) * 1.5, 0.1);
        float a = 1.0 - smoothstep(1.0 - aa, 1.0, d);
        vec3 c = vColor.rgb;
        if (vExtra.y > 0.5 && vExtra.y < 1.5) {
          // railway: dark rails at the edges with sleepers across
          float sleeper = step(0.55, fract(vAlong / max(1e-4, uPx * 5.0)));
          float rail = smoothstep(0.55, 0.7, d) * (1.0 - smoothstep(0.85, 1.0, d));
          c = mix(c * 0.55 + sleeper * 0.15, vec3(0.08, 0.08, 0.09), rail);
        } else if (vExtra.y > 1.5) {
          // a march order: dashes that walk along the route
          float k = fract(vAlong / max(1e-4, uPx * 16.0) - uTime * 1.4);
          a *= smoothstep(0.0, 0.08, k) * (1.0 - smoothstep(0.55, 0.63, k));
        } else {
          c = mix(c * 0.7, c, 1.0 - d);
        }
        a *= vColor.a * uAlpha;
        if (a < 0.01) discard;
        fragColor = vec4(c, a);
      }`,
  });
}
