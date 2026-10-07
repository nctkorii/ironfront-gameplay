// The transport network drawn like a transit overlay: every class of road and railway in its own clear colour, with
// a dark casing, traffic moving along the roads and chevrons running along the railways. Close up the lines are full
// width and animated; zoomed out they shrink to fine outlines (railways, highways and our own network only), so the
// shape of the network still reads without cluttering the map. Also draws routes being planned and armies' orders.
import * as THREE from 'three';
import { ribbons, tripled, type LineSpec } from './lines';

/** Line kinds (aExtra.y); +10 marks our own network. */
export const K = { track: 0, road: 1, highway: 2, rail: 3, rail2: 4, ferry: 5, plan: 6, order: 7, flow: 8, building: 9 } as const;

export const NET_COLORS: Record<string, [number, number, number]> = {
  track: [0.84, 0.66, 0.44],
  road: [0.24, 0.72, 0.98],
  highway: [1.0, 0.8, 0.16],
  rail: [0.94, 0.27, 0.25],
  rail2: [0.66, 0.36, 0.97],
  ferry: [0.55, 0.85, 0.99],
  plan: [1, 1, 1],
  order: [0.55, 1.0, 0.45],
};

export const NET_WIDTH: Record<number, number> = { 0: 2.4, 1: 3.4, 2: 4.6, 3: 4.2, 4: 5.6, 5: 2.4, 6: 6, 7: 3.6, 8: 3, 9: 4 };

export function networkMaterial() {
  return new THREE.ShaderMaterial({
    glslVersion: THREE.GLSL3,
    transparent: true,
    depthWrite: false,
    depthTest: true,
    polygonOffset: true,
    polygonOffsetFactor: -4,
    polygonOffsetUnits: -4,
    uniforms: { uPx: { value: 0.1 }, uTime: { value: 0 }, uNear: { value: 1 }, uFocus: { value: 0 } },
    vertexShader: /* glsl */ `
      attribute vec4 aDir;
      attribute vec2 aExtra;
      attribute vec4 aColor;
      uniform float uPx;
      uniform float uNear;
      uniform float uFocus;
      out float vSide;
      out float vAlong;
      out vec2 vExtra;
      out vec4 vColor;
      out float vWidthPx;
      void main() {
        float kind = mod(aExtra.y, 10.0);
        bool own = aExtra.y >= 10.0;
        // pixels: full width close up, a fine outline from afar (a little bolder for our own network)
        float px = aExtra.x * mix(own ? 0.55 : 0.4, 1.0, uNear) * (1.0 + 0.3 * uFocus);
        if (kind > 5.5) px = aExtra.x;
        vWidthPx = px;
        float w = uPx * px * 0.5;
        vec3 p = position + vec3(aDir.x, 0.0, aDir.y) * aDir.z * w;
        p.y += 0.006 + uPx * 0.8;
        vSide = aDir.z;
        vAlong = aDir.w;
        vExtra = aExtra;
        vColor = aColor;
        // pulled a little towards the camera along the line of sight: the same place on screen, but never under the
        // coarser patches of the terrain further off (the road stays on the ground at every level of detail)
        vec4 mv = modelViewMatrix * vec4(p, 1.0);
        mv.xyz *= 0.9935;
        gl_Position = projectionMatrix * mv;
      }`,
    fragmentShader: /* glsl */ `
      precision highp float;
      uniform float uPx;
      uniform float uTime;
      uniform float uNear;
      uniform float uFocus;
      in float vSide;
      in float vAlong;
      in vec2 vExtra;
      in vec4 vColor;
      in float vWidthPx;
      out vec4 fragColor;
      void main() {
        float kind = mod(vExtra.y, 10.0);
        bool own = vExtra.y >= 10.0;
        float d = abs(vSide);
        float aa = max(fwidth(vSide) * 1.2, 0.04);
        float body = 1.0 - smoothstep(1.0 - aa, 1.0, d);
        if (body < 0.01) discard;
        // position along the line in screen pixels (so patterns keep their size at every zoom)
        float u = vAlong / max(uPx, 1e-5);
        vec3 fill = vColor.rgb;
        float casing = smoothstep(0.6, 0.72, d) * step(2.5, vWidthPx);
        vec3 c = mix(fill, fill * 0.28, casing);
        float alpha = vColor.a;
        float anim = uNear;
        if (kind < 0.5) {
          // dirt track: dotted
          float dots = step(0.45, fract(u / 7.0));
          c = mix(c, c * 0.72, dots * (1.0 - casing));
        } else if (kind < 1.5) {
          // paved road: traffic running both ways, one lane each
          float lane = sign(vSide);
          float k = fract(u / 16.0 - uTime * 0.9 * lane);
          float car = (1.0 - smoothstep(0.0, 0.08, abs(k - 0.25))) * step(0.12, d) * (1.0 - step(0.55, d));
          c = mix(c, vec3(1.0), car * anim * 0.85);
        } else if (kind < 2.5) {
          // highway: a double centre line and brisk traffic
          float centre = 1.0 - smoothstep(0.06, 0.12, d);
          float lane = sign(vSide);
          float k = fract(u / 12.0 - uTime * 1.4 * lane);
          float car = (1.0 - smoothstep(0.0, 0.1, abs(k - 0.3))) * step(0.18, d) * (1.0 - step(0.58, d));
          c = mix(c, vec3(0.2, 0.15, 0.02), centre * 0.8);
          c = mix(c, vec3(1.0), car * anim * 0.85);
        } else if (kind < 4.5) {
          // railway: chevrons running along the track (double track: two rails of light)
          float k = fract(u / 18.0 - uTime * 1.2 + d * 0.35);
          float chev = (1.0 - smoothstep(0.0, 0.1, abs(k - 0.2))) * (1.0 - step(0.6, d));
          c = mix(c, vec3(1.0), chev * anim * 0.9);
          if (kind > 3.5) {
            float rails = 1.0 - smoothstep(0.05, 0.1, abs(d - 0.32));
            c = mix(c, vec3(1.0, 0.9, 1.0), rails * 0.7);
          }
        } else if (kind < 5.5) {
          // ferry: dashed across the water
          alpha *= step(0.4, fract(u / 12.0 - uTime * 0.4));
        } else if (kind < 6.5) {
          // a route being planned: bright, pulsing, marching ants
          float k = fract(u / 14.0 - uTime * 1.6);
          c = mix(fill, vec3(0.1), casing);
          c = mix(c, vec3(1.0, 0.95, 0.6), step(0.5, k) * (1.0 - casing));
          alpha *= 0.75 + 0.25 * sin(uTime * 5.0);
        } else if (kind < 7.5) {
          // an army's orders: dashes walking towards the destination
          float k = fract(u / 12.0 - uTime * 1.3);
          alpha *= smoothstep(0.0, 0.1, k) * (1.0 - smoothstep(0.55, 0.65, k));
        } else if (kind < 8.5) {
          // traffic flows: pulses along the line
          float k = fract(u / 24.0 - uTime * 0.7);
          c = mix(c, vec3(1.0), (1.0 - smoothstep(0.0, 0.2, abs(k - 0.5))) * 0.35);
        } else {
          // under construction: hatched, half built
          float h = step(0.5, fract((u + vSide * 6.0) / 8.0));
          c = mix(c, c * 0.45, h);
          alpha *= 0.8;
        }
        // from afar only railways, highways, our own lines and live overlays keep showing
        // (dirt tracks only close up or in the logistics view: from afar they would net the whole map)
        float keep = kind > 5.5 ? 1.0 : (kind > 1.5 && kind < 4.5 || uFocus > 0.5 || own && kind > 0.5) ? 1.0 : smoothstep(0.1, 0.45, uNear);
        alpha *= body * keep * mix(own ? 0.75 : 0.55, 1.0, uNear) * (uFocus > 0.5 ? 1.0 : 0.92);
        if (alpha < 0.01) discard;
        fragColor = vec4(c, alpha);
      }`,
  });
}

/** Build one layer of network lines (tripled for the wrapping world). */
export function networkLayer(lines: LineSpec[], mat: THREE.ShaderMaterial, order = 4) {
  return tripled(ribbons(lines, 3), mat, order);
}
