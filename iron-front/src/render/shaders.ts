// GLSL for the map surface and the vector border ribbons (WebGL2 / GLSL ES 3.0).

const NOISE = /* glsl */ `
float hash21(vec2 p) {
  p = fract(p * vec2(123.34, 456.21));
  p += dot(p, p + 45.32);
  return fract(p.x * p.y);
}
float vnoise(vec2 p) {
  vec2 i = floor(p), f = fract(p);
  f = f * f * (3.0 - 2.0 * f);
  float a = hash21(i), b = hash21(i + vec2(1.0, 0.0));
  float c = hash21(i + vec2(0.0, 1.0)), d = hash21(i + vec2(1.0, 1.0));
  return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}
float fbm(vec2 p) {
  float v = 0.0, a = 0.5;
  for (int i = 0; i < 4; i++) { v += a * vnoise(p); p *= 2.03; a *= 0.5; }
  return v;
}
`;

export const MAP_VERT = /* glsl */ `
out vec2 vUv;
out vec3 vWorld;
void main() {
  vUv = uv;
  vec4 w = modelMatrix * vec4(position, 1.0);
  vWorld = w.xyz;
  gl_Position = projectionMatrix * viewMatrix * w;
}
`;

export const MAP_FRAG = /* glsl */ `
precision highp float;
precision highp int;
precision highp usampler2D;
uniform usampler2D uIds;
uniform sampler2D uCoast;
uniform sampler2D uProvA;
uniform sampler2D uProvB;
uniform uint uSelected;
uniform uint uHover;
uniform float uTime;
uniform vec2 uSize;
uniform float uPxWorld;
uniform float uGrid;
in vec2 vUv;
in vec3 vWorld;
out vec4 fragColor;
${NOISE}
vec4 provTex(sampler2D t, uint id) { return texelFetch(t, ivec2(int(id) % 2048, int(id) / 2048), 0); }
void main() {
  vec2 uv = vec2(vUv.x, 1.0 - vUv.y);
  vec2 px = uv * uSize;
  ivec2 ip = ivec2(clamp(px, vec2(0.0), uSize - 1.0));
  uint id = texelFetch(uIds, ip, 0).r;
  vec2 cs = texture(uCoast, uv).rg;
  float sd = (cs.r * 255.0 - 128.0) / 16.0;
  float depth = cs.g * 255.0 / 3.0;
  float aa = max(fwidth(sd) * 0.9, 0.015);
  float land = smoothstep(-aa, aa, sd);

  // --- sea
  float dn = clamp(depth / 70.0, 0.0, 1.0);
  vec3 deep = vec3(0.066, 0.137, 0.215);
  vec3 shallow = vec3(0.168, 0.338, 0.42);
  vec3 water = mix(shallow, deep, sqrt(dn));
  float wave = fbm(vWorld.xz * 0.8 + vec2(uTime * 0.035, uTime * 0.022)) - 0.5;
  water += wave * 0.05;
  float swell = vnoise(vWorld.xz * 6.0 + vec2(uTime * 0.25, -uTime * 0.15));
  water += (swell - 0.5) * 0.018 * (1.0 - dn);
  float ring = smoothstep(0.55, 1.0, sin(depth * 1.3 - uTime * 1.1)) * (1.0 - smoothstep(0.0, 9.0, depth));
  water += ring * 0.04;
  // meridians and parallels every 15 degrees (approximate in map space)
  vec2 g = abs(fract(px / uGrid + 0.5) - 0.5) * uGrid;
  float gl = 1.0 - smoothstep(0.0, uPxWorld * 10.0 * 0.9, min(g.x, g.y));
  water = mix(water, water + vec3(0.06, 0.08, 0.09), gl * 0.35);

  // --- land
  vec4 A = provTex(uProvA, id);
  int flags = int(A.a * 255.0 + 0.5);
  vec3 col = id == 0u ? vec3(0.60, 0.585, 0.53) : A.rgb;
  if ((flags & 1) != 0) {
    vec4 B = provTex(uProvB, id);
    float st = step(0.5, fract((vWorld.x + vWorld.z) * 1.5));
    col = mix(col, B.rgb, st * 0.85);
  }
  if ((flags & 2) != 0) col = mix(col, vec3(0.55, 0.95, 0.45), 0.28);
  if ((flags & 4) != 0) col = mix(col, vec3(1.0, 0.35, 0.25), 0.35);
  if ((flags & 8) != 0) col *= 0.55;
  float n1 = fbm(vWorld.xz * 0.35);
  float n2 = vnoise(vWorld.xz * 5.0);
  col *= 0.87 + 0.17 * n1 + 0.045 * n2;
  col *= mix(0.8, 1.0, smoothstep(0.0, 3.0, sd));
  if (id != 0u && id == uSelected) col = mix(col, vec3(1.0, 0.92, 0.66), 0.3 + 0.08 * sin(uTime * 3.0));
  else if (id != 0u && id == uHover) col = mix(col, vec3(1.0), 0.14);

  vec3 c = mix(water, col, land);
  float outline = 1.0 - smoothstep(0.0, aa * 1.6 + 0.1, abs(sd));
  c = mix(c, vec3(0.09, 0.11, 0.13), outline * 0.6);
  fragColor = vec4(c, 1.0);
}
`;

export const BORDER_VERT = /* glsl */ `
uniform sampler2D uProvB;
uniform float uCountryW;
uniform float uProvW;
uniform float uSelected;
in vec2 aNormal;
in float aSide;
in vec2 aProv;
out float vSide;
out float vType;
float ownerOf(float id) {
  int i = int(id + 0.5);
  return texelFetch(uProvB, ivec2(i % 2048, i / 2048), 0).a;
}
void main() {
  float oa = ownerOf(aProv.x);
  float ob = ownerOf(aProv.y);
  bool country = aProv.x < 0.5 || aProv.y < 0.5 || abs(oa - ob) > 0.001;
  bool sel = uSelected > 0.5 && (abs(aProv.x - uSelected) < 0.5 || abs(aProv.y - uSelected) < 0.5);
  float w = country ? uCountryW : uProvW;
  vType = country ? 1.0 : 0.0;
  if (sel) { w = max(w, uCountryW) * 1.25; vType = 2.0; }
  vec3 p = position + vec3(aNormal.x, 0.0, aNormal.y) * aSide * w;
  vSide = aSide;
  gl_Position = projectionMatrix * modelViewMatrix * vec4(p, 1.0);
}
`;

export const BORDER_FRAG = /* glsl */ `
precision highp float;
uniform float uProvAlpha;
uniform float uTime;
in float vSide;
in float vType;
out vec4 fragColor;
void main() {
  float d = abs(vSide);
  float aa = max(fwidth(vSide) * 1.5, 0.05);
  float a = 1.0 - smoothstep(1.0 - aa, 1.0, d);
  vec4 c;
  if (vType > 1.5) c = vec4(1.0, 0.86 + 0.08 * sin(uTime * 3.0), 0.42, a);
  else if (vType > 0.5) c = vec4(0.07, 0.065, 0.06, a * 0.88);
  else c = vec4(0.07, 0.07, 0.07, a * uProvAlpha);
  if (c.a < 0.01) discard;
  fragColor = c;
}
`;
