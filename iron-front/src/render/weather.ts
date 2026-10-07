// The weather and natural disasters on the map, drawn in 3D: banks of cloud drifting over the provinces where the
// day's weather is poor (dark and heavy in storms), rain streaking down beneath them, snow drifting down, and the
// disasters — a hurricane's turning spiral with its eye, the column and ash of an eruption, fires and their smoke,
// the dust of an earthquake, flood water spreading over the fields and drought parching them.
//
// Nothing appears or vanishes at once: every province's weather eases towards the day's (so a front rolls in and
// clears over seconds), and every disaster builds up over its first days, holds, and dies away over its last.
//
// Rain, snow and clouds are each one draw call: the particles are laid on a grid fixed to the world around the view
// (so they do not swim as the camera moves), and each looks up in the GPU which province it is over and how heavy
// the weather there is, so the effects keep to the provinces that have them.
import * as THREE from 'three';
import { MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, pxToWorld, nearestCopy, type MapData } from '../map/world';
import { groundAt } from './ground';
import { PROV_TEX_W, type Terrain } from './terrain';
import type { MapRenderer } from './MapRenderer';

/** Engine weather codes (see Weather.cs): Clear, Overcast, Rain, Storm, Snow, Blizzard, Mud, Heat, Monsoon, Fog. */
const WX_RAIN = [0, 0, 0.55, 1, 0, 0, 0.15, 0, 0.85, 0];
const WX_SNOW = [0, 0, 0, 0, 0.6, 1, 0, 0, 0, 0];
const WX_CLOUD = [0, 0.45, 0.7, 1, 0.7, 1, 0.3, 0, 0.9, 0.35];
const WX_DARK = [0, 0.1, 0.35, 1, 0.25, 0.7, 0.1, 0, 0.6, 0];

/** How long each kind of disaster shows on the map (days), and how it shows. */
const DURATION: Record<string, number> = {
  Earthquake: 10, Flood: 50, Hurricane: 14, Drought: 160, Famine: 120, Fire: 12, Explosion: 6, Eruption: 45,
};

/** Rise over the first quarter, hold, die away over the last third: 0–1. */
function envelope(age: number, dur: number) {
  if (age < 0 || age > dur) return 0;
  const rise = Math.max(1.5, dur * 0.25), fall = dur * 0.35;
  const a = Math.min(1, age / rise), b = Math.min(1, (dur - age) / fall);
  const s = (x: number) => x * x * (3 - 2 * x);
  return s(a) * s(b);
}

/** GLSL: the province under a world point, and a province's row in the weather texture. */
const LOOKUP = /* glsl */ `
  uniform highp usampler2D uIds;
  uniform sampler2D uWx;
  uniform vec2 uMapSize;
  uniform vec2 uWorld;
  uniform float uPerPx;
  vec4 wxAt(vec2 xz) {
    vec2 px = (xz + uWorld * 0.5) / uPerPx;
    px.x = mod(px.x, uMapSize.x);
    if (px.y < 0.0 || px.y >= uMapSize.y) return vec4(0.0);
    uint id = texelFetch(uIds, ivec2(px), 0).r;
    if (id == 0u) {
      // over the sea: the weather of the coast nearby carries out a little way
      return vec4(0.0);
    }
    int i = int(id);
    return texelFetch(uWx, ivec2(i % ${PROV_TEX_W}, i / ${PROV_TEX_W}), 0);
  }
  float hash1(float n) { return fract(sin(n) * 43758.5453); }
`;

/** A soft, lumpy puff of cloud (or smoke), drawn once on a canvas. */
function puffTexture(): THREE.Texture {
  const S = 128;
  const c = document.createElement('canvas');
  c.width = c.height = S;
  const g = c.getContext('2d')!;
  const img = g.createImageData(S, S);
  const rnd = (x: number, y: number) => {
    const n = Math.sin(x * 127.1 + y * 311.7) * 43758.5453;
    return n - Math.floor(n);
  };
  const noise = (x: number, y: number) => {
    const xi = Math.floor(x), yi = Math.floor(y), fx = x - xi, fy = y - yi;
    const sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
    const a = rnd(xi, yi), b = rnd(xi + 1, yi), cc = rnd(xi, yi + 1), d = rnd(xi + 1, yi + 1);
    return (a + (b - a) * sx) * (1 - sy) + (cc + (d - cc) * sx) * sy;
  };
  for (let y = 0; y < S; y++) {
    for (let x = 0; x < S; x++) {
      const u = x / S - 0.5, v = y / S - 0.5;
      const r = Math.hypot(u, v) * 2;
      let f = 0, amp = 0.5, fr = 4;
      for (let o = 0; o < 5; o++) { f += noise(x / S * fr + 10, y / S * fr + 3) * amp; amp *= 0.5; fr *= 2; }
      const a = Math.max(0, 1 - r * r * 1.1) * Math.max(0, Math.min(1, (f - 0.28) * 2.2));
      const k = (y * S + x) * 4;
      // lit from above: the tops bright, the undersides grey
      const shade = 0.78 + 0.22 * (1 - y / S) + (f - 0.5) * 0.25;
      img.data[k] = img.data[k + 1] = img.data[k + 2] = Math.round(255 * Math.min(1, shade));
      img.data[k + 3] = Math.round(255 * a);
    }
  }
  g.putImageData(img, 0, 0);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

interface Emitter {
  kind: 'plume' | 'fire' | 'dust';
  x: number;
  z: number;
  k: number; // intensity 0–1
  seed: number;
}

export class WeatherFx {
  group = new THREE.Group();
  private tex: THREE.DataTexture;
  private data: Uint8Array;
  /** Per province: the day's targets and where each channel stands now (rain, snow, cloud, darkness). */
  private target: Float32Array;
  private cur: Float32Array;
  /** Per province: flood and drought as they spread and recede (shown by the terrain itself). */
  private surfTarget: Float32Array;
  private surf: Float32Array;
  private n: number;
  private rain: THREE.LineSegments;
  private snow: THREE.Points;
  private clouds: THREE.Mesh;
  private shared: Record<string, THREE.IUniform>;
  private storms: { mesh: THREE.Mesh; x: number; z: number; k: number }[] = [];
  private stormMat: THREE.ShaderMaterial;
  private emitters: Emitter[] = [];
  private smoke: THREE.InstancedMesh;
  private flame: THREE.InstancedMesh;
  private fx: (string | number)[][] = [];
  private day = 0;
  private wxCodes = '';
  private active = false;
  private busy = false;
  private lastT = 0;

  constructor(private r: MapRenderer, private map: MapData, private terrain: Terrain) {
    this.n = map.provinces.length;
    const rows = Math.ceil(this.n / PROV_TEX_W);
    this.data = new Uint8Array(PROV_TEX_W * rows * 4);
    this.tex = new THREE.DataTexture(this.data, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    this.tex.magFilter = this.tex.minFilter = THREE.NearestFilter;
    this.tex.needsUpdate = true;
    this.target = new Float32Array(this.n * 4);
    this.cur = new Float32Array(this.n * 4);
    this.surfTarget = new Float32Array(this.n * 2);
    this.surf = new Float32Array(this.n * 2);
    this.shared = {
      uIds: terrain.uniforms.uIds,
      uMapSize: terrain.uniforms.uMapSize,
      uWx: { value: this.tex },
      uWorld: { value: new THREE.Vector2(WORLD_W, WORLD_H) },
      uPerPx: { value: WORLD_PER_PX },
      uTime: { value: 0 },
      uCenter: { value: new THREE.Vector3() },
      uSpan: { value: 10 },
      uHeight: { value: 3 },
      uCamH: { value: 10 },
    };
    this.rain = this.buildRain();
    this.snow = this.buildSnow();
    this.clouds = this.buildClouds();
    this.stormMat = this.buildStormMaterial();
    const puff = puffTexture();
    const billboard = (additive: boolean, max: number) => {
      const geo = new THREE.PlaneGeometry(1, 1);
      geo.setAttribute('aTint', new THREE.InstancedBufferAttribute(new Float32Array(max * 4), 4));
      const mat = new THREE.ShaderMaterial({
        transparent: true,
        depthWrite: false,
        blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending,
        uniforms: { uPuff: { value: puff } },
        vertexShader: /* glsl */ `
          attribute vec4 aTint;
          varying vec2 vUv;
          varying vec4 vTint;
          void main() { vUv = uv; vTint = aTint; gl_Position = projectionMatrix * modelViewMatrix * instanceMatrix * vec4(position, 1.0); }`,
        fragmentShader: /* glsl */ `
          uniform sampler2D uPuff;
          varying vec2 vUv;
          varying vec4 vTint;
          void main() {
            vec4 t = texture2D(uPuff, vUv);
            gl_FragColor = vec4(vTint.rgb * t.rgb, t.a * vTint.a);
          }`,
      });
      const m = new THREE.InstancedMesh(geo, mat, max);
      m.count = 0;
      m.frustumCulled = false;
      m.renderOrder = 7;
      return m;
    };
    this.smoke = billboard(false, 600);
    this.flame = billboard(true, 400);
    this.group.add(this.clouds, this.rain, this.snow, this.smoke, this.flame);
    r.scene.add(this.group);
  }

  // ---- the day's weather and disasters ---------------------------------------------------------------------------

  /** Today's weather codes, one character per province (as the engine sends them). */
  setWeather(wx: string) {
    if (wx === this.wxCodes) return;
    this.wxCodes = wx;
    for (let i = 1; i < this.n && i < wx.length; i++) {
      const c = wx.charCodeAt(i) - 48;
      if (c < 0 || c > 9) continue;
      this.target[i * 4] = WX_RAIN[c];
      this.target[i * 4 + 1] = WX_SNOW[c];
      this.target[i * 4 + 2] = WX_CLOUD[c];
      this.target[i * 4 + 3] = WX_DARK[c];
    }
    this.active = true;
  }

  /** Disasters of the last months: [kind, day struck, provinces…]; `day` is today. */
  setDisasters(fx: (string | number)[][] | undefined, day: number) {
    this.fx = fx ?? [];
    this.day = day;
    this.active = true;
  }

  // ---- building the effects -------------------------------------------------------------------------------------

  private buildRain() {
    const N = 9000;
    const pos = new Float32Array(N * 2 * 3), seed = new Float32Array(N * 2 * 4);
    for (let i = 0; i < N; i++) {
      const a = Math.random(), b = Math.random(), c = Math.random(), d = Math.random();
      for (let e = 0; e < 2; e++) {
        seed.set([a, b, c, e], (i * 2 + e) * 4);
        pos.set([d, 0, 0], (i * 2 + e) * 3);
      }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    g.setAttribute('aSeed', new THREE.BufferAttribute(seed, 4));
    const m = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: this.shared,
      vertexShader: /* glsl */ `
        ${LOOKUP}
        uniform float uTime, uSpan, uHeight, uCamH;
        uniform vec3 uCenter;
        in vec4 aSeed;
        out float vA;
        void main() {
          // a drop's place on a grid fixed to the world, wrapped around the view
          vec2 cell = vec2(aSeed.x, aSeed.y) * uSpan;
          vec2 xz = uCenter.xz + (fract((cell - uCenter.xz) / uSpan) - 0.5) * uSpan;
          vec4 w = wxAt(xz);
          float heavy = w.r;
          float fall = uHeight * 2.4;
          float y = uCenter.y + mod(aSeed.z * uHeight - uTime * fall, uHeight);
          float len = uHeight * 0.05 * (0.6 + heavy);
          // slanting in the wind
          vec3 p = vec3(xz.x + (y - uCenter.y) * 0.18, y + aSeed.w * len, xz.y);
          p.x -= aSeed.w * len * 0.18;
          float on = step(position.x, heavy * 0.55);
          float edge = 1.0 - smoothstep(0.35, 0.5, length((xz - uCenter.xz) / uSpan));
          vA = on * edge * (0.16 + 0.2 * heavy) * (1.0 - aSeed.w * 0.6);
          gl_Position = projectionMatrix * viewMatrix * vec4(p, 1.0);
          if (on < 0.5) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        }`,
      fragmentShader: /* glsl */ `
        in float vA;
        out vec4 fragColor;
        void main() { fragColor = vec4(0.62, 0.68, 0.74, vA); }`,
    });
    const l = new THREE.LineSegments(g, m);
    l.frustumCulled = false;
    return l;
  }

  private buildSnow() {
    const N = 7000;
    const pos = new Float32Array(N * 3), seed = new Float32Array(N * 4);
    for (let i = 0; i < N; i++) {
      seed.set([Math.random(), Math.random(), Math.random(), Math.random()], i * 4);
      pos.set([Math.random(), 0, 0], i * 3);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    g.setAttribute('aSeed', new THREE.BufferAttribute(seed, 4));
    const m = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: this.shared,
      vertexShader: /* glsl */ `
        ${LOOKUP}
        uniform float uTime, uSpan, uHeight;
        uniform vec3 uCenter;
        in vec4 aSeed;
        out float vA;
        void main() {
          vec2 cell = vec2(aSeed.x, aSeed.y) * uSpan;
          vec2 xz = uCenter.xz + (fract((cell - uCenter.xz) / uSpan) - 0.5) * uSpan;
          float heavy = wxAt(xz).g;
          float y = uCenter.y + mod(aSeed.z * uHeight - uTime * uHeight * 0.22, uHeight);
          // flakes drift and flutter as they fall; in a blizzard they are driven sideways
          float t = uTime * (0.6 + aSeed.w) + aSeed.x * 40.0;
          vec3 p = vec3(xz.x + sin(t) * uSpan * 0.004 + (y - uCenter.y) * heavy * 0.5, y, xz.y + cos(t * 0.7) * uSpan * 0.004);
          float on = step(position.x, heavy);
          float edge = 1.0 - smoothstep(0.35, 0.5, length((xz - uCenter.xz) / uSpan));
          vA = on * edge * 0.85;
          vec4 mv = viewMatrix * vec4(p, 1.0);
          gl_Position = projectionMatrix * mv;
          gl_PointSize = clamp((0.6 + aSeed.w) * 22.0 / max(0.5, -mv.z), 1.5, 7.0);
          if (on < 0.5) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        }`,
      fragmentShader: /* glsl */ `
        in float vA;
        out vec4 fragColor;
        void main() {
          float d = length(gl_PointCoord - 0.5);
          fragColor = vec4(0.97, 0.98, 1.0, vA * (1.0 - smoothstep(0.25, 0.5, d)));
        }`,
    });
    const pts = new THREE.Points(g, m);
    pts.frustumCulled = false;
    return pts;
  }

  private buildClouds() {
    // camera-facing puffs on a world grid; each fades with the cloud cover of the province below it
    const G = 44, N = G * G;
    const quad = new THREE.PlaneGeometry(1, 1);
    const g = new THREE.InstancedBufferGeometry();
    g.index = quad.index;
    g.setAttribute('position', quad.getAttribute('position'));
    g.setAttribute('uv', quad.getAttribute('uv'));
    const cell = new Float32Array(N * 4);
    for (let i = 0; i < N; i++) cell.set([i % G, Math.floor(i / G), Math.random(), Math.random()], i * 4);
    g.setAttribute('aCell', new THREE.InstancedBufferAttribute(cell, 4));
    g.instanceCount = N;
    const tex = puffTexture();
    const m = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      transparent: true,
      depthWrite: false,
      uniforms: { ...this.shared, uPuff: { value: tex }, uGrid: { value: G }, uCell: { value: 2.6 } },
      vertexShader: /* glsl */ `
        ${LOOKUP}
        uniform float uTime, uGrid, uCell, uCamH;
        uniform vec3 uCenter;
        in vec4 aCell;
        out vec2 vUv;
        out float vA;
        out float vDark;
        void main() {
          // the cell this puff belongs to, on a grid fixed to the world (so the sky does not swim with the camera)
          // (the grid drifts east with the wind; the puffs are laid on it, so they keep moving past the camera)
          vec2 drift = vec2(uTime * 0.12, uTime * 0.025);
          vec2 origin = floor((uCenter.xz - drift) / uCell) - uGrid * 0.5;
          vec2 c = origin + aCell.xy;
          float h = hash1(dot(c, vec2(12.9898, 78.233)));
          float h2 = hash1(dot(c, vec2(39.346, 11.135)));
          vec2 xz = (c + vec2(h, h2)) * uCell + drift;
          vec4 w = wxAt(xz);
          float cover = w.b;
          float on = step(h * 0.85, cover);
          float size = uCell * (1.6 + 1.4 * h2) * (0.6 + 0.6 * cover);
          float y = 0.9 + h * 0.5 + w.a * 0.1;
          vec3 center = vec3(xz.x, y, xz.y);
          // face the camera
          vec3 right = vec3(viewMatrix[0][0], viewMatrix[1][0], viewMatrix[2][0]);
          vec3 up = vec3(viewMatrix[0][1], viewMatrix[1][1], viewMatrix[2][1]);
          vec3 p = center + (right * position.x + up * position.y) * size;
          vec4 mv = viewMatrix * vec4(p, 1.0);
          gl_Position = projectionMatrix * mv;
          // thin out towards the edge of the grid, and near the camera (so a close view is not smothered)
          float edge = 1.0 - smoothstep(0.32, 0.5, length((xz - uCenter.xz) / (uGrid * uCell)));
          float nearFade = smoothstep(1.2, 4.0, -mv.z);
          // clouds belong to the operational and strategic views: close in, the sky clears and only rain and snow fall
          float farFade = (1.0 - smoothstep(60.0, 110.0, uCamH)) * smoothstep(9.0, 18.0, uCamH);
          vA = on * cover * edge * nearFade * farFade * (0.55 + 0.35 * h2);
          vDark = w.a;
          vUv = uv;
          if (on < 0.5 || vA < 0.01) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        }`,
      fragmentShader: /* glsl */ `
        uniform sampler2D uPuff;
        in vec2 vUv;
        in float vA;
        in float vDark;
        out vec4 fragColor;
        void main() {
          vec4 t = texture(uPuff, vUv);
          vec3 col = mix(vec3(0.96, 0.96, 0.95), vec3(0.3, 0.32, 0.36), vDark * 0.85) * t.rgb;
          fragColor = vec4(col, t.a * vA);
        }`,
    });
    const mesh = new THREE.Mesh(g, m);
    mesh.frustumCulled = false;
    mesh.renderOrder = 5;
    return mesh;
  }

  private buildStormMaterial() {
    return new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      transparent: true,
      depthWrite: false,
      side: THREE.DoubleSide,
      uniforms: { uTime: this.shared.uTime, uK: { value: 0 } },
      vertexShader: /* glsl */ `
        out vec2 vUv;
        void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }`,
      fragmentShader: /* glsl */ `
        uniform float uTime, uK;
        in vec2 vUv;
        out vec4 fragColor;
        float h(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float n(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
          return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
        float fbm(vec2 p) { float s = 0.0, a = 0.5; for (int i = 0; i < 5; i++) { s += n(p) * a; p *= 2.03; a *= 0.5; } return s; }
        void main() {
          vec2 p = vUv * 2.0 - 1.0;
          float r = length(p);
          if (r > 1.0) discard;
          float ang = atan(p.y, p.x);
          // the spiral bands wind in towards the eye and turn (anticlockwise, as in the northern hemisphere)
          float sp = ang + log(r + 0.02) * 2.6 + uTime * 0.35;
          float bands = fbm(vec2(cos(sp), sin(sp)) * 2.2 + r * 3.0) * 0.7 + fbm(p * 5.0 + uTime * 0.05) * 0.4;
          float arms = smoothstep(0.35, 0.75, bands + 0.25 * cos(sp * 2.0));
          float eye = smoothstep(0.05, 0.14, r);
          float wall = 1.0 - smoothstep(0.1, 0.22, abs(r - 0.16));
          float fade = 1.0 - smoothstep(0.55, 1.0, r);
          float a = (arms * fade + wall * 0.8) * eye * uK;
          vec3 col = mix(vec3(0.92, 0.93, 0.95), vec3(0.55, 0.58, 0.62), smoothstep(0.2, 0.8, bands));
          fragColor = vec4(col, clamp(a, 0.0, 0.92));
        }`,
    });
  }

  // ---- every frame --------------------------------------------------------------------------------------------------

  frame(dt: number, t: number) {
    const rig = this.r.rig;
    const h = rig.height;
    const cx = rig.target.x, cz = rig.target.y;
    const u = this.shared;
    u.uTime.value = t;
    u.uCamH.value = h;
    const span = THREE.MathUtils.clamp(h * 2.2, 4, 26);
    u.uSpan.value = span;
    u.uHeight.value = Math.max(0.5, Math.min(2.2, h * 0.35));
    (u.uCenter.value as THREE.Vector3).set(cx, groundAt(cx, cz), cz);
    // rain and snow only close enough to be seen falling, and only when some falls in view (likewise the clouds):
    // the particle shaders cost nothing when there is nothing to draw

    // the disasters of the day: their strength now, what they add to the weather, where their effects stand
    const surfT = this.surfTarget;
    surfT.fill(0);
    const extra = new Map<number, number>();
    const storms: { x: number; z: number; k: number }[] = [];
    const em: Emitter[] = [];
    for (const f of this.fx) {
      const kind = f[0] as string, day0 = f[1] as number, provs = f.slice(2) as number[];
      const dur = DURATION[kind];
      if (!dur) continue;
      const k = envelope(this.day - day0 + 0.5, dur);
      if (k <= 0) continue;
      const lead = this.map.provinces[provs[0]];
      if (!lead) continue;
      const [x, z] = pxToWorld(lead.seedX, lead.seedY);
      for (const id of provs) {
        // (the rain that brought the flood falls in its first days; the water stays long after)
        if (kind === 'Flood') { surfT[id * 2] = Math.max(surfT[id * 2], k); extra.set(id, Math.max(extra.get(id) ?? 0, 0.7 * Math.max(0, 1 - (this.day - day0) / (dur * 0.3)))); }
        if (kind === 'Drought' || kind === 'Famine') surfT[id * 2 + 1] = Math.max(surfT[id * 2 + 1], k);
        if (kind === 'Hurricane') extra.set(id, Math.max(extra.get(id) ?? 0, k));
      }
      if (kind === 'Hurricane') storms.push({ x, z, k });
      else if (kind === 'Eruption') em.push({ kind: 'plume', x, z, k, seed: day0 });
      else if (kind === 'Fire' || kind === 'Explosion') em.push({ kind: 'fire', x, z, k, seed: day0 });
      else if (kind === 'Earthquake') em.push({ kind: 'dust', x, z, k, seed: day0 });
    }
    this.emitters = em;

    // ease every province towards its weather (and flood and drought towards theirs), by the clock on the wall so a
    // slow machine drawing few frames still sees the weather roll in over the same few seconds
    const now = performance.now();
    const real = this.lastT ? Math.min(1.5, (now - this.lastT) / 1000) : dt;
    this.lastT = now;
    const ease = 1 - Math.exp(-real / 2.2);
    const easeSurf = 1 - Math.exp(-real / 4);
    let changed = false;
    const d = this.data, tg = this.target, cur = this.cur, sf = this.surf;
    for (let i = 1; i < this.n; i++) {
      const add = extra.get(i) ?? 0;
      for (let c = 0; c < 4; c++) {
        const j = i * 4 + c;
        const want = c === 1 ? tg[j] : Math.max(tg[j], add);
        const v = cur[j] + (want - cur[j]) * ease;
        cur[j] = Math.abs(want - v) < 0.002 ? want : v;
        const b = Math.round(cur[j] * 255);
        if (d[j] !== b) { d[j] = b; changed = true; }
      }
      for (let c = 0; c < 2; c++) {
        const j = i * 2 + c;
        const v = sf[j] + (surfT[j] - sf[j]) * easeSurf;
        sf[j] = Math.abs(surfT[j] - v) < 0.002 ? surfT[j] : v;
      }
    }
    if (changed) this.tex.needsUpdate = true;
    this.terrain.setSurface(sf);
    // weather in view? (a few points around the centre of the view)
    let near = changed;
    if (!near && h < 110) {
      const ids = this.map.ids, W = MAP_W, H = this.map.height;
      for (let a = -2; a <= 2 && !near; a++) {
        for (let b = -2; b <= 2 && !near; b++) {
          const px = Math.floor((((cx + a * span * 0.2 + WORLD_W / 2) / WORLD_PER_PX) % W + W) % W);
          const py = Math.floor((cz + b * span * 0.2 + WORLD_H / 2) / WORLD_PER_PX);
          if (py < 0 || py >= H) continue;
          const id = ids[py * W + px];
          if (id && (cur[id * 4] > 0.02 || cur[id * 4 + 1] > 0.02 || cur[id * 4 + 2] > 0.05)) near = true;
        }
      }
    }
    this.busy = near;
    // what falls (and floats) in view: sampled at a few points around the centre of the view
    let rainy = false, snowy = false, cloudy = false;
    {
      const ids = this.map.ids, W = MAP_W, H = this.map.height;
      const r = Math.max(span, h * 1.4);
      for (let a = -2; a <= 2; a++) {
        for (let b = -2; b <= 2; b++) {
          const px = Math.floor((((cx + a * r * 0.25 + WORLD_W / 2) / WORLD_PER_PX) % W + W) % W);
          const py = Math.floor((cz + b * r * 0.25 + WORLD_H / 2) / WORLD_PER_PX);
          if (py < 0 || py >= H) continue;
          const id = ids[py * W + px];
          if (!id) continue;
          if (cur[id * 4] > 0.02) rainy = true;
          if (cur[id * 4 + 1] > 0.02) snowy = true;
          if (cur[id * 4 + 2] > 0.05) cloudy = true;
        }
      }
    }
    this.rain.visible = h < 45 && rainy;
    this.snow.visible = h < 45 && snowy;
    this.clouds.visible = h > 9 && h < 110 && cloudy;

    this.syncStorms(storms, cx);
    this.drawEmitters(t, cx);
  }

  /** Is anything moving in view — falling rain or snow, drifting cloud, a storm or a fire (keep the map redrawing)? */
  animating() {
    return this.active && (this.busy || this.emitters.length > 0 || this.storms.some((s) => s.mesh.visible));
  }

  private syncStorms(list: { x: number; z: number; k: number }[], camX: number) {
    while (this.storms.length < list.length) {
      const mesh = new THREE.Mesh(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2), this.stormMat.clone());
      mesh.renderOrder = 6;
      this.group.add(mesh);
      this.storms.push({ mesh, x: 0, z: 0, k: 0 });
    }
    this.storms.forEach((s, i) => {
      const w = list[i];
      s.mesh.visible = !!w;
      if (!w) return;
      // the storm grows as it gathers strength
      const radius = 5 + 7 * w.k;
      s.mesh.scale.set(radius * 2, 1, radius * 2);
      s.mesh.position.set(nearestCopy(w.x, camX), 1.25, w.z);
      const m = s.mesh.material as THREE.ShaderMaterial;
      m.uniforms.uK.value = w.k;
      m.uniforms.uTime = this.shared.uTime;
    });
  }

  /** Eruption columns, fires and their smoke, and the dust of earthquakes, as billboards rising and spreading. */
  private drawEmitters(t: number, camX: number) {
    const cam = this.r.camera;
    const q = cam.quaternion;
    const m4 = new THREE.Matrix4(), p = new THREE.Vector3(), s = new THREE.Vector3();
    const col = new THREE.Color();
    let ns = 0, nf = 0;
    const tintS = this.smoke.geometry.getAttribute('aTint') as THREE.InstancedBufferAttribute;
    const tintF = this.flame.geometry.getAttribute('aTint') as THREE.InstancedBufferAttribute;
    const smokeAt = (i: number, c: THREE.Color, a: number) => tintS.setXYZW(i, c.r, c.g, c.b, a);
    const flameAt = (i: number, c: THREE.Color, a: number) => tintF.setXYZW(i, c.r, c.g, c.b, a);
    const smokeMax = this.smoke.instanceMatrix.count, flameMax = this.flame.instanceMatrix.count;
    for (const e of this.emitters) {
      const x0 = nearestCopy(e.x, camX), z0 = e.z, g = groundAt(x0, z0);
      const rnd = (i: number, k: number) => { const n = Math.sin((i + 1) * 12.9898 + k * 78.233 + e.seed * 3.7) * 43758.5453; return n - Math.floor(n); };
      if (e.kind === 'plume') {
        // a column of ash climbing and spreading into an umbrella, glowing at the vent
        const K = Math.round(140 * e.k);
        for (let i = 0; i < K && ns < smokeMax; i++) {
          const life = (t * 0.06 + rnd(i, 1)) % 1;
          const rise = life * 2.4;
          const spread = 0.08 + life * life * 1.6;
          const a = rnd(i, 2) * Math.PI * 2;
          p.set(x0 + Math.cos(a) * spread * rnd(i, 3) + life * 0.6, g + 0.05 + rise, z0 + Math.sin(a) * spread * rnd(i, 3));
          const size = (0.25 + life * 1.1) * (0.7 + rnd(i, 4) * 0.6);
          m4.compose(p, q, s.set(size, size, size));
          this.smoke.setMatrixAt(ns, m4);
          const shade = 0.35 + 0.35 * life;
          smokeAt(ns, col.setRGB(shade, shade * 0.97, shade * 0.93), Math.min(1, e.k * 1.4) * (1 - life) * 0.85);
          ns++;
        }
        const L = Math.round(60 * e.k);
        for (let i = 0; i < L && nf < flameMax; i++) {
          const life = (t * 0.35 + rnd(i, 5)) % 1;
          const a = rnd(i, 6) * Math.PI * 2, r = rnd(i, 7) * 0.12;
          p.set(x0 + Math.cos(a) * r * (1 + life * 3), g + 0.03 + life * 0.5 * (1 - life), z0 + Math.sin(a) * r * (1 + life * 3));
          const size = 0.12 + 0.2 * (1 - life);
          m4.compose(p, q, s.set(size, size, size));
          this.flame.setMatrixAt(nf, m4);
          flameAt(nf, col.setRGB(1, 0.45 + 0.4 * (1 - life), 0.12), e.k * (1 - life));
          nf++;
        }
      } else if (e.kind === 'fire') {
        const L = Math.round(90 * e.k);
        for (let i = 0; i < L && nf < flameMax; i++) {
          const life = (t * 0.5 + rnd(i, 1)) % 1;
          const a = rnd(i, 2) * Math.PI * 2, r = 0.05 + rnd(i, 3) * 0.35;
          p.set(x0 + Math.cos(a) * r, g + 0.02 + life * 0.25, z0 + Math.sin(a) * r);
          const size = (0.1 + 0.12 * rnd(i, 4)) * (1 - life * 0.6);
          m4.compose(p, q, s.set(size, size * 1.4, size));
          this.flame.setMatrixAt(nf, m4);
          flameAt(nf, col.setRGB(1, 0.5 + 0.35 * (1 - life), 0.15), e.k * (1 - life));
          nf++;
        }
        const K = Math.round(70 * e.k);
        for (let i = 0; i < K && ns < smokeMax; i++) {
          const life = (t * 0.08 + rnd(i, 5)) % 1;
          p.set(x0 + life * 0.9 + (rnd(i, 6) - 0.5) * 0.3, g + 0.2 + life * 1.2, z0 + (rnd(i, 7) - 0.5) * 0.3);
          const size = 0.2 + life * 0.7;
          m4.compose(p, q, s.set(size, size, size));
          this.smoke.setMatrixAt(ns, m4);
          const shade = 0.22 + 0.2 * life;
          smokeAt(ns, col.setRGB(shade, shade, shade), e.k * (1 - life) * 0.8);
          ns++;
        }
      } else {
        // earthquake: dust thrown up from the shaken towns, rolling outwards and settling
        const K = Math.round(90 * e.k);
        for (let i = 0; i < K && ns < smokeMax; i++) {
          const life = (t * 0.1 + rnd(i, 1)) % 1;
          const a = rnd(i, 2) * Math.PI * 2, r = 0.1 + life * (0.6 + rnd(i, 3) * 0.8);
          p.set(x0 + Math.cos(a) * r, g + 0.04 + life * 0.18, z0 + Math.sin(a) * r);
          const size = 0.2 + life * 0.5;
          m4.compose(p, q, s.set(size, size * 0.7, size));
          this.smoke.setMatrixAt(ns, m4);
          smokeAt(ns, col.setRGB(0.62, 0.55, 0.44), e.k * (1 - life) * 0.7);
          ns++;
        }
      }
    }
    this.smoke.count = ns;
    this.flame.count = nf;
    this.smoke.visible = ns > 0;
    this.flame.visible = nf > 0;
    if (ns) { this.smoke.instanceMatrix.needsUpdate = true; tintS.needsUpdate = true; }
    if (nf) { this.flame.instanceMatrix.needsUpdate = true; tintF.needsUpdate = true; }
  }
}
