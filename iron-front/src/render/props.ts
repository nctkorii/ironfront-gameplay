// Forests and towns. Trees are the baked procedural models (spruce, larch and birch in the north, oak, pine and poplar
// in the temperate belt, palms and rainforest in the tropics, acacia on the savanna), scattered by each province's
// terrain and climate and generated only around where the camera looks. Towns are small clusters of houses in the
// building style of their region, with a church or temple and factory chimneys where there is industry.
import * as THREE from 'three';
import type { View } from '../types';
import { MAP_H, MAP_W, nearestCopy, pxToWorld, type MapData } from '../map/world';
import { coastDistance, elevation, groundY } from './ground';
import { foliageAtlas, geometry, hasModel } from './models';
import type { MapRenderer } from './MapRenderer';

const KINDS = ['Spruce', 'Pine', 'Oak', 'Birch', 'Poplar', 'Palm', 'Acacia', 'Rainforest', 'Shrub', 'Larch'] as const;
type TreeKind = (typeof KINDS)[number];
/** Typical height of each baked tree in metres (to scale them to a common map size). */
const TREE_H: Record<TreeKind, number> = { Spruce: 25, Pine: 18, Oak: 19, Birch: 17, Poplar: 22, Palm: 15, Acacia: 9, Rainforest: 38, Shrub: 3, Larch: 21 };

interface Tree { x: number; z: number; px: number; py: number; kind: number; v: number; s: number; yaw: number; }

const CELL = 48;

function rng(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Instanced drawing: one InstancedMesh per geometry+material, refilled each frame. */
class Pool {
  private meshes = new Map<string, THREE.InstancedMesh>();
  private counts = new Map<string, number>();
  constructor(private group: THREE.Group) {}
  begin() {
    for (const k of this.counts.keys()) this.counts.set(k, 0);
  }
  add(key: string, geo: () => THREE.BufferGeometry | null, mat: THREE.Material, m: THREE.Matrix4, shadow = true) {
    let mesh = this.meshes.get(key);
    const n = this.counts.get(key) ?? 0;
    if (!mesh || n >= mesh.instanceMatrix.count) {
      const g = mesh?.geometry ?? geo();
      if (!g) return;
      const next = new THREE.InstancedMesh(g, mat, Math.max(256, (mesh?.instanceMatrix.count ?? 128) * 2));
      next.castShadow = shadow;
      next.receiveShadow = true;
      next.frustumCulled = false;
      if (mesh) {
        const t = new THREE.Matrix4();
        for (let i = 0; i < n; i++) { mesh.getMatrixAt(i, t); next.setMatrixAt(i, t); }
        this.group.remove(mesh);
        mesh.dispose();
      }
      this.group.add(next);
      this.meshes.set(key, next);
      mesh = next;
    }
    mesh.setMatrixAt(n, m);
    this.counts.set(key, n + 1);
  }
  end() {
    for (const [k, mesh] of this.meshes) {
      const n = this.counts.get(k) ?? 0;
      mesh.count = n;
      mesh.visible = n > 0;
      mesh.instanceMatrix.needsUpdate = true;
    }
  }
}

export class PropLayer {
  group = new THREE.Group();
  private pool = new Pool(this.group);
  private wood = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.9 });
  private leaves: THREE.MeshStandardMaterial;
  private building = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85 });
  private cells = new Map<number, Tree[]>();
  private towns: { x: number; z: number; px: number; py: number; geo: THREE.BufferGeometry; chimneys: number[] }[] = [];
  private townKey = '';
  private smokeMat: THREE.ShaderMaterial;

  constructor(private r: MapRenderer, private map: MapData, private terrainOf: (id: number) => string) {
    this.leaves = new THREE.MeshStandardMaterial({ map: foliageAtlas(), vertexColors: true, alphaTest: 0.42, side: THREE.DoubleSide, roughness: 0.95 });
    // leaf cards carry crown-shaped normals: keep them on both faces (no back-face flip), and let light
    // through the canopy a little so the shaded side reads as foliage rather than a black hole
    this.leaves.onBeforeCompile = (s) => {
      s.fragmentShader = s.fragmentShader
        .replace('float faceDirection = gl_FrontFacing ? 1.0 : - 1.0;', 'float faceDirection = 1.0;')
        .replace('#include <emissivemap_fragment>', '#include <emissivemap_fragment>\n  totalEmissiveRadiance += diffuseColor.rgb * 0.22;');
    };
    this.smokeMat = new THREE.ShaderMaterial({
      transparent: true,
      depthWrite: false,
      uniforms: { uTime: { value: 0 }, uScale: { value: 900 }, uGrow: { value: 1 } },
      vertexShader: /* glsl */ `
        uniform float uTime; uniform float uScale; uniform float uGrow;
        attribute float aPhase;
        varying float vAlpha;
        void main() {
          float t = fract(uTime * 0.1 + aPhase);
          // local units are metres × 0.0012: smoke rises ~30 m and drifts downwind
          vec3 p = position + vec3(0.012 * t + 0.004 * sin(aPhase * 20.0 + uTime), 0.004 + 0.032 * t, -0.008 * t);
          vec4 mv = modelViewMatrix * vec4(p, 1.0);
          gl_Position = projectionMatrix * mv;
          gl_PointSize = uScale * uGrow * 0.0012 * (8.0 + 22.0 * t) / -mv.z;
          vAlpha = (1.0 - t) * smoothstep(0.0, 0.1, t) * 0.5;
        }`,
      fragmentShader: /* glsl */ `
        varying float vAlpha;
        void main() {
          vec2 d = gl_PointCoord - 0.5;
          float r = length(d);
          if (r > 0.5) discard;
          gl_FragColor = vec4(vec3(0.42, 0.41, 0.4), vAlpha * (1.0 - r * 2.0));
        }`,
    });
    r.scene.add(this.group);
  }

  // ---- forests -------------------------------------------------------------------------------------

  private flora(t: string, lat: number, dry: boolean): TreeKind[] {
    const a = Math.abs(lat);
    if (t === 'J') return ['Rainforest', 'Rainforest', 'Palm', 'Rainforest'];
    if (a < 18) return dry ? ['Acacia', 'Acacia', 'Shrub', 'Palm'] : ['Rainforest', 'Palm', 'Acacia'];
    if (a < 30) return dry ? ['Acacia', 'Shrub', 'Pine'] : ['Pine', 'Oak', 'Palm', 'Poplar'];
    if (a < 45) return t === 'M' || t === 'H' ? ['Pine', 'Pine', 'Oak', 'Spruce'] : ['Oak', 'Poplar', 'Birch', 'Pine'];
    if (a < 56) return t === 'F' ? ['Spruce', 'Pine', 'Birch', 'Oak', 'Spruce'] : ['Oak', 'Birch', 'Poplar', 'Spruce'];
    return ['Spruce', 'Larch', 'Birch', 'Spruce', 'Larch'];
  }

  private makeCell(cx: number, cy: number): Tree[] {
    const out: Tree[] = [];
    const rand = rng(cx * 73856093 ^ cy * 19349663 ^ 1900);
    const x0 = cx * CELL, y0 = cy * CELL;
    for (let k = 0; k < 520; k++) {
      const px = x0 + rand() * CELL, py = y0 + rand() * CELL;
      if (py < 0 || py >= MAP_H) continue;
      const id = this.map.ids[Math.floor(py) * MAP_W + Math.floor(((px % MAP_W) + MAP_W) % MAP_W)];
      if (!id) continue;
      const t = this.terrainOf(id);
      const density = t === 'F' ? 0.42 : t === 'J' ? 0.5 : t === 'H' ? 0.09 : t === 'M' ? 0.06 : t === 'S' ? 0.06 : t === 'P' ? 0.018 : t === 'T' ? 0.012 : 0.004;
      const clump = noise(px / 17 + id * 0.37, py / 17);
      if (rand() > density * (0.2 + clump * 1.6)) continue;
      if (coastDistance(px, py) < 1.2) continue;
      const lat = this.map.provinces[id]?.cy != null ? latOf(py) : 0;
      const e = elevation(px, py);
      const treeline = Math.abs(lat) < 25 ? 3600 : 3600 - (Math.abs(lat) - 25) * 72;
      if (e > treeline || Math.abs(lat) > 69) continue;
      const kinds = this.flora(t, lat, t === 'D' || (t === 'P' && clump < 0.35 && Math.abs(lat) < 35));
      const kind = KINDS.indexOf(kinds[Math.floor(rand() * kinds.length)]);
      const [x, z] = pxToWorld(px, py);
      out.push({ x, z, px, py, kind, v: rand() < 0.5 ? 0 : 1, s: 0.75 + rand() * 0.55, yaw: rand() * Math.PI * 2 });
    }
    return out;
  }

  // ---- towns ---------------------------------------------------------------------------------------

  /** Rebuild the towns when development, industry or capitals change. */
  updateCities(v: View, force = false) {
    const capitals = new Set(Object.values(v.nations).filter((n) => n.alive).map((n) => n.capital));
    const key = v.prov.map((p, id) => (p ? `${p[3]}${p[4]}${capitals.has(id) ? 'c' : ''}` : '')).join('|');
    if (!force && key === this.townKey) return;
    this.townKey = key;
    for (const m of this.townMeshes.values()) this.group.remove(m);
    this.towns = [];
    for (let id = 1; id < v.prov.length; id++) {
      const row = v.prov[id];
      const gp = this.map.provinces[id];
      if (!row || !gp || !gp.area) continue;
      const [, , , dev, ind] = row;
      const lat = latOf(gp.seedY);
      const lon = (gp.seedX / MAP_W) * 360 - 180;
      const { geo, chimneys } = buildTown(id, dev, ind, capitals.has(id), townStyle(lat, lon));
      const [x, z] = pxToWorld(gp.seedX, gp.seedY);
      this.towns.push({ x, z, px: gp.seedX, py: gp.seedY, geo, chimneys });
    }
    this.townMeshes = new Map();
  }
  private townMeshes = new Map<number, THREE.Mesh>();

  // ---- per frame ---------------------------------------------------------------------------------------

  update(t: number, h: number, viewportH: number) {
    const rig = this.r.rig;
    const camX = rig.target.x, camZ = rig.target.y;
    this.pool.begin();
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), s3 = new THREE.Vector3(), p = new THREE.Vector3();
    const up = new THREE.Vector3(0, 1, 0);
    // forests close up
    if (h < 22) {
      const radius = h * 2.2 + 3;
      const [cpx, cpy] = [((camX + (MAP_W * 0.05)) / 0.1), (camZ + MAP_H * 0.05) / 0.1];
      const rc = Math.ceil(radius / 0.1 / CELL) + 1;
      const ccx = Math.floor(cpx / CELL), ccy = Math.floor(cpy / CELL);
      const treeScale = THREE.MathUtils.lerp(0.075, 0.13, THREE.MathUtils.clamp((h - 3) / 18, 0, 1));
      let budget = 16000;
      for (let cy = ccy - rc - 2; cy <= ccy + rc; cy++) {
        if (cy < 0 || cy * CELL >= MAP_H) continue;
        for (let cx = ccx - rc; cx <= ccx + rc; cx++) {
          const wrapped = ((cx % (MAP_W / CELL)) + MAP_W / CELL) % (MAP_W / CELL);
          const key = cy * 1000 + wrapped;
          let cell = this.cells.get(key);
          if (!cell) this.cells.set(key, (cell = this.makeCell(wrapped, cy)));
          const dist = Math.hypot((cx + 0.5) * CELL * 0.1 - (cpx * 0.1), (cy + 0.5) * CELL * 0.1 - cpy * 0.1);
          const stride = dist < radius * 0.5 ? 1 : dist < radius ? 2 : 4;
          for (let i = 0; i < cell.length && budget > 0; i += stride) {
            const tr = cell[i];
            const x = nearestCopy(tr.x, camX);
            if (Math.abs(x - camX) > radius * 1.2 || Math.abs(tr.z - camZ) > radius * 1.3) continue;
            const kind = KINDS[tr.kind];
            const sc = (treeScale * tr.s) / TREE_H[kind];
            p.set(x, groundY(tr.px, tr.py) - 0.003, tr.z);
            q.setFromAxisAngle(up, tr.yaw);
            s3.setScalar(sc);
            m4.compose(p, q, s3);
            const base = `tree:${kind}:${tr.v}`;
            if (!hasModel(base + ':wood')) continue;
            this.pool.add(base + ':wood', () => geometry(base + ':wood'), this.wood, m4);
            this.pool.add(base + ':leaves', () => geometry(base + ':leaves'), this.leaves, m4);
            budget--;
          }
        }
      }
    }
    this.pool.end();
    // towns
    const showTowns = h < 70;
    const grow = Math.pow(Math.max(1, h / 10), 0.5);
    for (let i = 0; i < this.towns.length; i++) {
      const tw = this.towns[i];
      let mesh = this.townMeshes.get(i);
      const x = nearestCopy(tw.x, camX);
      const near = showTowns && Math.abs(x - camX) < h * 2.4 + 10 && Math.abs(tw.z - camZ) < h * 2.4 + 10;
      if (!near) {
        if (mesh) mesh.visible = false;
        continue;
      }
      if (!mesh) {
        mesh = new THREE.Mesh(tw.geo, this.building);
        mesh.castShadow = true;
        mesh.receiveShadow = true;
        if (tw.chimneys.length) {
          // four puffs per chimney, each at its own phase
          const pts: number[] = [], ph: number[] = [];
          for (let c = 0; c < tw.chimneys.length; c += 3)
            for (let k = 0; k < 4; k++) { pts.push(tw.chimneys[c], tw.chimneys[c + 1], tw.chimneys[c + 2]); ph.push(k / 4 + c * 0.13); }
          const sg = new THREE.BufferGeometry();
          sg.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
          sg.setAttribute('aPhase', new THREE.Float32BufferAttribute(ph, 1));
          const puff = new THREE.Points(sg, this.smokeMat);
          puff.frustumCulled = false;
          puff.renderOrder = 7;
          mesh.add(puff);
        }
        this.group.add(mesh);
        this.townMeshes.set(i, mesh);
      }
      mesh.visible = true;
      mesh.position.set(x, groundY(tw.px, tw.py) - 0.002, tw.z);
      mesh.scale.setScalar(grow);
    }
    this.smokeMat.uniforms.uTime.value = t;
    this.smokeMat.uniforms.uScale.value = viewportH * 1.1;
    this.smokeMat.uniforms.uGrow.value = grow;
  }
}

// ---- helpers -------------------------------------------------------------------------------------------

function noise(x: number, y: number) {
  const xi = Math.floor(x), yi = Math.floor(y);
  const f = (a: number, b: number) => {
    let h = Math.imul(a, 374761393) + Math.imul(b, 668265263);
    h = Math.imul(h ^ (h >>> 13), 1274126177);
    return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
  };
  const fx = x - xi, fy = y - yi, sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
  return (f(xi, yi) * (1 - sx) + f(xi + 1, yi) * sx) * (1 - sy) + (f(xi, yi + 1) * (1 - sx) + f(xi + 1, yi + 1) * sx) * sy;
}

/** Latitude of a map row (Miller projection, 80°N to 58°S). */
function latOf(py: number) {
  const yTop = 1.25 * Math.log(Math.tan(Math.PI / 4 + 0.4 * (80 * Math.PI) / 180));
  const my = yTop - py / (MAP_W / (2 * Math.PI));
  return ((Math.atan(Math.exp(my / 1.25)) - Math.PI / 4) / 0.4) * (180 / Math.PI);
}

type TownStyle = 'europe' | 'mideast' | 'eastasia' | 'tropics' | 'americas';

function townStyle(lat: number, lon: number): TownStyle {
  if (lon > 95 && lat > 18) return 'eastasia';
  if (lon > -20 && lon < 65 && lat > 12 && lat < 40 && !(lon < 30 && lat > 36)) return 'mideast';
  if (Math.abs(lat) < 20) return 'tropics';
  if (lon < -30) return 'americas';
  return 'europe';
}

const WALLS: Record<TownStyle, string[]> = {
  europe: ['#e6dcc8', '#d9ccb1', '#cbb89a', '#efe7d6', '#bfa888'],
  americas: ['#e8e2d4', '#c8b8a0', '#b8a48c', '#d8d0c0'],
  mideast: ['#d8c49c', '#cdb58a', '#e2d2ae', '#c4a878'],
  eastasia: ['#cfc6b4', '#bdb29c', '#a89c86', '#d8cfbd'],
  tropics: ['#d8c8a8', '#c8b088', '#e0d4b8'],
};
const ROOFS: Record<TownStyle, string[]> = {
  europe: ['#9a4a36', '#8a3e2e', '#5a5a60', '#a4553c'],
  americas: ['#5a5654', '#7a4a3a', '#6a6a6e'],
  mideast: [],
  eastasia: ['#4a4c52', '#3e4046', '#5a5046'],
  tropics: ['#8a6a40', '#7a5a36', '#9a7a4a'],
};

/** A town as one merged geometry (in its own frame, metres × 0.001 so a house is a few thousandths of a unit). */
function buildTown(id: number, dev: number, ind: number, capital: boolean, style: TownStyle): { geo: THREE.BufferGeometry; chimneys: number[] } {
  const chimneys: number[] = [];
  const r = rng(id * 7919 + 13);
  const pos: number[] = [], nrm: number[] = [], col: number[] = [];
  const c = new THREE.Color();
  const lin = (hex: string) => c.set(hex).convertSRGBToLinear();
  const pushTri = (a: number[], b: number[], d: number[], hex: string) => {
    const ab = new THREE.Vector3(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
    const ad = new THREE.Vector3(d[0] - a[0], d[1] - a[1], d[2] - a[2]);
    const n = ab.cross(ad).normalize();
    const cc = lin(hex);
    for (const v of [a, b, d]) {
      pos.push(v[0], v[1], v[2]);
      nrm.push(n.x, n.y, n.z);
      col.push(cc.r, cc.g, cc.b);
    }
  };
  const box = (x: number, z: number, w: number, d: number, h: number, rot: number, hex: string, y = 0) => {
    const cs = Math.cos(rot), sn = Math.sin(rot);
    const P = (lx: number, ly: number, lz: number) => [x + lx * cs + lz * sn, y + ly, z - lx * sn + lz * cs];
    const hw = w / 2, hd = d / 2;
    const v = [P(-hw, 0, -hd), P(hw, 0, -hd), P(hw, 0, hd), P(-hw, 0, hd), P(-hw, h, -hd), P(hw, h, -hd), P(hw, h, hd), P(-hw, h, hd)];
    const q = (a: number, b: number, cc: number, dd: number, shade: string) => { pushTri(v[a], v[b], v[cc], shade); pushTri(v[a], v[cc], v[dd], shade); };
    q(4, 7, 6, 5, hex); // top
    q(3, 2, 6, 7, hex); // south
    q(1, 0, 4, 5, hex); // north
    q(2, 1, 5, 6, hex); // east
    q(0, 3, 7, 4, hex); // west
  };
  const roof = (x: number, z: number, w: number, d: number, h: number, rot: number, y: number, hex: string) => {
    const cs = Math.cos(rot), sn = Math.sin(rot);
    const P = (lx: number, ly: number, lz: number) => [x + lx * cs + lz * sn, y + ly, z - lx * sn + lz * cs];
    const hw = w / 2 + 0.3, hd = d / 2 + 0.3;
    const a = P(-hw, 0, -hd), b = P(hw, 0, -hd), cc = P(hw, 0, hd), dd = P(-hw, 0, hd), r1 = P(-hw, h, 0), r2 = P(hw, h, 0);
    pushTri(dd, cc, r2, hex); pushTri(dd, r2, r1, hex); // south slope
    pushTri(b, a, r1, hex); pushTri(b, r1, r2, hex); // north slope
    pushTri(a, dd, r1, hex); pushTri(cc, b, r2, hex); // gables
  };
  const walls = WALLS[style], roofs = ROOFS[style];
  const houses = Math.max(3, Math.min(26, Math.round(dev * 2.2 + (capital ? 8 : 0))));
  const radius = 9 + dev * 2.4 + (capital ? 8 : 0);
  // streets in a loose grid around the centre
  for (let i = 0; i < houses; i++) {
    const a = r() * Math.PI * 2, dist = Math.sqrt(r()) * radius;
    const x = Math.cos(a) * dist, z = Math.sin(a) * dist;
    const rot = Math.round(r() * 2) * (Math.PI / 2) + (r() - 0.5) * 0.15;
    const w = 4 + r() * 4, d = 3.5 + r() * 3, h = (style === 'europe' || style === 'americas' ? 4 : 3) + r() * (2 + dev * 0.5);
    box(x, z, w, d, h, rot, walls[Math.floor(r() * walls.length)]);
    if (roofs.length) roof(x, z, w, d, 1.8 + w * 0.22, rot, h, roofs[Math.floor(r() * roofs.length)]);
  }
  // the town's landmark
  if (style === 'europe' || style === 'americas') {
    box(0, -2, 5, 11, 7, 0, '#d8ceb8');
    roof(0, -2, 5, 11, 3, Math.PI / 2, 7, '#6a6a70');
    box(0, 4, 3, 3, 14, 0, '#d0c4ac');
    // spire
    pushTri([-1.5, 14, 5.5], [1.5, 14, 5.5], [0, 20, 4], '#4a5058');
    pushTri([1.5, 14, 5.5], [1.5, 14, 2.5], [0, 20, 4], '#4a5058');
    pushTri([1.5, 14, 2.5], [-1.5, 14, 2.5], [0, 20, 4], '#4a5058');
    pushTri([-1.5, 14, 2.5], [-1.5, 14, 5.5], [0, 20, 4], '#4a5058');
  } else if (style === 'mideast') {
    box(0, 0, 8, 8, 6, 0, '#e0cfa6');
    box(0, 0, 5, 5, 9, 0, '#d4c090');
    box(6, 5, 1.6, 1.6, 15, 0, '#e4d6b4'); // minaret
  } else if (style === 'eastasia') {
    box(0, 0, 10, 7, 5, 0, '#8a3a2a');
    roof(0, 0, 10, 7, 3.5, 0, 5, '#3a3c42');
  }
  if (capital) {
    box(-12, 10, 16, 9, 9, 0, '#e8e2d2');
    if (roofs.length) roof(-12, 10, 16, 9, 3, 0, 9, '#5a6a6a');
    box(-12, 10, 4, 4, 13, 0, '#e0d8c4');
  }
  // factories and their chimneys
  const halls = Math.min(4, Math.ceil(ind / 2));
  for (let k = 0; k < halls; k++) {
    const fx = radius * 0.9 + k * 11, fz = 8 + (k % 2) * 7;
    box(fx, fz, 10, 7, 5, 0, '#8a7a6a');
    roof(fx, fz, 10, 7, 2.2, 0, 5, '#4a4a4c');
    box(fx - 3, fz - 4.5, 1.4, 1.4, 16, 0, '#6a4a3a');
    chimneys.push((fx - 3) * 0.0012, 16.5 * 0.0012, (fz - 4.5) * 0.0012);
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos.map((v) => v * 0.0012), 3));
  g.setAttribute('normal', new THREE.Float32BufferAttribute(nrm, 3));
  g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
  g.computeBoundingSphere();
  return { geo: g, chimneys };
}
