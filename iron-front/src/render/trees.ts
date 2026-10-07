// The forests in 3D, close up: clumps of conifers in the north and on the high ground, broadleaf woods in the middle
// latitudes (bare in winter), palms in the tropics, scattered groves over the farmland. The trees stand on a grid fixed
// to the world around the view, so they do not swim as the camera moves; the grid is laid out on the CPU only where a
// tree grows and only when the view has moved by a cell, so the GPU draws trees and nothing else. One draw call per kind.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { MAP_H, MAP_W, WORLD_H, WORLD_PER_PX, WORLD_W, latOfPx, type MapData } from '../map/world';
import { groundY } from './ground';
import type { Terrain } from './terrain';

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

/** A clump of three trees in model units (one unit ≈ a tall tree), standing on y = 0. */
function clump(kind: number) {
  const parts: THREE.BufferGeometry[] = [];
  for (const [x, z, s] of [[0, 0, 1], [0.55, 0.32, 0.78], [-0.42, 0.42, 0.7]]) {
    if (kind === 0) {
      // fir and pine: dark tiered cones
      parts.push(tint(new THREE.ConeGeometry(0.3 * s, 0.62 * s, 6, 1, true).translate(x, 0.42 * s, z), '#1d3524'));
      parts.push(tint(new THREE.ConeGeometry(0.21 * s, 0.5 * s, 6, 1, true).translate(x, 0.76 * s, z), '#22402c'));
    } else if (kind === 1) {
      // oak, elm and poplar: a trunk under a rounded crown
      parts.push(tint(new THREE.CylinderGeometry(0.04 * s, 0.06 * s, 0.36 * s, 4, 1, true).translate(x, 0.18 * s, z), '#4a3a28'));
      parts.push(tint(new THREE.IcosahedronGeometry(0.33 * s, 0).scale(1, 0.85, 1).translate(x, 0.56 * s, z), '#3a5629'));
    } else {
      // palms: a tall trunk under a spray of fronds
      parts.push(tint(new THREE.CylinderGeometry(0.025 * s, 0.04 * s, 0.75 * s, 4, 1, true).translate(x, 0.37 * s, z), '#6a5638'));
      parts.push(tint(new THREE.ConeGeometry(0.4 * s, 0.16 * s, 6, 1, true).rotateX(Math.PI).translate(x, 0.8 * s, z), '#3c6628'));
    }
  }
  return mergeGeometries(parts)!;
}

const smooth = (e0: number, e1: number, v: number) => { const t = Math.max(0, Math.min(1, (v - e0) / (e1 - e0))); return t * t * (3 - 2 * t); };

/**
 * The forest map at the heightmap's resolution: how densely trees stand (from the painted woodland greens; a few groves
 * over the farmland; none on bare rock, snow or sand) and which kind (0 conifer, 1 broadleaf, 2 palm).
 */
function forestMap(map: MapData) {
  const HW = map.heightW, HH = map.heightH;
  const dens = new Float32Array(HW * HH), kind = new Uint8Array(HW * HH);
  const lin = (b: number) => Math.pow(b / 255, 2.2);
  for (let y = 0; y < HH; y++) {
    const lat = latOfPx((y + 0.5) * (MAP_H / HH));
    for (let x = 0; x < HW; x++) {
      const i = y * HW + x;
      const r = lin(map.paint[i * 3]), g = lin(map.paint[i * 3 + 1]), b = lin(map.paint[i * 3 + 2]);
      const elev = map.heights[i];
      const green = g - Math.max(r, b);
      let d = smooth(0.015, 0.06, green) * (1 - smooth(0.14, 0.3, g));
      d = Math.max(d, smooth(0.01, 0.04, green) * 0.12);
      if (elev <= 2 || elev > 3900 - Math.max(0, lat - 30) * 60) d = 0;
      dens[i] = Math.min(1, d * 1.15);
      kind[i] = lat < 22 && elev < 900 ? 2 : lat > 41 || elev > 2100 ? 0 : 1;
    }
  }
  return { dens, kind, w: HW, h: HH };
}

const hash = (x: number, y: number, k: number) => {
  const s = Math.sin(x * 127.1 + y * 311.7 + k * 74.7) * 43758.5453;
  return s - Math.floor(s);
};

export class ForestLayer {
  group = new THREE.Group();
  private kinds: { geo: THREE.InstancedBufferGeometry; mesh: THREE.Mesh; aPos: THREE.InstancedBufferAttribute; aShape: THREE.InstancedBufferAttribute }[] = [];
  private forest: ReturnType<typeof forestMap>;
  private uniforms: Record<string, THREE.IUniform>;
  private key = '';
  private max: number;
  private grid: number;

  constructor(map: MapData, terrain: Terrain, quality: 'low' | 'medium' | 'high') {
    this.forest = forestMap(map);
    this.grid = quality === 'low' ? 90 : quality === 'medium' ? 150 : 190;
    this.max = Math.round(this.grid * this.grid * 0.6);
    const tu = terrain.uniforms;
    this.uniforms = { uHour: tu.uHour, uNightK: tu.uNightK, uFrame: tu.uFrame, uWinter: tu.uWinter, uWorldW: { value: WORLD_W }, uFade: { value: 1 } };
    for (let kind = 0; kind < 3; kind++) {
      const base = clump(kind);
      const g = new THREE.InstancedBufferGeometry();
      for (const k of ['position', 'normal', 'color']) g.setAttribute(k, base.getAttribute(k));
      const aPos = new THREE.InstancedBufferAttribute(new Float32Array(this.max * 3), 3);
      const aShape = new THREE.InstancedBufferAttribute(new Float32Array(this.max * 3), 3);
      aPos.setUsage(THREE.DynamicDrawUsage);
      aShape.setUsage(THREE.DynamicDrawUsage);
      g.setAttribute('aPos', aPos);
      g.setAttribute('aShape', aShape);
      g.instanceCount = 0;
      const mat = new THREE.MeshLambertMaterial({ vertexColors: true });
      mat.onBeforeCompile = (sh) => {
        Object.assign(sh.uniforms, this.uniforms);
        sh.vertexShader = sh.vertexShader
          .replace(
            '#include <common>',
            `#include <common>
            attribute vec3 aPos;
            attribute vec3 aShape; // size, turn, bare in winter
            uniform float uHour, uNightK, uWinter, uWorldW, uFade;
            uniform vec4 uFrame;
            varying float vNight;
            varying float vBare;`,
          )
          .replace(
            '#include <beginnormal_vertex>',
            `#include <beginnormal_vertex>
            mat2 turn = mat2(cos(aShape.y), -sin(aShape.y), sin(aShape.y), cos(aShape.y));
            objectNormal.xz = turn * objectNormal.xz;`,
          )
          .replace(
            '#include <begin_vertex>',
            `vec3 transformed = position * aShape.x * uFade;
            transformed.xz = turn * transformed.xz;
            transformed += aPos;
            float lonT = mix(uFrame.x, uFrame.y, clamp((aPos.x + uWorldW * 0.5) / uWorldW, 0.0, 1.0));
            vNight = (1.0 - smoothstep(-0.28, 0.18, cos((uHour + (lonT - 120.0) / 15.0 - 12.0) / 24.0 * 6.2831853))) * uNightK;
            vBare = aShape.z * uWinter;`,
          );
        sh.fragmentShader = sh.fragmentShader
          .replace('#include <common>', '#include <common>\nvarying float vNight;\nvarying float vBare;')
          .replace('#include <color_fragment>', '#include <color_fragment>\n// broadleaf woods stand bare in winter\ndiffuseColor.rgb = mix(diffuseColor.rgb, vec3(0.26, 0.22, 0.18), clamp(vBare, 0.0, 1.0) * 0.8);')
          .replace('#include <opaque_fragment>', '#include <opaque_fragment>\ngl_FragColor.rgb = mix(gl_FragColor.rgb, gl_FragColor.rgb * vec3(0.16, 0.2, 0.32), vNight);');
      };
      const mesh = new THREE.Mesh(g, mat);
      mesh.frustumCulled = false;
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      this.group.add(mesh);
      this.kinds.push({ geo: g, mesh, aPos, aShape });
    }
    this.group.visible = false;
  }

  /** The patch of forest round the view: laid out afresh when the view has moved a cell; gone above the close views. */
  frame(tx: number, tz: number, height: number) {
    const show = height < 11;
    this.group.visible = show;
    if (!show) return;
    this.uniforms.uFade.value = 1 - smooth(8.5, 11, height);
    // a few fixed cell sizes (so the layout changes only now and then as the camera rises)
    const cell = height < 3.6 ? 0.03 : height < 5.5 ? 0.045 : height < 8 ? 0.068 : 0.095;
    const cz = tz - height * 0.35; // the patch reaches further ahead (up the screen) than behind
    const ox = Math.floor(tx / cell) - this.grid / 2, oz = Math.floor(cz / cell) - this.grid / 2;
    const key = `${cell}:${ox}:${oz}`;
    if (key === this.key) return;
    this.key = key;
    const F = this.forest, size = cell * 0.95;
    const counts = [0, 0, 0];
    const half = this.grid / 2;
    for (let j = 0; j < this.grid; j++)
      for (let i = 0; i < this.grid; i++) {
        // a round patch, thinning at its edge
        const er = Math.hypot(i - half, j - half) / half;
        if (er > 1) continue;
        const cx = ox + i, cy = oz + j;
        const r1 = hash(cx, cy, 1), r2 = hash(cx, cy, 2), r3 = hash(cx, cy, 3);
        const x = (cx + 0.1 + r1 * 0.8) * cell, z = (cy + 0.1 + r2 * 0.8) * cell;
        const px = (x + WORLD_W / 2) / WORLD_PER_PX, py = (z + WORLD_H / 2) / WORLD_PER_PX;
        if (px < 0 || py < 0 || px >= MAP_W || py >= MAP_H) continue;
        const fi = Math.floor((py / MAP_H) * F.h) * F.w + Math.floor((px / MAP_W) * F.w);
        const d = F.dens[fi] * (er > 0.8 ? (1 - er) * 5 : 1);
        if (r3 >= d) continue;
        const kind = F.kind[fi];
        const k = this.kinds[kind];
        const n = counts[kind];
        if (n >= this.max) continue;
        k.aPos.setXYZ(n, x, groundY(px, py) - 0.0012, z);
        k.aShape.setXYZ(n, size * (0.75 + 0.5 * hash(cx, cy, 4)), r1 * Math.PI * 2, kind === 1 && hash(cx, cy, 5) > 0.3 ? 1 : 0);
        counts[kind] = n + 1;
      }
    this.kinds.forEach((k, i) => {
      k.geo.instanceCount = counts[i];
      k.aPos.needsUpdate = true;
      k.aShape.needsUpdate = true;
      k.aPos.addUpdateRange(0, counts[i] * 3);
      k.aShape.addUpdateRange(0, counts[i] * 3);
    });
  }
}
