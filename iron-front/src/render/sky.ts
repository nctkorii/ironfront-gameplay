// The sky over the map: a deck of cloud that always drifts on the wind, seen from above when the camera rises to the
// operational and strategic views (the same cloud field casts the shadows that run over the land below, see
// terrain.ts), lit on its sunward side and darkening with the night.
import * as THREE from 'three';
import type { Terrain } from './terrain';

export class CloudDeck {
  mesh: THREE.Mesh;
  private material: THREE.ShaderMaterial;

  constructor(terrain: Terrain) {
    const u = terrain.uniforms;
    this.material = new THREE.ShaderMaterial({
      glslVersion: THREE.GLSL3,
      transparent: true,
      depthWrite: false,
      depthTest: true,
      uniforms: {
        uNoise: u.uNoise, uWind: u.uWind, uFrame: u.uFrame, uHour: u.uHour, uNightK: u.uNightK,
        uOpacity: { value: 0 }, uCentre: { value: new THREE.Vector2() }, uSpan: { value: 100 }, uWorld: { value: new THREE.Vector2(100, 100) },
      },
      vertexShader: /* glsl */ `
        out vec2 vWorld;
        void main() {
          vec4 wpos = modelMatrix * vec4(position, 1.0);
          vWorld = wpos.xz;
          gl_Position = projectionMatrix * viewMatrix * wpos;
        }`,
      fragmentShader: /* glsl */ `
        precision highp float;
        uniform sampler2D uNoise;
        uniform vec2 uWind, uCentre, uWorld;
        uniform vec4 uFrame;
        uniform float uHour, uNightK, uOpacity, uSpan;
        in vec2 vWorld;
        out vec4 fragColor;
        float cloudField(vec2 p) {
          vec4 n = texture(uNoise, p * 0.028 + uWind * 0.028);
          vec4 m = texture(uNoise, p * 0.13 + uWind * 0.1 + 0.37);
          float f = dot(n, vec4(0.5, 0.3, 0.14, 0.06)) * 0.72 + dot(m, vec4(0.0, 0.45, 0.35, 0.2)) * 0.28;
          return smoothstep(0.56, 0.8, f);
        }
        void main() {
          float f = cloudField(vWorld);
          if (f < 0.01) discard;
          // lit on the side towards the sun (north-west of the map's light), shadowed underneath
          float g = cloudField(vWorld + vec2(0.35, 0.25));
          float lit = clamp(0.55 + (f - g) * 2.2, 0.0, 1.0);
          vec4 fine = texture(uNoise, vWorld * 0.9 + uWind * 0.3);
          vec3 col = mix(vec3(0.55, 0.6, 0.67), vec3(0.96, 0.97, 0.99), lit) * (0.92 + 0.12 * fine.b);
          // night
          float u = clamp((vWorld.x + uWorld.x * 0.5) / uWorld.x, 0.0, 1.0);
          float lon = mix(uFrame.x, uFrame.y, u);
          float solar = uHour + (lon - 120.0) / 15.0;
          float night = (1.0 - smoothstep(-0.28, 0.18, cos((solar - 12.0) / 24.0 * 6.2831853))) * uNightK;
          col *= mix(1.0, 0.16, night);
          // thinning towards the edge of the deck
          float edge = 1.0 - smoothstep(0.35, 0.5, length(vWorld - uCentre) / uSpan);
          float a = smoothstep(0.0, 0.85, f) * (0.6 + 0.3 * fine.a) * uOpacity * edge;
          if (a < 0.005) discard;
          fragColor = vec4(col, a);
        }`,
    });
    this.mesh = new THREE.Mesh(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2), this.material);
    this.mesh.renderOrder = 9;
    this.mesh.frustumCulled = false;
  }

  /** Follow the camera: the deck floats above the land and shows from the operational view upwards. */
  frame(cx: number, cz: number, height: number, worldW: number, worldH: number) {
    const span = Math.max(40, height * 6);
    this.mesh.position.set(cx, 2.2 + height * 0.22, cz);
    this.mesh.scale.set(span, 1, span);
    const u = this.material.uniforms;
    (u.uCentre.value as THREE.Vector2).set(cx, cz);
    u.uSpan.value = span;
    (u.uWorld.value as THREE.Vector2).set(worldW, worldH);
    u.uOpacity.value = THREE.MathUtils.smoothstep(height, 18, 40) * 0.8;
    this.mesh.visible = u.uOpacity.value > 0.01;
  }
}
