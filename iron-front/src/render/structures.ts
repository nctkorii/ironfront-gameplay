// Buildings placed in build mode, drawn at the towns' fixed physical scale: brick factory halls with saw-tooth roofs
// and chimneys, blast furnaces, pitheads with spoil heaps, refinery columns and tank farms, turbine halls with
// cooling towers, army camps of tents and huts, depots and sidings, concrete pillboxes, runways with hangars, radar
// masts, slipways under gantry cranes, casemated coastal guns, marshalling yards and warehouses. Each kind is one
// merged geometry (model metres, facing −Z, standing on y = 0) drawn as an instanced mesh; buildings still going up
// rise out of the ground with their progress, in a paler scaffold tone. The placement ghost follows the cursor in
// build mode, green where the plot is good and red where it is not.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { StructureView, View } from '../types';
import { nearestCopy, pxToWorld } from '../map/world';
import { groundY } from './ground';
import { TOWN_SCALE } from './towns';
import type { MapRenderer } from './MapRenderer';

function tint(g: THREE.BufferGeometry, hex: string) {
  const c = new THREE.Color(hex).convertSRGBToLinear();
  const geo = g.index ? g.toNonIndexed() : g;
  const n = geo.getAttribute('position').count;
  const col = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { col[i * 3] = c.r; col[i * 3 + 1] = c.g; col[i * 3 + 2] = c.b; }
  geo.setAttribute('color', new THREE.BufferAttribute(col, 3));
  geo.deleteAttribute('uv');
  return geo;
}
const box = (w: number, h: number, d: number, x: number, y: number, z: number, col: string, ry = 0) => tint(new THREE.BoxGeometry(w, h, d).rotateY(ry).translate(x, y + h / 2, z), col);
const cyl = (r: number, h: number, x: number, y: number, z: number, col: string, r2 = r, seg = 12) => tint(new THREE.CylinderGeometry(r2, r, h, seg).translate(x, y + h / 2, z), col);
const cone = (r: number, h: number, x: number, y: number, z: number, col: string, seg = 10) => tint(new THREE.ConeGeometry(r, h, seg).translate(x, y + h / 2, z), col);
/** A pitched roof (a triangular prism) along z. */
function roof(w: number, h: number, d: number, x: number, y: number, z: number, col: string) {
  const s = new THREE.Shape();
  s.moveTo(-w / 2, 0); s.lineTo(w / 2, 0); s.lineTo(0, h); s.lineTo(-w / 2, 0);
  const g = new THREE.ExtrudeGeometry(s, { depth: d, bevelEnabled: false }).translate(0, 0, -d / 2).translate(x, y, z);
  return tint(g, col);
}
/** A factory's saw-tooth roof: north lights along x. */
function sawtooth(w: number, d: number, teeth: number, x: number, y: number, z: number, col: string, glass: string) {
  const parts: THREE.BufferGeometry[] = [];
  const tw = d / teeth;
  for (let i = 0; i < teeth; i++) {
    const s = new THREE.Shape();
    s.moveTo(0, 0); s.lineTo(tw, 0); s.lineTo(tw, tw * 0.55); s.lineTo(0, 0);
    const g = new THREE.ExtrudeGeometry(s, { depth: w, bevelEnabled: false }).rotateY(Math.PI / 2).translate(x - w / 2, y, z - d / 2 + i * tw);
    parts.push(tint(g, col));
    parts.push(box(w, tw * 0.5, 0.2, x, y, z - d / 2 + (i + 1) * tw - 0.1, glass));
  }
  return parts;
}

const BRICK = '#8a4a36', BRICK2 = '#6e3a2a', SOOT = '#3a3634', SLATE = '#4c5054', CONCRETE = '#a8a298', STEEL = '#5e6468', RUST = '#7a4a2e', OLIVE = '#5a6040', CANVAS = '#8c8660', EARTH = '#6a5a3e', TIMBER = '#6a4e34', WHITE = '#d8d2c2', GLASS = '#9fb4bc', COAL = '#26241f', TARMAC = '#5a5a58';

const MODELS: Record<string, () => THREE.BufferGeometry[]> = {
  light_factory: () => [
    box(26, 8, 16, 0, 0, 0, BRICK), ...sawtooth(26, 16, 4, 0, 8, 0, SLATE, GLASS),
    box(10, 6, 8, -16, 0, 4, BRICK2), roof(10, 3, 8, -16, 6, 4, SLATE),
    cyl(1.1, 22, 10, 0, -9, SOOT, 0.8), box(4, 3, 3, 16, 0, -6, TIMBER),
  ],
  heavy_works: () => [
    box(34, 12, 18, 0, 0, 0, BRICK2), roof(18, 5, 34, 0, 12, 0, SLATE).rotateY(Math.PI / 2),
    box(20, 9, 14, -4, 0, 18, BRICK), ...sawtooth(20, 14, 3, -4, 9, 18, SLATE, GLASS),
    cyl(1.4, 28, 12, 0, -11, SOOT, 1), cyl(1.4, 28, 16, 0, -11, SOOT, 1), cyl(1.2, 24, -14, 0, -11, SOOT, 0.9),
    box(1, 14, 1, 20, 0, 10, STEEL), box(1, 14, 1, 20, 0, 22, STEEL), box(1.2, 1, 14, 20, 14, 16, STEEL),
  ],
  coal_mine: () => [
    // the headframe: four legs, a platform and the winding wheel
    box(0.8, 16, 0.8, -3, 0, -3, STEEL), box(0.8, 16, 0.8, 3, 0, -3, STEEL), box(0.8, 16, 0.8, -3, 0, 3, STEEL), box(0.8, 16, 0.8, 3, 0, 3, STEEL),
    box(7, 1, 7, 0, 16, 0, STEEL), tint(new THREE.TorusGeometry(2.4, 0.3, 6, 16).translate(0, 19.5, 0), RUST),
    box(12, 7, 9, 10, 0, 0, BRICK), roof(12, 3, 9, 10, 7, 0, SLATE), cyl(0.9, 16, 14, 0, -3, SOOT),
    cone(9, 7, -12, 0, 8, COAL, 9), box(8, 3, 4, -2, 0, 10, TIMBER),
  ],
  steel_mill: () => [
    cyl(3.2, 18, -6, 0, 0, RUST, 2.2), cyl(3.2, 18, 3, 0, 0, RUST, 2.2), cyl(1.4, 6, -6, 18, 0, SOOT), cyl(1.4, 6, 3, 18, 0, SOOT),
    cyl(2, 14, -6, 0, 9, STEEL), cyl(2, 14, -1, 0, 9, STEEL), cyl(2, 14, 4, 0, 9, STEEL),
    box(22, 10, 12, 0, 0, -14, BRICK2), roof(12, 4, 22, 0, 10, -14, SLATE).rotateY(0), cyl(1.3, 26, 14, 0, -14, SOOT, 0.9),
  ],
  refinery: () => [
    cyl(4.5, 5, -10, 0, -6, WHITE, 4.5, 16), cyl(4.5, 5, -10, 0, 5, WHITE, 4.5, 16), cyl(4.5, 5, 0, 0, -6, WHITE, 4.5, 16),
    cyl(1.6, 22, 8, 0, 2, STEEL), cyl(1.1, 16, 12, 0, -2, STEEL), cyl(0.9, 12, 5, 0, 8, STEEL),
    box(18, 0.8, 0.8, 0, 3, 0, RUST), box(0.8, 0.8, 14, 10, 6, 0, RUST), box(8, 5, 6, 8, 0, 12, BRICK),
  ],
  power_station: () => [
    box(28, 14, 14, 0, 0, 0, BRICK), roof(14, 4, 28, 0, 14, 0, SLATE).rotateY(0), cyl(1.2, 30, 10, 0, -9, SOOT),
    cyl(6, 20, -10, 0, 16, CONCRETE, 4.2, 18), cyl(6, 20, 6, 0, 16, CONCRETE, 4.2, 18),
    box(3, 10, 3, 18, 0, 8, STEEL), box(0.4, 12, 0.4, 20, 10, 8, STEEL),
  ],
  camp: () => {
    const g: THREE.BufferGeometry[] = [];
    for (let r = 0; r < 3; r++) for (let c = 0; c < 4; c++) g.push(roof(4, 3, 5, -9 + c * 6, 0, -8 + r * 7, CANVAS));
    g.push(box(12, 4, 6, 12, 0, 6, TIMBER), roof(12, 2, 6, 12, 4, 6, OLIVE), box(12, 4, 6, 12, 0, -6, TIMBER), roof(12, 2, 6, 12, 4, -6, OLIVE));
    g.push(box(0.3, 12, 0.3, 4, 0, 14, STEEL), box(3, 2, 0.1, 5.6, 9.5, 14, '#b33a2c'));
    g.push(box(18, 0.2, 10, -1, 0, 16, EARTH));
    return g;
  },
  depot: () => [
    box(20, 6, 8, -4, 0, -6, TIMBER), roof(8, 3, 20, -4, 6, -6, SLATE).rotateY(0),
    box(20, 6, 8, -4, 0, 6, TIMBER), roof(8, 3, 20, -4, 6, 6, SLATE).rotateY(0),
    box(30, 0.3, 1.2, 0, 0, 0, STEEL), box(30, 0.3, 1.2, 0, 0, 12, STEEL),
    cyl(1, 1.6, 12, 0, -2, OLIVE), cyl(1, 1.6, 14.2, 0, -2, OLIVE), cyl(1, 1.6, 12, 0, 0.2, OLIVE), cyl(1, 1.6, 14.2, 0, 0.2, OLIVE),
  ],
  bunker: () => [
    box(7, 3, 7, -10, 0, 0, CONCRETE), box(5, 0.6, 0.2, -10, 1.6, -3.6, SOOT),
    box(7, 3, 7, 0, 0, -2, CONCRETE), box(5, 0.6, 0.2, 0, 1.6, -5.6, SOOT),
    box(7, 3, 7, 10, 0, 0, CONCRETE), box(5, 0.6, 0.2, 10, 1.6, -3.6, SOOT),
    box(34, 0.6, 2, 0, 0, -9, EARTH), box(34, 1, 0.2, 0, 0, -11, STEEL),
  ],
  airfield: () => [
    box(70, 0.3, 9, 0, 0, 0, TARMAC), box(70, 0.32, 0.4, 0, 0, 0, WHITE),
    tint(new THREE.CylinderGeometry(7, 7, 18, 16, 1, false, 0, Math.PI).rotateZ(Math.PI / 2).rotateY(Math.PI / 2).translate(-18, 0, 16), STEEL),
    tint(new THREE.CylinderGeometry(7, 7, 18, 16, 1, false, 0, Math.PI).rotateZ(Math.PI / 2).rotateY(Math.PI / 2).translate(2, 0, 16), STEEL),
    box(4, 9, 4, 22, 0, 14, WHITE), box(6, 3, 6, 22, 9, 14, GLASS), box(10, 0.3, 6, 0, 0, 9, TARMAC),
  ],
  radar: () => [
    box(0.6, 30, 0.6, -2, 0, -2, STEEL), box(0.6, 30, 0.6, 2, 0, -2, STEEL), box(0.6, 30, 0.6, -2, 0, 2, STEEL), box(0.6, 30, 0.6, 2, 0, 2, STEEL),
    box(10, 3, 0.4, 0, 27, -2.2, STEEL), box(8, 5, 6, 10, 0, 6, CONCRETE), box(8, 0.5, 6, 10, 5, 6, SLATE),
    box(0.6, 26, 0.6, -14, 0, 0, STEEL), box(0.6, 26, 0.6, 14, 0, 0, STEEL),
  ],
  shipyard: () => [
    box(10, 1.5, 44, 0, 0, 0, CONCRETE), box(6, 5, 30, 0, 1.5, 2, '#5e666c'), box(4, 3, 10, 0, 6.5, 0, '#7a8286'),
    box(1, 24, 1, -8, 0, -18, STEEL), box(1, 24, 1, 8, 0, -18, STEEL), box(1, 24, 1, -8, 0, 18, STEEL), box(1, 24, 1, 8, 0, 18, STEEL),
    box(18, 1.4, 1.4, 0, 24, -18, STEEL), box(18, 1.4, 1.4, 0, 24, 18, STEEL), box(1.4, 1.4, 38, 0, 24, 0, STEEL),
    box(14, 8, 10, 16, 0, 12, BRICK), roof(14, 3, 10, 16, 8, 12, SLATE),
  ],
  battery: () => [
    box(16, 4, 10, 0, 0, 0, CONCRETE), box(18, 2, 12, 0, 0, 2, EARTH),
    tint(new THREE.CylinderGeometry(0.5, 0.6, 12, 8).rotateX(Math.PI / 2).translate(-4, 3, -10), SOOT),
    tint(new THREE.CylinderGeometry(0.5, 0.6, 12, 8).rotateX(Math.PI / 2).translate(4, 3, -10), SOOT),
    box(4, 3, 4, 10, 0, 8, CONCRETE),
  ],
  railyard: () => {
    const g: THREE.BufferGeometry[] = [];
    for (let i = 0; i < 6; i++) g.push(box(50, 0.25, 0.9, 0, 0, -10 + i * 3.4, STEEL));
    g.push(box(22, 8, 12, 12, 0, 14, BRICK), roof(12, 3, 22, 12, 8, 14, SLATE));
    g.push(box(8, 3, 2.6, -12, 0.3, -6.6, SOOT), box(8, 3, 2.6, 2, 0.3, -3.2, '#6a4a3a'), box(8, 3, 2.6, -4, 0.3, 3.6, '#5a6048'));
    return g;
  },
  warehouse: () => [
    box(26, 7, 9, 0, 0, -6, TIMBER), roof(9, 3, 26, 0, 7, -6, SLATE),
    box(26, 7, 9, 0, 0, 6, BRICK), roof(9, 3, 26, 0, 7, 6, SLATE), box(30, 0.2, 3, 0, 0, 0, EARTH),
  ],
};

const built = new Map<string, THREE.BufferGeometry>();
/** A kind's merged geometry (model metres), built on first use. */
export function structureGeometry(kind: string): THREE.BufferGeometry | null {
  let g = built.get(kind);
  if (g) return g;
  const make = MODELS[kind];
  if (!make) return null;
  g = mergeGeometries(make().map((p) => (p.index ? p.toNonIndexed() : p)), false)!;
  g.computeVertexNormals();
  g.computeBoundingSphere();
  built.set(kind, g);
  return g;
}

/** Map pixels a building's plot takes (its footprint at the towns' scale, and some room around it). */
export const PLOT_PX = 1.4;

export class StructureLayer {
  group = new THREE.Group();
  private solid = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85, metalness: 0.05 });
  private rising = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.9, transparent: true, opacity: 0.72, color: '#e6d9b0' });
  private meshes = new Map<string, THREE.InstancedMesh>();
  private list: StructureView[] = [];
  private lastCam = NaN;
  private ghost: THREE.Mesh | null = null;
  private ghostKind = '';
  private ghostOk = new THREE.MeshBasicMaterial({ color: '#86d05a', transparent: true, opacity: 0.55, depthWrite: false });
  private ghostBad = new THREE.MeshBasicMaterial({ color: '#e0503a', transparent: true, opacity: 0.55, depthWrite: false });

  constructor(private r: MapRenderer) {
    r.scene.add(this.group);
  }

  sync(v: View) {
    this.list = v.structures ?? [];
    this.lastCam = NaN;
  }

  frame(): void {
    const camX = this.r.rig.target.x;
    if (Math.abs(camX - this.lastCam) < 1) return;
    this.lastCam = camX;
    const counts = new Map<string, number>();
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), p = new THREE.Vector3(), up = new THREE.Vector3(0, 1, 0);
    for (const s of this.list) {
      const rising = s.months > 0;
      const key = `${s.kind}:${rising ? 1 : 0}`;
      const n = counts.get(key) ?? 0;
      let mesh = this.meshes.get(key);
      if (!mesh || n >= mesh.instanceMatrix.count) {
        const geo = structureGeometry(s.kind);
        if (!geo) continue;
        const next = new THREE.InstancedMesh(geo, rising ? this.rising : this.solid, Math.max(8, (mesh?.instanceMatrix.count ?? 4) * 2));
        next.frustumCulled = false;
        if (mesh) { this.group.remove(mesh); mesh.dispose(); }
        this.group.add(next);
        this.meshes.set(key, next);
        mesh = next;
        // (the loop refills every instance below, so nothing is lost by starting afresh)
        counts.clear();
        this.lastCam = NaN;
        return this.frame();
      }
      const [x, z] = pxToWorld(s.x, s.y);
      p.set(nearestCopy(x, camX), groundY(s.x, s.y), z);
      q.setFromAxisAngle(up, (s.rot * Math.PI) / 180);
      // going up: the frame rises with the work done
      const done = rising ? 0.2 + 0.8 * (1 - s.months / Math.max(1, s.total)) : 1;
      sc.set(TOWN_SCALE, TOWN_SCALE * done, TOWN_SCALE);
      m4.compose(p, q, sc);
      mesh.setMatrixAt(n, m4);
      counts.set(key, n + 1);
    }
    for (const [k, mesh] of this.meshes) {
      mesh.count = counts.get(k) ?? 0;
      mesh.visible = mesh.count > 0;
      mesh.instanceMatrix.needsUpdate = true;
    }
    this.r.invalidate();
  }

  /** The building under the cursor (for demolition in build mode), by its screen position. */
  pick(clientX: number, clientY: number, canvas: HTMLCanvasElement): StructureView | null {
    const rect = canvas.getBoundingClientRect();
    const camX = this.r.rig.target.x;
    const pxw = this.r.pxWorld();
    const radius = Math.max(10, (30 * TOWN_SCALE) / pxw);
    let best: StructureView | null = null, bd = radius * radius;
    const v = new THREE.Vector3();
    for (const s of this.list) {
      const [x, z] = pxToWorld(s.x, s.y);
      const pr = this.r.project(v.set(nearestCopy(x, camX), groundY(s.x, s.y) + 8 * TOWN_SCALE, z));
      if (!pr.visible) continue;
      const d = (pr.x - (clientX - rect.left)) ** 2 + (pr.y - (clientY - rect.top)) ** 2;
      if (d < bd) { bd = d; best = s; }
    }
    return best;
  }

  /** The placement ghost: a kind at a map point, green or red; null hides it. */
  setGhost(kind: string | null, px = 0, py = 0, ok = true, rot = 0) {
    if (!kind) { if (this.ghost) this.ghost.visible = false; this.r.invalidate(); return; }
    if (!this.ghost || this.ghostKind !== kind) {
      const geo = structureGeometry(kind);
      if (!geo) return;
      if (this.ghost) this.group.remove(this.ghost);
      this.ghost = new THREE.Mesh(geo, this.ghostOk);
      this.ghost.renderOrder = 8;
      this.ghostKind = kind;
      this.group.add(this.ghost);
    }
    const [x, z] = pxToWorld(px, py);
    this.ghost.position.set(nearestCopy(x, this.r.rig.target.x), groundY(px, py) + 0.001, z);
    this.ghost.rotation.set(0, (rot * Math.PI) / 180, 0);
    this.ghost.scale.setScalar(TOWN_SCALE * 1.05);
    this.ghost.material = ok ? this.ghostOk : this.ghostBad;
    this.ghost.visible = true;
    this.r.invalidate();
  }
}
