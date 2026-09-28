// The land and sea of the world as one lit 3D surface: real elevation, painted land colours, the realms' colours
// laid over them (flat from afar, a band along the borders close up, as in Hearts of Iron), the sea with its
// shelves and sun glints, fog of war, occupation stripes, and the highlights for marching and attacking.
// The mesh is built three times side by side so the map wraps east–west.
import * as THREE from 'three';
import { MAP_H, MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, type MapData } from '../map/world';
import { initGround, STEP, V_SCALE } from './ground';

export const PROV_TEX_W = 2048;
export const FLAG_STRIPES = 1, FLAG_MOVE = 2, FLAG_ATTACK = 4, FLAG_FOG = 8;

const HEADER = /* glsl */ `
precision highp usampler2D;
uniform usampler2D uIds;
uniform sampler2D uCoast;
uniform sampler2D uPaint;
uniform sampler2D uNormals;
uniform sampler2D uProvA;
uniform sampler2D uProvB;
uniform sampler2D uBorder;
uniform vec2 uMapSize;
uniform float uSelected;
uniform float uHover;
uniform float uTime;
uniform float uFar;
uniform float uPol;
uniform float uPxWorld;
uniform int uMode;
varying vec2 vMapUv;
varying vec3 vWorldP;
float gWater;
vec3 gWaterN;
vec3 gLandN;

uint ihash(uvec2 q) {
  uint h = q.x * 1597334677u ^ q.y * 3812015801u;
  h ^= h >> 15u; h *= 0x2c1b3c6du; h ^= h >> 12u; h *= 0x297a2d39u; h ^= h >> 15u;
  return h;
}
float hash21(vec2 p) { return float(ihash(uvec2(ivec2(floor(p)))) & 0xffffffu) / 16777216.0; }
float vnoise(vec2 p) {
  vec2 i = floor(p), f = fract(p);
  f = f * f * (3.0 - 2.0 * f);
  float a = hash21(i), b = hash21(i + vec2(1.0, 0.0)), c = hash21(i + vec2(0.0, 1.0)), d = hash21(i + vec2(1.0, 1.0));
  return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}
float fbm(vec2 p) {
  float v = 0.0, a = 0.5;
  for (int i = 0; i < 4; i++) { v += a * vnoise(p); p *= 2.03; a *= 0.5; }
  return v;
}
vec4 provA(uint id) { return texelFetch(uProvA, ivec2(int(id) % ${PROV_TEX_W}, int(id) / ${PROV_TEX_W}), 0); }
vec4 provB(uint id) { return texelFetch(uProvB, ivec2(int(id) % ${PROV_TEX_W}, int(id) / ${PROV_TEX_W}), 0); }
`;

const COLOUR = /* glsl */ `
{
  vec2 uvm = vMapUv;
  ivec2 ip = ivec2(clamp(uvm * uMapSize, vec2(0.0), uMapSize - 1.0));
  uint id = texelFetch(uIds, ip, 0).r;
  vec2 cs = texture(uCoast, uvm).rg;
  float sd = (cs.r * 255.0 - 128.0) / 16.0;
  float depth = cs.g * 255.0 / 3.0;
  float aa = max(fwidth(sd) * 0.9, 0.02);
  float land = smoothstep(-aa, aa, sd);
  vec2 wp = vWorldP.xz;
  float near = 1.0 - uFar;

  // ---- sea: shelves pale, the deep ocean dark, a slow swell and the glints of the sun (via the lighting)
  float dn = clamp(depth / 60.0, 0.0, 1.0);
  vec3 water = mix(vec3(0.030, 0.105, 0.135), vec3(0.006, 0.026, 0.058), sqrt(dn));
  float w1 = fbm(wp * 1.3 + vec2(uTime * 0.03, uTime * 0.02));
  float w2 = fbm(wp * 4.1 - vec2(uTime * 0.05, -uTime * 0.035));
  gWaterN = normalize(vec3((w1 - 0.5) * 0.28 + (w2 - 0.5) * 0.12, 1.0, (w2 - 0.5) * 0.28 - (w1 - 0.5) * 0.1));
  float surf = smoothstep(0.55, 1.0, sin(depth * 1.4 - uTime * 1.2)) * (1.0 - smoothstep(0.0, 6.0, depth));
  water += vec3(0.02, 0.035, 0.04) * surf * near;

  // ---- land: the painted colours, with fields, meadows and scrub close up
  vec3 paint = texture(uPaint, uvm).rgb;
  paint *= 0.9 + 0.18 * fbm(wp * 3.1 + 17.0) * (0.4 + 0.6 * near);
  paint *= 0.94 + 0.1 * vnoise(wp * 23.0) * near;
  vec4 A = provA(id);
  int flags = int(A.a * 255.0 + 0.5);
  float pol = uMode == 1 ? 0.1 : uPol;
  // close up the realm's colour gathers in a band along its borders
  float bd = texture(uBorder, uvm).r * 255.0 / 10.0;
  float band = (1.0 - smoothstep(0.4, 3.5 + 3.0 * uFar, bd)) * (id != 0u ? 1.0 : 0.0);
  if (uMode != 1) pol = max(pol, band * mix(0.6, 0.3, uFar));
  vec3 col = mix(paint, A.rgb, id != 0u ? pol : 0.0);
  if ((flags & 1) != 0) {
    vec4 B = provB(id);
    float st = step(0.5, fract((wp.x + wp.y) * (1.3 + 3.0 * near)));
    col = mix(col, B.rgb, st * max(pol, 0.5));
  }
  if ((flags & 2) != 0) col = mix(col, vec3(0.30, 0.85, 0.22), 0.32);
  if ((flags & 4) != 0) col = mix(col, vec3(0.95, 0.12, 0.06), 0.42);
  // a paper-like grain at the strategic zoom
  col *= mix(1.0, 0.92 + 0.14 * fbm(wp * 0.45), uFar);
  if ((flags & 8) != 0) col = mix(col, vec3(dot(col, vec3(0.3, 0.5, 0.2))) * vec3(0.5, 0.52, 0.56), 0.62);
  if (id != 0u && abs(float(id) - uSelected) < 0.5) col = mix(col, vec3(1.0, 0.85, 0.45), 0.22 + 0.06 * sin(uTime * 3.0));
  else if (id != 0u && abs(float(id) - uHover) < 0.5) col = mix(col, vec3(1.0), 0.1);
  // beaches, then the dark line of the coast
  col = mix(col, vec3(0.55, 0.49, 0.36), (1.0 - smoothstep(0.0, 0.8, sd)) * land * near * 0.6);

  vec3 c = mix(water, col, land);
  float outline = 1.0 - smoothstep(0.0, aa * 1.6 + 0.08, abs(sd));
  c = mix(c, vec3(0.03, 0.03, 0.028), outline * mix(0.3, 0.6, uFar));
  diffuseColor.rgb = c;
  gWater = 1.0 - land;
  gLandN = texture(uNormals, uvm).xyz * 2.0 - 1.0;
}
`;

export class Terrain {
  group = new THREE.Group();
  material: THREE.MeshStandardMaterial;
  uniforms: Record<string, THREE.IUniform>;
  provA: THREE.DataTexture;
  provB: THREE.DataTexture;
  provAData: Uint8Array;
  provBData: Uint8Array;
  private border: THREE.DataTexture;
  private borderData: Uint8Array;
  private borderKey = '';

  constructor(private map: MapData) {
    const W = map.width, H = map.height, HW = map.heightW, HH = map.heightH;
    const ids = new THREE.DataTexture(map.renderIds, W, H, THREE.RedIntegerFormat, THREE.UnsignedShortType);
    ids.internalFormat = 'R16UI';
    ids.magFilter = ids.minFilter = THREE.NearestFilter;
    ids.generateMipmaps = false;
    ids.needsUpdate = true;

    const coast = new THREE.DataTexture(map.coast, map.coastW, map.coastH, THREE.RGFormat, THREE.UnsignedByteType);
    coast.magFilter = THREE.LinearFilter;
    coast.minFilter = THREE.LinearMipmapLinearFilter;
    coast.generateMipmaps = true;
    coast.wrapS = THREE.RepeatWrapping;
    coast.needsUpdate = true;

    const rgba = new Uint8Array(HW * HH * 4);
    for (let i = 0; i < HW * HH; i++) {
      rgba[i * 4] = map.paint[i * 3];
      rgba[i * 4 + 1] = map.paint[i * 3 + 1];
      rgba[i * 4 + 2] = map.paint[i * 3 + 2];
      rgba[i * 4 + 3] = 255;
    }
    const paint = new THREE.DataTexture(rgba, HW, HH, THREE.RGBAFormat, THREE.UnsignedByteType);
    paint.colorSpace = THREE.SRGBColorSpace;
    paint.magFilter = THREE.LinearFilter;
    paint.minFilter = THREE.LinearMipmapLinearFilter;
    paint.generateMipmaps = true;
    paint.anisotropy = 8;
    paint.wrapS = THREE.RepeatWrapping;
    paint.needsUpdate = true;

    const normals = new THREE.DataTexture(this.normalMap(), HW, HH, THREE.RGBAFormat, THREE.UnsignedByteType);
    normals.magFilter = THREE.LinearFilter;
    normals.minFilter = THREE.LinearMipmapLinearFilter;
    normals.generateMipmaps = true;
    normals.wrapS = THREE.RepeatWrapping;
    normals.needsUpdate = true;

    const rows = Math.ceil(map.provinces.length / PROV_TEX_W);
    this.provAData = new Uint8Array(PROV_TEX_W * rows * 4);
    this.provBData = new Uint8Array(PROV_TEX_W * rows * 4);
    this.provA = new THREE.DataTexture(this.provAData, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    this.provB = new THREE.DataTexture(this.provBData, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    for (const t of [this.provA, this.provB]) {
      t.colorSpace = THREE.SRGBColorSpace;
      t.magFilter = t.minFilter = THREE.NearestFilter;
      t.generateMipmaps = false;
      t.needsUpdate = true;
    }
    this.borderData = new Uint8Array((W / 2) * (H / 2)).fill(255);
    this.border = new THREE.DataTexture(this.borderData, W / 2, H / 2, THREE.RedFormat, THREE.UnsignedByteType);
    this.border.magFilter = this.border.minFilter = THREE.LinearFilter;
    this.border.wrapS = THREE.RepeatWrapping;
    this.border.needsUpdate = true;

    this.uniforms = {
      uIds: { value: ids },
      uCoast: { value: coast },
      uPaint: { value: paint },
      uNormals: { value: normals },
      uProvA: { value: this.provA },
      uProvB: { value: this.provB },
      uBorder: { value: this.border },
      uMapSize: { value: new THREE.Vector2(W, H) },
      uSelected: { value: 0 },
      uHover: { value: 0 },
      uTime: { value: 0 },
      uFar: { value: 1 },
      uPol: { value: 0.8 },
      uPxWorld: { value: 0.1 },
      uMode: { value: 0 },
    };
    this.material = new THREE.MeshStandardMaterial({ roughness: 0.93, metalness: 0.0 });
    this.material.onBeforeCompile = (sh) => {
      Object.assign(sh.uniforms, this.uniforms);
      sh.vertexShader = sh.vertexShader
        .replace('#include <common>', '#include <common>\nattribute vec2 aMapUv;\nvarying vec2 vMapUv;\nvarying vec3 vWorldP;')
        .replace('#include <begin_vertex>', '#include <begin_vertex>\nvMapUv = aMapUv;\nvWorldP = (modelMatrix * vec4(transformed, 1.0)).xyz;');
      sh.fragmentShader = sh.fragmentShader
        .replace('#include <common>', '#include <common>\n' + HEADER)
        .replace('#include <color_fragment>', '#include <color_fragment>\n' + COLOUR)
        .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor = mix(roughnessFactor, 0.07, gWater);')
        .replace(
          '#include <normal_fragment_maps>',
          `#include <normal_fragment_maps>
          {
            vec3 nW = normalize(mix(gLandN, gWaterN, gWater));
            normal = normalize((viewMatrix * vec4(nW, 0.0)).xyz);
          }`,
        );
    };
    this.buildMesh();
  }

  /** World-space normals of the land from the full heightmap (the mesh itself is coarser). */
  private normalMap() {
    const m = this.map, HW = m.heightW, HH = m.heightH;
    const out = new Uint8Array(HW * HH * 4);
    const cell = (m.width / HW) * WORLD_PER_PX;
    // shading is exaggerated beyond the mesh's relief so ranges read clearly from high above, as on a relief map
    const boost = 2.4;
    const h = (x: number, y: number) => Math.max(0, m.heights[Math.max(0, Math.min(HH - 1, y)) * HW + ((x + HW) % HW)]) * V_SCALE * boost;
    for (let y = 0; y < HH; y++)
      for (let x = 0; x < HW; x++) {
        const dx = (h(x + 1, y) - h(x - 1, y)) / (2 * cell);
        const dz = (h(x, y + 1) - h(x, y - 1)) / (2 * cell);
        let nx = -dx, ny = 1, nz = -dz;
        const l = Math.hypot(nx, ny, nz);
        nx /= l; ny /= l; nz /= l;
        const o = (y * HW + x) * 4;
        out[o] = Math.round((nx * 0.5 + 0.5) * 255);
        out[o + 1] = Math.round((ny * 0.5 + 0.5) * 255);
        out[o + 2] = Math.round((nz * 0.5 + 0.5) * 255);
        out[o + 3] = 255;
      }
    return out;
  }

  private buildMesh() {
    const { gw, gh, grid } = initGround(this.map);
    const C = 64;
    for (let cy = 0; cy < gh - 1; cy += C)
      for (let cx = 0; cx < gw - 1; cx += C) {
        const w = Math.min(C, gw - 1 - cx), h = Math.min(C, gh - 1 - cy);
        const pos = new Float32Array((w + 1) * (h + 1) * 3);
        const nrm = new Float32Array((w + 1) * (h + 1) * 3);
        const uv = new Float32Array((w + 1) * (h + 1) * 2);
        for (let j = 0; j <= h; j++)
          for (let i = 0; i <= w; i++) {
            const gx = cx + i, gy = cy + j;
            const px = Math.min(gx * STEP, MAP_W), py = Math.min(gy * STEP, MAP_H);
            const k = j * (w + 1) + i;
            pos[k * 3] = px * WORLD_PER_PX - WORLD_W / 2;
            pos[k * 3 + 1] = grid[gy * gw + gx];
            pos[k * 3 + 2] = py * WORLD_PER_PX - WORLD_H / 2;
            uv[k * 2] = px / MAP_W;
            uv[k * 2 + 1] = py / MAP_H;
            const hl = grid[gy * gw + Math.max(0, gx - 1)], hr = grid[gy * gw + Math.min(gw - 1, gx + 1)];
            const hn = grid[Math.max(0, gy - 1) * gw + gx], hs = grid[Math.min(gh - 1, gy + 1) * gw + gx];
            let nx = -(hr - hl) / (2 * STEP * WORLD_PER_PX), ny = 1, nz = -(hs - hn) / (2 * STEP * WORLD_PER_PX);
            const l = Math.hypot(nx, ny, nz);
            nrm[k * 3] = nx / l; nrm[k * 3 + 1] = ny / l; nrm[k * 3 + 2] = nz / l;
          }
        const idx = new Uint32Array(w * h * 6);
        let t = 0;
        for (let j = 0; j < h; j++)
          for (let i = 0; i < w; i++) {
            const a = j * (w + 1) + i, b = a + 1, c = a + (w + 1), d = c + 1;
            idx[t++] = a; idx[t++] = c; idx[t++] = b;
            idx[t++] = b; idx[t++] = c; idx[t++] = d;
          }
        const geo = new THREE.BufferGeometry();
        geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
        geo.setAttribute('normal', new THREE.BufferAttribute(nrm, 3));
        geo.setAttribute('aMapUv', new THREE.BufferAttribute(uv, 2));
        geo.setIndex(new THREE.BufferAttribute(idx, 1));
        geo.computeBoundingSphere();
        geo.computeBoundingBox();
        // three copies: west, centre, east, so the world wraps
        for (const off of [-WORLD_W, 0, WORLD_W]) {
          const mesh = new THREE.Mesh(geo, this.material);
          mesh.position.x = off;
          mesh.receiveShadow = true;
          this.group.add(mesh);
        }
      }
  }

  upload() {
    this.provA.needsUpdate = true;
    this.provB.needsUpdate = true;
  }

  /**
   * Distance (half resolution) from every point to the nearest border between two groups (realms, or the grouping
   * of the current map mode), so the shader can lay a soft band of colour along it. Only recomputed when the
   * grouping changes.
   */
  updateBorderField() {
    const n = this.map.provinces.length;
    const group = new Uint8Array(n);
    let key = '';
    for (let i = 0; i < n; i++) {
      group[i] = this.provBData[i * 4 + 3];
      key += String.fromCharCode(group[i] + 32);
    }
    if (key === this.borderKey) return;
    this.borderKey = key;
    const W = this.map.width, w = W / 2, h = this.map.height / 2;
    const ids = this.map.renderIds;
    const land = this.map.ids;
    const G = (x: number, y: number) => {
      const i = y * 2 * W + ((x + w) % w) * 2;
      return land[i] === 0 ? -1 : group[ids[i]];
    };
    const d = new Uint16Array(w * h);
    for (let y = 0; y < h; y++)
      for (let x = 0; x < w; x++) {
        const g = G(x, y);
        let edge = false;
        if (g >= 0) {
          const l = G(x - 1, y), r = G(x + 1, y), u = y > 0 ? G(x, y - 1) : -1, b = y < h - 1 ? G(x, y + 1) : -1;
          edge = (l >= 0 && l !== g) || (r >= 0 && r !== g) || (u >= 0 && u !== g) || (b >= 0 && b !== g);
        }
        d[y * w + x] = edge ? 0 : 60000;
      }
    // two-pass chamfer distance (3-4 weights), wrapping east–west
    for (let y = 0; y < h; y++)
      for (let x = 0; x < w; x++) {
        const i = y * w + x;
        let v = d[i];
        v = Math.min(v, d[y * w + ((x + w - 1) % w)] + 3);
        if (y > 0) {
          v = Math.min(v, d[i - w] + 3, d[(y - 1) * w + ((x + w - 1) % w)] + 4, d[(y - 1) * w + ((x + 1) % w)] + 4);
        }
        d[i] = v;
      }
    for (let y = h - 1; y >= 0; y--)
      for (let x = w - 1; x >= 0; x--) {
        const i = y * w + x;
        let v = d[i];
        v = Math.min(v, d[y * w + ((x + 1) % w)] + 3);
        if (y < h - 1) {
          v = Math.min(v, d[i + w] + 3, d[(y + 1) * w + ((x + 1) % w)] + 4, d[(y + 1) * w + ((x + w - 1) % w)] + 4);
        }
        d[i] = v;
      }
    // stored as map pixels × 10 (a half-resolution step is two map pixels, three chamfer units)
    for (let i = 0; i < d.length; i++) this.borderData[i] = Math.min(255, Math.round((d[i] * 20) / 3));
    this.border.needsUpdate = true;
  }

  frame(t: number, far: number, pxWorld: number, selected: number, hover: number, physical: boolean, pol: number) {
    const u = this.uniforms;
    u.uTime.value = t;
    u.uFar.value = far;
    u.uPxWorld.value = pxWorld;
    u.uSelected.value = selected;
    u.uHover.value = hover;
    u.uMode.value = physical ? 1 : 0;
    u.uPol.value = pol;
  }
}
