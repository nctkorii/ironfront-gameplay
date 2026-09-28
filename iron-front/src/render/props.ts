// 3D map decorations: forests, mountains, hills, cities, factories (with smoke) and forts.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { MapData } from '../map/generate';
import type { GameState } from '../game/types';
import { pxToWorld } from '../map/projection';

function colored(geo: THREE.BufferGeometry, color: THREE.ColorRepresentation, topColor?: THREE.ColorRepresentation) {
  const g = geo.index ? geo.toNonIndexed() : geo;
  const c = new THREE.Color(color);
  const tc = topColor ? new THREE.Color(topColor) : null;
  const pos = g.getAttribute('position');
  const arr = new Float32Array(pos.count * 3);
  let minY = Infinity, maxY = -Infinity;
  for (let i = 0; i < pos.count; i++) {
    minY = Math.min(minY, pos.getY(i));
    maxY = Math.max(maxY, pos.getY(i));
  }
  for (let i = 0; i < pos.count; i++) {
    let col = c;
    if (tc) {
      const t = (pos.getY(i) - minY) / (maxY - minY || 1);
      col = t > 0.62 ? tc : c.clone().lerp(new THREE.Color('#6b6358'), t * 0.5);
    }
    arr[i * 3] = col.r;
    arr[i * 3 + 1] = col.g;
    arr[i * 3 + 2] = col.b;
  }
  g.setAttribute('color', new THREE.BufferAttribute(arr, 3));
  return g;
}

function rng(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const SMOKE_VERT = /* glsl */ `
uniform float uTime;
uniform float uScale;
attribute float aPhase;
varying float vAlpha;
void main() {
  float t = fract(uTime * 0.12 + aPhase);
  vec3 p = position + vec3(0.05 * t + 0.02 * sin(aPhase * 20.0 + uTime), 0.02 + 0.35 * t, -0.03 * t);
  vec4 mv = modelViewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  gl_PointSize = uScale * (0.03 + 0.09 * t) / -mv.z;
  vAlpha = (1.0 - t) * smoothstep(0.0, 0.1, t) * 0.55;
}
`;
const SMOKE_FRAG = /* glsl */ `
varying float vAlpha;
void main() {
  vec2 d = gl_PointCoord - 0.5;
  float r = length(d);
  if (r > 0.5) discard;
  gl_FragColor = vec4(vec3(0.55, 0.54, 0.52), vAlpha * (1.0 - r * 2.0));
}
`;

export class PropLayer {
  group = new THREE.Group();
  terrain = new THREE.Group();
  cities = new THREE.Group();
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.9, metalness: 0 });
  private buildingMat = new THREE.MeshStandardMaterial({ roughness: 0.8, metalness: 0.05 });
  private smokeMat: THREE.ShaderMaterial;
  private lastKey = '';

  constructor(private map: MapData, private terrainOf: (id: number) => string) {
    this.group.add(this.terrain, this.cities);
    this.smokeMat = new THREE.ShaderMaterial({
      vertexShader: SMOKE_VERT,
      fragmentShader: SMOKE_FRAG,
      transparent: true,
      depthWrite: false,
      uniforms: { uTime: { value: 0 }, uScale: { value: 900 } },
    });
    this.buildTerrain();
  }

  update(t: number, cameraHeight: number, viewportH: number) {
    this.smokeMat.uniforms.uTime.value = t;
    this.smokeMat.uniforms.uScale.value = viewportH * 1.1;
    this.terrain.visible = cameraHeight < 150;
    this.cities.visible = cameraHeight < 120;
  }

  private buildTerrain() {
    const r = rng(42);
    const dummy = new THREE.Object3D();
    const conifer = mergeGeometries([
      colored(new THREE.CylinderGeometry(0.012, 0.016, 0.06, 5).translate(0, 0.03, 0), '#5a4330'),
      colored(new THREE.ConeGeometry(0.065, 0.17, 6).translate(0, 0.14, 0), '#2f5a2c'),
    ])!;
    const broadleaf = mergeGeometries([
      colored(new THREE.CylinderGeometry(0.012, 0.016, 0.07, 5).translate(0, 0.035, 0), '#5a4330'),
      colored(new THREE.IcosahedronGeometry(0.07, 0).translate(0, 0.12, 0), '#3d7a34'),
    ])!;
    // low-poly peaks: flat-shaded cones with rocky flanks and snow caps
    const mountainGeo = new THREE.ConeGeometry(1, 1, 6, 3);
    const mp = mountainGeo.getAttribute('position');
    const jr = rng(7);
    for (let i = 0; i < mp.count; i++) {
      const y = mp.getY(i);
      if (y < 0.49) {
        const k = 0.8 + jr() * 0.4;
        mp.setX(i, mp.getX(i) * k);
        mp.setZ(i, mp.getZ(i) * k);
        mp.setY(i, y + (jr() - 0.5) * 0.08);
      }
    }
    mountainGeo.translate(0, 0.5, 0);
    const mountain = colored(mountainGeo, '#6f665a', '#f4f4f0');
    mountain.computeVertexNormals();
    const hill = colored(new THREE.SphereGeometry(1, 7, 3, 0, Math.PI * 2, 0, Math.PI / 2), '#8c8a5c');
    hill.computeVertexNormals();
    const dune = colored(new THREE.SphereGeometry(1, 6, 3, 0, Math.PI * 2, 0, Math.PI / 2), '#d6b77c');
    dune.computeVertexNormals();
    const rock = colored(new THREE.DodecahedronGeometry(1, 0), '#cfd6da');
    rock.computeVertexNormals();

    const lists: Record<string, THREE.Matrix4[]> = { conifer: [], broadleaf: [], mountain: [], hill: [], dune: [], rock: [] };
    const tint: Record<string, THREE.Color[]> = { conifer: [], broadleaf: [], mountain: [], hill: [], dune: [], rock: [] };
    const add = (kind: string, x: number, y: number, s: THREE.Vector3, rotY: number, color?: THREE.Color) => {
      const [wx, wz] = pxToWorld(x, y);
      dummy.position.set(wx, 0, wz);
      dummy.rotation.set(0, rotY, 0);
      dummy.scale.copy(s);
      dummy.updateMatrix();
      lists[kind].push(dummy.matrix.clone());
      tint[kind].push(color ?? new THREE.Color(1, 1, 1));
    };
    for (const p of this.map.provinces) {
      if (!p.id) continue;
      const terr = this.terrainOf(p.id);
      const s = p.samples;
      const n = s.length / 2;
      for (let i = 0; i < n; i++) {
        const x = s[i * 2], y = s[i * 2 + 1];
        const v = 0.85 + r() * 0.3;
        if (terr === 'F' || terr === 'J' || (terr === 'H' && i % 3 === 0) || (terr === 'S' && i % 2 === 0)) {
          const kind = terr === 'J' || (terr !== 'F' && r() < 0.5) || y > 1100 ? 'broadleaf' : 'conifer';
          const trees = terr === 'F' || terr === 'J' ? 3 : 1;
          for (let k = 0; k < trees; k++) {
            const sc = 0.7 + r() * 0.7;
            const col = new THREE.Color(v * (terr === 'J' ? 0.8 : 1), v * (terr === 'J' ? 1.12 : 1), v * 0.9);
            add(kind, x + (r() - 0.5) * 3, y + (r() - 0.5) * 3, new THREE.Vector3(sc, sc * (0.9 + r() * 0.3), sc), r() * 6, col);
          }
        } else if (terr === 'M') {
          const rad = 0.1 + r() * 0.1;
          add('mountain', x, y, new THREE.Vector3(rad, rad * (1.5 + r() * 0.9), rad), r() * 6, new THREE.Color(v, v, v));
          if (r() < 0.5) {
            const r2 = rad * (0.5 + r() * 0.3);
            add('mountain', x + (r() - 0.5) * 2.5, y + (r() - 0.5) * 2.5, new THREE.Vector3(r2, r2 * (1.4 + r() * 0.6), r2), r() * 6, new THREE.Color(v, v, v));
          }
        } else if (terr === 'H' && i % 2 === 1) {
          const rad = 0.1 + r() * 0.08;
          add('hill', x, y, new THREE.Vector3(rad, rad * 0.45, rad), r() * 6, new THREE.Color(v, v, v));
        } else if (terr === 'D' && i % 5 === 0) {
          const rad = 0.15 + r() * 0.15;
          add('dune', x, y, new THREE.Vector3(rad * 1.8, rad * 0.25, rad), r() * 6, new THREE.Color(v, v, v));
        } else if (terr === 'T' && i % 6 === 0) {
          const rad = 0.03 + r() * 0.04;
          add('rock', x, y, new THREE.Vector3(rad, rad * 0.7, rad), r() * 6, new THREE.Color(v, v, v));
        }
      }
    }
    const geos: Record<string, THREE.BufferGeometry> = { conifer, broadleaf, mountain, hill, dune, rock };
    for (const kind of Object.keys(lists)) {
      const l = lists[kind];
      if (!l.length) continue;
      const mesh = new THREE.InstancedMesh(geos[kind], this.material, l.length);
      l.forEach((m, i) => {
        mesh.setMatrixAt(i, m);
        mesh.setColorAt(i, tint[kind][i]);
      });
      mesh.castShadow = kind === 'mountain' || kind === 'conifer' || kind === 'broadleaf';
      mesh.receiveShadow = false;
      mesh.frustumCulled = false;
      this.terrain.add(mesh);
    }
  }

  /** Rebuild cities / factories / forts when the economy changes. */
  updateCities(g: GameState, force = false) {
    const key = g.provinces.map((p) => `${p.dev}${p.ind}${p.fort}${p.owner === '' ? '' : g.nations[p.owner]?.capital === p.id ? 'c' : ''}`).join('|');
    if (!force && key === this.lastKey) return;
    this.lastKey = key;
    for (const c of [...this.cities.children]) {
      this.cities.remove(c);
      if ((c as THREE.Mesh).geometry) (c as THREE.Mesh).geometry.dispose?.();
    }
    const r = rng(1234);
    const dummy = new THREE.Object3D();
    const boxes: { m: THREE.Matrix4; c: THREE.Color }[] = [];
    const chimneys: THREE.Matrix4[] = [];
    const domes: THREE.Matrix4[] = [];
    const forts: THREE.Matrix4[] = [];
    const smoke: number[] = [];
    const phases: number[] = [];
    const wallCols = ['#d8cfbd', '#c9b79a', '#bfb3a3', '#e2dccf', '#b9a58a'].map((c) => new THREE.Color(c));
    const roofCols = ['#8c3b2e', '#6d4a3a', '#5b5f66', '#7a3f35'].map((c) => new THREE.Color(c));
    const factoryCol = new THREE.Color('#6f6760');
    const addBox = (x: number, z: number, w: number, d: number, h: number, rot: number, col: THREE.Color, y = 0) => {
      dummy.position.set(x, y, z);
      dummy.rotation.set(0, rot, 0);
      dummy.scale.set(w, h, d);
      dummy.updateMatrix();
      boxes.push({ m: dummy.matrix.clone(), c: col });
    };
    for (const p of g.provinces) {
      if (!p.id || !p.area) continue;
      const [cx, cz] = pxToWorld(p.x, p.y);
      const nb = Math.max(1, Math.min(6, Math.round(p.dev / 1.8)));
      const isCap = g.nations[p.owner]?.capital === p.id;
      for (let i = 0; i < nb; i++) {
        const a = r() * Math.PI * 2, d = i === 0 ? 0 : 0.05 + r() * 0.1;
        const w = 0.035 + r() * 0.03, h = 0.03 + r() * 0.05 * (p.dev / 5);
        addBox(cx + Math.cos(a) * d, cz + Math.sin(a) * d, w, w * (0.8 + r() * 0.5), h, r() * 3, wallCols[Math.floor(r() * wallCols.length)]);
        addBox(cx + Math.cos(a) * d, cz + Math.sin(a) * d, w * 1.05, w * (0.8 + r() * 0.5) * 1.05, 0.012, 0, roofCols[Math.floor(r() * roofCols.length)], h);
      }
      if (isCap) {
        addBox(cx, cz, 0.07, 0.07, 0.11, 0.3, new THREE.Color('#e8e0cc'));
        dummy.position.set(cx, 0.11, cz);
        dummy.rotation.set(0, 0, 0);
        dummy.scale.set(0.035, 0.035, 0.035);
        dummy.updateMatrix();
        domes.push(dummy.matrix.clone());
      }
      if (p.ind > 0) {
        const fx = cx + 0.14, fz = cz + 0.06;
        const halls = Math.min(3, Math.ceil(p.ind / 4));
        for (let k = 0; k < halls; k++) addBox(fx + k * 0.07, fz, 0.06, 0.09, 0.045, 0, factoryCol);
        const nch = Math.min(4, Math.ceil(p.ind / 3));
        for (let k = 0; k < nch; k++) {
          const hx = fx - 0.02 + k * 0.045, hz = fz - 0.05;
          dummy.position.set(hx, 0, hz);
          dummy.rotation.set(0, 0, 0);
          dummy.scale.set(1, 1, 1);
          dummy.updateMatrix();
          chimneys.push(dummy.matrix.clone());
          for (let s = 0; s < 6; s++) {
            smoke.push(hx, 0.12, hz);
            phases.push(r());
          }
        }
      }
      if (p.fort > 0) {
        dummy.position.set(cx - 0.15, 0.012, cz + 0.1);
        dummy.rotation.set(-Math.PI / 2, 0, 0);
        const s = 0.7 + p.fort * 0.25;
        dummy.scale.set(s, s, s);
        dummy.updateMatrix();
        forts.push(dummy.matrix.clone());
      }
    }
    const boxGeo = new THREE.BoxGeometry(1, 1, 1).translate(0, 0.5, 0);
    const bm = new THREE.InstancedMesh(boxGeo, this.buildingMat, boxes.length);
    boxes.forEach((b, i) => {
      bm.setMatrixAt(i, b.m);
      bm.setColorAt(i, b.c);
    });
    bm.castShadow = true;
    bm.frustumCulled = false;
    this.cities.add(bm);
    if (chimneys.length) {
      const cg = colored(new THREE.CylinderGeometry(0.008, 0.011, 0.12, 6).translate(0, 0.06, 0), '#4a3f38');
      const cm = new THREE.InstancedMesh(cg, this.material, chimneys.length);
      chimneys.forEach((m, i) => cm.setMatrixAt(i, m));
      cm.castShadow = true;
      cm.frustumCulled = false;
      this.cities.add(cm);
      const sg = new THREE.BufferGeometry();
      sg.setAttribute('position', new THREE.Float32BufferAttribute(smoke, 3));
      sg.setAttribute('aPhase', new THREE.Float32BufferAttribute(phases, 1));
      const pts = new THREE.Points(sg, this.smokeMat);
      pts.frustumCulled = false;
      pts.renderOrder = 5;
      this.cities.add(pts);
    }
    if (domes.length) {
      const dg = colored(new THREE.SphereGeometry(1, 12, 6, 0, Math.PI * 2, 0, Math.PI / 2), '#b9a24a');
      const dm = new THREE.InstancedMesh(dg, this.material, domes.length);
      domes.forEach((m, i) => dm.setMatrixAt(i, m));
      dm.frustumCulled = false;
      this.cities.add(dm);
    }
    if (forts.length) {
      const fg = colored(new THREE.TorusGeometry(0.07, 0.014, 4, 8), '#8d8a82');
      const fm = new THREE.InstancedMesh(fg, this.material, forts.length);
      forts.forEach((m, i) => fm.setMatrixAt(i, m));
      fm.castShadow = true;
      fm.frustumCulled = false;
      this.cities.add(fm);
    }
  }
}
