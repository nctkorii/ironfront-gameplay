// The land and sea of the world as one lit 3D surface: real elevation, painted land colours, the realms' colours
// laid over them (flat from afar, a band along the borders close up, as in Hearts of Iron), the sea with its
// shelves and sun glints, fog of war, occupation stripes, and the highlights for marching and attacking.
// On a world map the mesh is built three times side by side so it wraps east–west; a regional map is built once and
// fades into a dark margin at its edges.
import * as THREE from 'three';
import { FRAME, MAP_H, MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, WRAPS, copies, type MapData } from '../map/world';

/** The map frame for the shaders: west and east longitude, the top edge's Miller y, the map's height in Miller units. */
export function frameUniform() {
  const deg = Math.PI / 180;
  const millerY = (lat: number) => 1.25 * Math.log(Math.tan(Math.PI / 4 + 0.4 * lat * deg));
  const pxPerRad = MAP_W / ((FRAME[1] - FRAME[0]) * deg);
  return new THREE.Vector4(FRAME[0], FRAME[1], millerY(FRAME[2]), MAP_H / pxPerRad);
}
import { initGround, STEP, V_SCALE } from './ground';

export const PROV_TEX_W = 2048;
export const FLAG_STRIPES = 1, FLAG_MOVE = 2, FLAG_ATTACK = 4, FLAG_FOG = 8, FLAG_SUBJECT = 16, FLAG_OUTDATED = 32, FLAG_UNKNOWN = 64;
/** Within a month's march of the selection (the week's reach is FLAG_MOVE). */
export const FLAG_FAR = 128;

/**
 * A tileable noise texture (four octaves in the four channels) baked once on the CPU: the shader samples it instead of
 * hashing value noise per pixel — the same look for a fraction of the GPU time (low-end integrated GPUs spent most of
 * the frame on the procedural noise).
 */
function noiseTexture(size = 256) {
  const data = new Uint8Array(size * size * 4);
  const lattice = (period: number, seed: number) => {
    const g = new Float32Array(period * period);
    let a = seed;
    for (let i = 0; i < g.length; i++) { a = (a * 1664525 + 1013904223) >>> 0; g[i] = a / 4294967296; }
    return g;
  };
  const octaves = [4, 8, 16, 32].map((p, i) => ({ p, g: lattice(p, 1234 + i * 777) }));
  for (let y = 0; y < size; y++)
    for (let x = 0; x < size; x++)
      octaves.forEach(({ p, g }, c) => {
        const fx = (x / size) * p, fy = (y / size) * p;
        const x0 = Math.floor(fx), y0 = Math.floor(fy);
        let tx = fx - x0, ty = fy - y0;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        const v = (xx: number, yy: number) => g[(((yy % p) + p) % p) * p + (((xx % p) + p) % p)];
        const a = v(x0, y0), b = v(x0 + 1, y0), cc = v(x0, y0 + 1), d = v(x0 + 1, y0 + 1);
        data[(y * size + x) * 4 + c] = Math.round(((a + (b - a) * tx) * (1 - ty) + (cc + (d - cc) * tx) * ty) * 255);
      });
  const t = new THREE.DataTexture(data, size, size, THREE.RGBAFormat, THREE.UnsignedByteType);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.magFilter = THREE.LinearFilter;
  t.minFilter = THREE.LinearMipmapLinearFilter;
  t.generateMipmaps = true;
  t.needsUpdate = true;
  return t;
}

const HEADER = /* glsl */ `
precision highp usampler2D;
uniform usampler2D uIds;
uniform sampler2D uCoast;
uniform sampler2D uPaint;
uniform sampler2D uNormals;
uniform sampler2D uProvA;
uniform sampler2D uProvB;
uniform sampler2D uProvC;
uniform sampler2D uNoise;
uniform sampler2D uBorder;
uniform vec2 uMapSize;
uniform float uSelected;
uniform float uHover;
uniform float uTime;
uniform float uFar;
uniform float uPol;
uniform float uPxWorld;
uniform int uMode;
uniform float uWraps;
uniform vec4 uFrame;     // west and east longitude; Miller y of the top edge; the map's height in Miller radians
uniform float uWinter;   // 0 high summer … 1 midwinter (the northern hemisphere's)
uniform vec2 uWind;      // how far the clouds have drifted (world units)
uniform float uCloudShadow;
uniform float uHour;     // local solar time at 120°E
uniform float uNightK;   // how dark the night side is drawn (0 = always day)
varying vec2 vMapUv;
varying vec3 vWorldP;
float gWater;
vec3 gWaterN;
vec3 gLandN;
float gNight;

float latAt(float v) {
  float my = uFrame.z - v * uFrame.w;
  return (atan(exp(my / 1.25)) - 0.78539816) / 0.4 * 57.2957795;
}
/** Night on the map at this longitude: 0 by day, 1 in the dead of night (a soft dusk and dawn between). */
float nightAt(float lonDeg) {
  float solar = uHour + (lonDeg - 120.0) / 15.0;
  float sunAlt = cos((solar - 12.0) / 24.0 * 6.2831853);
  return (1.0 - smoothstep(-0.28, 0.18, sunAlt)) * uNightK;
}
/** The drifting cloud field (shared by the clouds overhead and their shadows on the ground): 0 clear … 1 overcast. */
float cloudField(vec2 p) {
  vec4 n = texture(uNoise, p * 0.028 + uWind * 0.028);
  vec4 m = texture(uNoise, p * 0.13 + uWind * 0.1 + 0.37);
  float f = dot(n, vec4(0.5, 0.3, 0.14, 0.06)) * 0.72 + dot(m, vec4(0.0, 0.45, 0.35, 0.2)) * 0.28;
  return smoothstep(0.56, 0.8, f);
}

uint ihash(uvec2 q) {
  uint h = q.x * 1597334677u ^ q.y * 3812015801u;
  h ^= h >> 15u; h *= 0x2c1b3c6du; h ^= h >> 12u; h *= 0x297a2d39u; h ^= h >> 15u;
  return h;
}
float hash21(vec2 p) { return float(ihash(uvec2(ivec2(floor(p)))) & 0xffffffu) / 16777216.0; }
// value noise and fbm from the baked texture (one fetch each instead of 4–16 hashes)
float vnoise(vec2 p) { return texture(uNoise, p * (1.0 / 32.0)).a; }
float fbm(vec2 p) {
  vec4 n = texture(uNoise, p * (1.0 / 4.0));
  return dot(n, vec4(0.5, 0.25, 0.125, 0.0625)) / 0.9375 * 0.9375;
}
vec4 provA(uint id) { return texelFetch(uProvA, ivec2(int(id) % ${PROV_TEX_W}, int(id) / ${PROV_TEX_W}), 0); }
vec4 provB(uint id) { return texelFetch(uProvB, ivec2(int(id) % ${PROV_TEX_W}, int(id) / ${PROV_TEX_W}), 0); }
vec4 provC(uint id) { return texelFetch(uProvC, ivec2(int(id) % ${PROV_TEX_W}, int(id) / ${PROV_TEX_W}), 0); }
`;

const COLOUR = /* glsl */ `
{
  vec2 uvm = vMapUv;
  // the province under this point, taken from the four nearest map pixels by their bilinear weights (the id with the
  // most weight wins), so edges run smoothly between pixel centres instead of in square steps close up
  uint id;
  {
    vec2 fp = uvm * uMapSize - 0.5;
    vec2 f = fract(fp);
    ivec2 i0 = ivec2(floor(fp));
    int W = int(uMapSize.x), H = int(uMapSize.y);
    int x0 = (i0.x % W + W) % W, x1 = (x0 + 1) % W;
    int y0 = clamp(i0.y, 0, H - 1), y1 = clamp(i0.y + 1, 0, H - 1);
    uint a = texelFetch(uIds, ivec2(x0, y0), 0).r, b = texelFetch(uIds, ivec2(x1, y0), 0).r;
    uint c = texelFetch(uIds, ivec2(x0, y1), 0).r, d = texelFetch(uIds, ivec2(x1, y1), 0).r;
    float wa = (1.0 - f.x) * (1.0 - f.y), wb = f.x * (1.0 - f.y), wc = (1.0 - f.x) * f.y, wd = f.x * f.y;
    float sa = wa + (b == a ? wb : 0.0) + (c == a ? wc : 0.0) + (d == a ? wd : 0.0);
    float sb = wb + (a == b ? wa : 0.0) + (c == b ? wc : 0.0) + (d == b ? wd : 0.0);
    float sc = wc + (a == c ? wa : 0.0) + (b == c ? wb : 0.0) + (d == c ? wd : 0.0);
    float sd4 = wd + (a == d ? wa : 0.0) + (b == d ? wb : 0.0) + (c == d ? wc : 0.0);
    id = a; float best = sa;
    if (sb > best) { id = b; best = sb; }
    if (sc > best) { id = c; best = sc; }
    if (sd4 > best) { id = d; }
  }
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
  // the swell only close up: from afar it would alias into glitter
  float swell = near * near;
  gWaterN = normalize(vec3(((w1 - 0.5) * 0.28 + (w2 - 0.5) * 0.12) * swell, 1.0, ((w2 - 0.5) * 0.28 - (w1 - 0.5) * 0.1) * swell));
  float surf = smoothstep(0.55, 1.0, sin(depth * 1.4 - uTime * 1.2)) * (1.0 - smoothstep(0.0, 6.0, depth));
  water += vec3(0.02, 0.035, 0.04) * surf * near;

  // ---- land: the painted colours with the relief carved into them, bare rock on the steep slopes, snow above the snow
  // line (and over the northern plains in winter), forest canopy, fields and dunes. Each detail shows once it spans a
  // few pixels on screen, so the land is detailed at every zoom rather than only close up.
  vec3 paint = texture(uPaint, uvm).rgb;
  vec4 nA = texture(uNormals, uvm);
  vec3 lnrm = nA.xyz * 2.0 - 1.0;
  float cavity = nA.a;
  float steep = 1.0 - smoothstep(0.5, 0.9, lnrm.y);
  float elev = max(0.0, vWorldP.y - 0.004) / ${V_SCALE};
  float lat = latAt(uvm.y);
  float pxw = max(uPxWorld, 1e-5);
  #define DF(f) smoothstep(2.5, 9.0, 1.0 / ((f) * pxw))
  paint *= 0.9 + 0.18 * fbm(wp * 3.1 + 17.0) * (0.4 + 0.6 * DF(3.1));
  paint *= 0.94 + 0.1 * vnoise(wp * 23.0) * DF(23.0);
  float forest;
  {
    // woodland (the painted dark greens): a mottled canopy of crowns and clearings
    float green = paint.g - max(paint.r, paint.b);
    forest = smoothstep(0.015, 0.06, green) * (1.0 - smoothstep(0.14, 0.3, paint.g));
    float crowns = fbm(wp * 42.0) * 0.6 + vnoise(wp * 140.0) * 0.4;
    paint *= mix(1.0, 0.68 + 0.46 * crowns, forest * max(DF(42.0), 0.35));
    paint = mix(paint, paint * vec3(0.84, 1.0, 0.86), forest * 0.4);
    // sand seas: long dune ripples
    float sand = smoothstep(0.06, 0.16, paint.r - paint.b) * smoothstep(0.2, 0.4, paint.r) * (1.0 - forest);
    float dune = sin(wp.x * 38.0 + wp.y * 12.0 + fbm(wp * 4.0) * 9.0) * 0.5 + 0.5;
    paint *= mix(1.0, 0.88 + 0.18 * dune, sand * DF(38.0));
    // open farmland: a patchwork of fields, a little paler and yellower in late summer
    float farm = smoothstep(0.02, 0.05, green) * smoothstep(0.12, 0.2, paint.g) * (1.0 - forest) * (1.0 - steep);
    vec2 fc = floor(wp * 9.0 + vec2(fbm(wp * 2.0), fbm(wp * 2.0 + 7.0)) * 3.0);
    float field = hash21(fc);
    paint *= mix(1.0, 0.86 + 0.26 * field, farm * DF(9.0) * 0.85);
    paint = mix(paint, paint * vec3(1.06, 1.0, 0.82), farm * field * 0.3);
  }
  {
    // bare rock on the steep slopes and the high ranges: grey-brown strata, scree below
    float rockAmt = clamp(steep * 1.35 + smoothstep(3400.0, 5600.0, elev) * 0.45 - forest * 0.5, 0.0, 1.0);
    float strata = 1.0 - abs(2.0 * fbm(vec2(wp.x * 5.0, wp.y * 5.0) + elev * 0.0035) - 1.0);
    vec3 rock = mix(vec3(0.30, 0.285, 0.26), vec3(0.50, 0.47, 0.42), strata) * (0.88 + 0.24 * vnoise(wp * 70.0) * DF(70.0));
    paint = mix(paint, rock, rockAmt * 0.8);
    // snow above the snow line (lower in the north and in winter), and over the northern plains in winter
    float snowN = fbm(wp * 2.3 + 41.0);
    float snowLine = 5700.0 - max(0.0, lat - 25.0) * 115.0 - uWinter * 1100.0;
    float snow = smoothstep(snowLine - 200.0, snowLine + 400.0, elev + (snowN - 0.5) * 1000.0) * (1.0 - steep * 0.5);
    float plainsLat = 57.0 - uWinter * 16.0;
    snow = max(snow, smoothstep(plainsLat - 2.0, plainsLat + 3.0, lat + (snowN - 0.5) * 6.0) * step(0.05, uWinter) * (1.0 - forest * 0.4));
    vec3 snowCol = mix(vec3(0.70, 0.76, 0.84), vec3(0.92, 0.94, 0.97), clamp(lnrm.y * 0.8 + 0.2 - steep * 0.4, 0.0, 1.0));
    paint = mix(paint, snowCol, clamp(snow, 0.0, 1.0));
  }
  // the relief carved into the colours: hollows and valleys darker, crests lighter
  paint *= mix(0.72, 1.2, cavity);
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
  // where the selected troops can march: strong within the week, lighter within the month
  if ((flags & 2) != 0) col = mix(col, vec3(0.30, 0.85, 0.22), 0.32);
  else if ((flags & 128) != 0) col = mix(col, vec3(0.42, 0.72, 0.30), 0.16);
  if ((flags & 4) != 0) col = mix(col, vec3(0.95, 0.12, 0.06), 0.42);
  {
    // overlays for the selection: the enemy's zone of control (red hatching), the reinforcement range (a blue wash)
    int ov = int(provC(id).a * 255.0 + 0.5);
    if ((ov & 1) != 0) {
      float hz = step(0.72, fract((wp.x + wp.y) * (2.0 + 5.0 * near)));
      col = mix(col, vec3(0.85, 0.14, 0.08), hz * 0.45 + 0.06);
    }
    if ((ov & 2) != 0) col = mix(col, vec3(0.35, 0.62, 0.95), 0.14);
    // battle plans: where a front can be drawn (amber wash), the front itself (hatched orange), the objective (gold)
    if ((ov & 4) != 0) col = mix(col, vec3(1.0, 0.78, 0.3), 0.18);
    if ((ov & 8) != 0) {
      float hf = step(0.6, fract((wp.x - wp.y) * (1.6 + 4.0 * near)));
      col = mix(col, vec3(1.0, 0.42, 0.12), 0.26 + hf * 0.22);
    }
    if ((ov & 16) != 0) col = mix(col, vec3(1.0, 0.86, 0.25), 0.42);
    // the plan's dangers (a division cut off or in a salient: red cross-hatching) and its fallback line (pale blue)
    if ((ov & 32) != 0) {
      float h1 = step(0.7, fract((wp.x + wp.y) * (1.8 + 4.0 * near)));
      float h2 = step(0.7, fract((wp.x - wp.y) * (1.8 + 4.0 * near)));
      col = mix(col, vec3(0.92, 0.1, 0.06), 0.16 + max(h1, h2) * 0.4);
    }
    if ((ov & 64) != 0) {
      float hb = step(0.66, fract((wp.x + wp.y) * (1.4 + 3.0 * near)));
      col = mix(col, vec3(0.72, 0.86, 1.0), 0.2 + hb * 0.22);
    }
  }
  // a paper-like grain at the strategic zoom
  col *= mix(1.0, 0.92 + 0.14 * fbm(wp * 0.45), uFar);
  if ((flags & 16) != 0) {
    // a subject state: fine diagonal hatching in its overlord's colour
    vec4 B2 = provB(id);
    float st2 = step(0.82, fract((wp.x - wp.y) * (2.2 + 4.0 * near)));
    col = mix(col, B2.rgb, st2 * 0.55 * max(pol, 0.4));
  }
  // (weather is drawn by its own effects layer, not painted over the provinces; disasters that lie on the land
  // itself — flood water and drought — spread over it here, from the lowest and driest ground outwards)
  {
    vec4 C = provC(id);
    float dry = C.b, flood = C.g;
    if (dry > 0.004) {
      float spread = smoothstep(0.0, 0.35, dry * 1.25 - fbm(wp * 0.7 + 3.0) * 0.55);
      float lum = dot(col, vec3(0.3, 0.5, 0.2));
      vec3 parched = mix(vec3(lum) * 1.1, vec3(0.36, 0.25, 0.11), 0.7);
      // a web of cracks in the baked ground, close up
      vec2 cc = wp * 34.0;
      vec2 ci = floor(cc), cf = fract(cc);
      float d1 = 8.0, d2 = 8.0;
      for (int yy = -1; yy <= 1; yy++) for (int xx = -1; xx <= 1; xx++) {
        vec2 o = vec2(float(xx), float(yy));
        vec2 pnt = o + vec2(hash21(ci + o), hash21(ci + o + 17.0)) - cf;
        float dd = dot(pnt, pnt);
        if (dd < d1) { d2 = d1; d1 = dd; } else if (dd < d2) d2 = dd;
      }
      float crack = 1.0 - smoothstep(0.0, 0.06, sqrt(d2) - sqrt(d1));
      col = mix(col, parched, spread * 0.8);
      col *= 1.0 - crack * 0.35 * near * spread;
    }
    if (flood > 0.004) {
      // the water rises over the low ground first, in pools that join up as it spreads
      float low = clamp(vWorldP.y * 12.0, 0.0, 0.8);
      float pools = fbm(wp * 1.1 + 7.0) * 0.6 + fbm(wp * 5.3 + 2.0) * 0.25;
      float mask = smoothstep(0.0, 0.05 + 0.1 * uFar, flood * 0.95 - pools - low * 0.6);
      // murky brown water, the sky glinting on it in slow swells
      float swell = fbm(wp * 9.0 + vec2(uTime * 0.05, uTime * 0.03));
      vec3 murk = mix(vec3(0.075, 0.068, 0.042), vec3(0.05, 0.068, 0.062), fbm(wp * 2.3));
      vec3 flooded = mix(murk, vec3(0.16, 0.2, 0.23), smoothstep(0.55, 0.8, swell) * 0.4 * near);
      // a darker line of wet ground along the water's edge
      float rim = smoothstep(0.0, 0.25, flood * 0.95 - pools - low * 0.6 + 0.08) * (1.0 - mask);
      col *= 1.0 - rim * 0.25;
      col = mix(col, flooded, mask * 0.92);
    }
  }
  // intelligence: unknown ground is dark and grey, outdated knowledge faded
  if ((flags & 64) != 0) col = mix(col, vec3(dot(col, vec3(0.3, 0.5, 0.2))) * vec3(0.42, 0.44, 0.48), 0.72);
  else if ((flags & 32) != 0) col = mix(col, vec3(dot(col, vec3(0.3, 0.5, 0.2))) * vec3(0.55, 0.57, 0.6), 0.45);
  else if ((flags & 8) != 0) col = mix(col, vec3(dot(col, vec3(0.3, 0.5, 0.2))) * vec3(0.5, 0.52, 0.56), 0.35);
  if (id != 0u && abs(float(id) - uSelected) < 0.5) col = mix(col, vec3(1.0, 0.85, 0.45), 0.22 + 0.06 * sin(uTime * 3.0));
  else if (id != 0u && abs(float(id) - uHover) < 0.5) col = mix(col, vec3(1.0), 0.1);
  // beaches, then the dark line of the coast
  col = mix(col, vec3(0.55, 0.49, 0.36), (1.0 - smoothstep(0.0, 0.8, sd)) * land * near * 0.6);

  vec3 c = mix(water, col, land);
  if (uWraps > 0.5) {
    // the ends of the world: a polar mist rather than an edge
    float polar = 1.0 - smoothstep(0.0, 0.045, uvm.y) * (1.0 - smoothstep(0.955, 1.0, uvm.y));
    c = mix(c, uvm.y < 0.5 ? vec3(0.78, 0.84, 0.88) : vec3(0.2, 0.27, 0.32), polar * 0.85);
  } else {
    // a regional map: the land and sea darken into the margin beyond the frame
    vec2 e = min(uvm, 1.0 - uvm) * uMapSize / max(uMapSize.x, uMapSize.y);
    float edge = 1.0 - smoothstep(0.0, 0.035, min(e.x, e.y));
    c = mix(c, vec3(0.012, 0.02, 0.03), edge * 0.92);
  }
  float outline = 1.0 - smoothstep(0.0, aa * 1.6 + 0.08, abs(sd));
  c = mix(c, vec3(0.03, 0.03, 0.028), outline * mix(0.3, 0.6, uFar));
  // the shadows of the clouds drifting over land and sea
  c *= 1.0 - cloudField(wp - vec2(0.9, -0.6)) * uCloudShadow;
  diffuseColor.rgb = c;
  gWater = 1.0 - land;
  gLandN = lnrm;
  gNight = nightAt(mix(uFrame.x, uFrame.y, uvm.x));
}
`;

export class Terrain {
  group = new THREE.Group();
  material: THREE.MeshStandardMaterial;
  uniforms: Record<string, THREE.IUniform>;
  provA: THREE.DataTexture;
  provB: THREE.DataTexture;
  provC: THREE.DataTexture;
  provAData: Uint8Array;
  provBData: Uint8Array;
  /** Per province: weather code (R). */
  provCData: Uint8Array;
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
    this.provCData = new Uint8Array(PROV_TEX_W * rows * 4);
    this.provC = new THREE.DataTexture(this.provCData, PROV_TEX_W, rows, THREE.RGBAFormat, THREE.UnsignedByteType);
    this.provC.magFilter = this.provC.minFilter = THREE.NearestFilter;
    this.provC.generateMipmaps = false;
    this.provC.needsUpdate = true;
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
      uProvC: { value: this.provC },
      uNoise: { value: noiseTexture() },
      uBorder: { value: this.border },
      uMapSize: { value: new THREE.Vector2(W, H) },
      uSelected: { value: 0 },
      uHover: { value: 0 },
      uTime: { value: 0 },
      uFar: { value: 1 },
      uPol: { value: 0.8 },
      uPxWorld: { value: 0.1 },
      uMode: { value: 0 },
      uWraps: { value: WRAPS ? 1 : 0 },
      uFrame: { value: frameUniform() },
      uWinter: { value: 0 },
      uWind: { value: new THREE.Vector2() },
      uCloudShadow: { value: 0 },
      uHour: { value: 10 },
      uNightK: { value: 0 },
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
          '#include <opaque_fragment>',
          `#include <opaque_fragment>
          // the palette of a war map: muted, the shadows cool and the light a little warm
          {
            float lum = dot(gl_FragColor.rgb, vec3(0.2126, 0.7152, 0.0722));
            gl_FragColor.rgb = mix(vec3(lum), gl_FragColor.rgb, 0.8);
            gl_FragColor.rgb *= mix(vec3(0.86, 0.93, 1.04), vec3(1.03, 1.0, 0.95), smoothstep(0.02, 0.35, lum));
          }
          // night: the land sinks into a deep blue dark (moonlight on the water)
          gl_FragColor.rgb = mix(gl_FragColor.rgb, gl_FragColor.rgb * vec3(0.11, 0.15, 0.26) + vec3(0.003, 0.006, 0.013), gNight);`,
        )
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

  /**
   * World-space normals of the land from the full heightmap (the mesh itself is coarser), and in alpha the land's
   * cavity: how far each point stands above or below the ground around it (valleys and hollows low, crests high), so
   * the shader can carve the relief into the colours as a relief map does.
   */
  private normalMap() {
    const m = this.map, HW = m.heightW, HH = m.heightH;
    const out = new Uint8Array(HW * HH * 4);
    const cell = (m.width / HW) * WORLD_PER_PX;
    // shading is exaggerated beyond the mesh's relief so ranges read clearly from high above, as on a relief map
    const boost = 2.4;
    const col = (x: number) => (WRAPS ? (x + HW) % HW : Math.max(0, Math.min(HW - 1, x)));
    const h = (x: number, y: number) => Math.max(0, m.heights[Math.max(0, Math.min(HH - 1, y)) * HW + col(x)]) * V_SCALE * boost;
    // the mean height round each point (two passes of a box blur, about 25 km across)
    const R = 6;
    const raw = new Float32Array(HW * HH), tmp = new Float32Array(HW * HH), mean = new Float32Array(HW * HH);
    for (let i = 0; i < raw.length; i++) raw[i] = Math.max(0, m.heights[i]);
    for (let y = 0; y < HH; y++) {
      let acc = 0;
      for (let x = -R; x <= R; x++) acc += raw[y * HW + col(x)];
      for (let x = 0; x < HW; x++) {
        tmp[y * HW + x] = acc / (2 * R + 1);
        acc += raw[y * HW + col(x + R + 1)] - raw[y * HW + col(x - R)];
      }
    }
    for (let x = 0; x < HW; x++) {
      let acc = 0;
      for (let y = -R; y <= R; y++) acc += tmp[Math.max(0, Math.min(HH - 1, y)) * HW + x];
      for (let y = 0; y < HH; y++) {
        mean[y * HW + x] = acc / (2 * R + 1);
        acc += tmp[Math.min(HH - 1, y + R + 1) * HW + x] - tmp[Math.max(0, y - R) * HW + x];
      }
    }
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
        const cav = (raw[y * HW + x] - mean[y * HW + x]) / 1400;
        out[o + 3] = Math.round(Math.max(0, Math.min(1, 0.5 + cav)) * 255);
      }
    return out;
  }

  /** Chunks of the terrain, each with three levels of detail (every vertex, every 2nd, every 4th). */
  private chunks: { lods: THREE.BufferGeometry[]; meshes: THREE.Mesh[]; cx: number; cz: number; lod: number }[] = [];

  private buildMesh() {
    const { gw, gh, grid } = initGround(this.map);
    const C = 64;
    const SKIRT = 0.06;
    for (let cy = 0; cy < gh - 1; cy += C)
      for (let cx = 0; cx < gw - 1; cx += C) {
        const w = Math.min(C, gw - 1 - cx), h = Math.min(C, gh - 1 - cy);
        const nv = (w + 1) * (h + 1);
        // perimeter vertices get a copy hanging below the surface (the skirt that hides seams between levels of detail)
        const perim: number[] = [];
        for (let i = 0; i <= w; i++) perim.push(i);
        for (let j = 1; j <= h; j++) perim.push(j * (w + 1) + w);
        for (let i = w - 1; i >= 0; i--) perim.push(h * (w + 1) + i);
        for (let j = h - 1; j >= 1; j--) perim.push(j * (w + 1));
        const total = nv + perim.length;
        const pos = new Float32Array(total * 3);
        const nrm = new Float32Array(total * 3);
        const uv = new Float32Array(total * 2);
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
        perim.forEach((src, n) => {
          const k = nv + n;
          pos[k * 3] = pos[src * 3]; pos[k * 3 + 1] = pos[src * 3 + 1] - SKIRT; pos[k * 3 + 2] = pos[src * 3 + 2];
          nrm[k * 3] = nrm[src * 3]; nrm[k * 3 + 1] = nrm[src * 3 + 1]; nrm[k * 3 + 2] = nrm[src * 3 + 2];
          uv[k * 2] = uv[src * 2]; uv[k * 2 + 1] = uv[src * 2 + 1];
        });
        const skirtOf = new Map<number, number>();
        perim.forEach((src, n) => skirtOf.set(src, nv + n));
        const aPos = new THREE.BufferAttribute(pos, 3), aNrm = new THREE.BufferAttribute(nrm, 3), aUv = new THREE.BufferAttribute(uv, 2);
        const lods: THREE.BufferGeometry[] = [];
        for (const step of [1, 2, 4]) {
          const cols: number[] = [], rows: number[] = [];
          for (let i = 0; i < w; i += step) cols.push(i);
          cols.push(w);
          for (let j = 0; j < h; j += step) rows.push(j);
          rows.push(h);
          const idx: number[] = [];
          for (let r = 0; r + 1 < rows.length; r++)
            for (let c = 0; c + 1 < cols.length; c++) {
              const a = rows[r] * (w + 1) + cols[c], b = rows[r] * (w + 1) + cols[c + 1];
              const cc = rows[r + 1] * (w + 1) + cols[c], d = rows[r + 1] * (w + 1) + cols[c + 1];
              idx.push(a, cc, b, b, cc, d);
            }
          // skirts along the four edges at this level's spacing
          const edge = (list: number[]) => {
            for (let k = 0; k + 1 < list.length; k++) {
              const a = list[k], b = list[k + 1];
              const sa = skirtOf.get(a)!, sb = skirtOf.get(b)!;
              idx.push(a, sa, b, b, sa, sb, a, b, sa, b, sb, sa);
            }
          };
          edge(cols.map((i) => i));
          edge(cols.map((i) => h * (w + 1) + i));
          edge(rows.map((j) => j * (w + 1)));
          edge(rows.map((j) => j * (w + 1) + w));
          const geo = new THREE.BufferGeometry();
          geo.setAttribute('position', aPos);
          geo.setAttribute('normal', aNrm);
          geo.setAttribute('aMapUv', aUv);
          geo.setIndex(new THREE.BufferAttribute(new Uint32Array(idx), 1));
          geo.computeBoundingSphere();
          lods.push(geo);
        }
        const meshes: THREE.Mesh[] = [];
        // on a world map three copies (west, centre, east), so the world wraps
        for (const off of copies()) {
          const mesh = new THREE.Mesh(lods[0], this.material);
          mesh.position.x = off;
          mesh.receiveShadow = true;
          this.group.add(mesh);
          meshes.push(mesh);
        }
        const bs = lods[0].boundingSphere!;
        this.chunks.push({ lods, meshes, cx: bs.center.x, cz: bs.center.z, lod: 0 });
      }
  }

  /** Pick each chunk's level of detail from its distance to the camera (a quad should span at least ~10 pixels). */
  updateLod(camera: THREE.Camera, viewportH: number) {
    const cp = camera.position;
    const pxPerUnitAt1 = viewportH / (2 * Math.tan(THREE.MathUtils.degToRad((camera as THREE.PerspectiveCamera).fov / 2)));
    const quad = STEP * WORLD_PER_PX;
    for (const ch of this.chunks) {
      for (const m of ch.meshes) {
        const dx = ch.cx + m.position.x - cp.x, dz = ch.cz - cp.z;
        const dist = Math.max(0.1, Math.hypot(dx, dz, cp.y) - 18);
        const px = (quad * pxPerUnitAt1) / dist;
        const lod = px > 10 ? 0 : px * 2 > 10 ? 1 : 2;
        if (m.geometry !== ch.lods[lod]) m.geometry = ch.lods[lod];
      }
    }
  }

  upload() {
    this.provA.needsUpdate = true;
    this.provB.needsUpdate = true;
  }

  /** The selection's overlays per province (A): 1 the enemy's zone of control, 2 within reinforcement range. */
  /**
   * The selection's overlays (zone of control, reinforcement range) and the battle plan's: the enemy border a front can
   * be drawn along, the front, the objectives, the dangers to the line, and the fallback line.
   */
  setOverlay(zoc: Iterable<number>, support: Iterable<number>, planBorder: Iterable<number> = [], planFront: Iterable<number> = [], planObjective: Iterable<number> = [],
    planDanger: Iterable<number> = [], planFallback: Iterable<number> = []) {
    const d = this.provCData;
    for (let i = 3; i < d.length; i += 4) d[i] = 0;
    for (const id of zoc) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 1;
    for (const id of support) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 2;
    for (const id of planBorder) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 4;
    for (const id of planFront) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 8;
    for (const id of planObjective) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 16;
    for (const id of planDanger) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 32;
    for (const id of planFallback) if (id * 4 + 3 < d.length) d[id * 4 + 3] |= 64;
    this.provC.needsUpdate = true;
  }

  /** Flood (G) and drought (B) per province, 0–1, as they spread and recede (from the weather layer). */
  setSurface(sf: Float32Array) {
    let changed = false;
    const d = this.provCData;
    for (let i = 1; i * 2 + 1 < sf.length && i * 4 + 2 < d.length; i++) {
      const f = Math.round(sf[i * 2] * 255), g = Math.round(sf[i * 2 + 1] * 255);
      if (d[i * 4 + 1] !== f) { d[i * 4 + 1] = f; changed = true; }
      if (d[i * 4 + 2] !== g) { d[i * 4 + 2] = g; changed = true; }
    }
    if (changed) this.provC.needsUpdate = true;
  }

  /** Today's weather, one code per province (see the engine's Weather). */
  setWeather(wx: string) {
    let changed = false;
    for (let i = 1; i < wx.length && i * 4 < this.provCData.length; i++) {
      const c = wx.charCodeAt(i) - 48;
      if (this.provCData[i * 4] !== c) { this.provCData[i * 4] = c; changed = true; }
    }
    if (changed) this.provC.needsUpdate = true;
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
