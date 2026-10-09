// The 3D pilot (docs/battle-plans/README.md, "3D pilot"): Chinese infantry of 1912 drawn as a stand made in Blender —
// four Beiyang infantrymen on real human bodies (MakeHuman's CC0 base mesh through MPFB), in the winter uniform with
// their kit, the Hanyang 88 and the five-colour flag (tools/blender/infantry_stand.py). Four levels of detail, each one
// InstancedMesh (one draw call however many stands), chosen per stand by how tall it shows on screen:
//   lod0 ≈ 190,000 triangles (its own file, fetched only if a stand is ever shown that large), lod1 ≈ 33,000,
//   lod2 ≈ 8,600, lod3 ≈ 1,100 (at the closest map zoom a stand is about 45 px tall: lod3).
// The files are meshopt-compressed (gltfpack): 357 KB for lod1–3, 962 KB for lod0. Colours are vertex colours.
// Behind ?stands=1: standing Chinese infantry show the stand instead of their figures (see UnitLayer.useStands);
// ?stands=view opens the stand on a turntable (render/standview.ts).
import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/examples/jsm/libs/meshopt_decoder.module.js';
import type { MapRenderer } from './MapRenderer';
import { FIGURE } from './units';

/** Where a stand goes: ground position and facing. */
export interface StandSpot { x: number; y: number; z: number; yaw: number }

/** The men are 1.68 m tall in the model; drawn at the figures' height (FIGURE). The stand stands 2.5 m to the flag's top. */
export const SOLDIER_M = 1.68;
const STAND_M = 2.5;
/** Screen heights (px) above which a closer level of detail is drawn: lod0, lod1, lod2 (else lod3). */
// (measured on an Apple M3: with 300 stands on screen at the closest zoom, LOD2 everywhere cost +6 ms a frame; below 60 px
// LOD3's 1,100 triangles read the same)
export const LOD_PX = [260, 120, 60];

const base = () => `${import.meta.env.BASE_URL}models/`;

/** Load the stand's levels of detail: the geometries by name ("stand_lod1" …), and the file's size. */
export async function loadStand(file: string): Promise<{ geos: Map<string, THREE.BufferGeometry>; bytes: number }> {
  const buf = await (await fetch(base() + file)).arrayBuffer();
  const loader = new GLTFLoader();
  loader.setMeshoptDecoder(MeshoptDecoder);
  const gltf = await loader.parseAsync(buf, base());
  const geos = new Map<string, THREE.BufferGeometry>();
  gltf.scene.updateMatrixWorld(true);
  gltf.scene.traverse((o) => {
    const m = o as THREE.Mesh;
    if (!m.isMesh) return;
    const g = (m.geometry as THREE.BufferGeometry).clone();
    // (glTF is Y-up, the men face +Z: as the map wants them)
    g.applyMatrix4(m.matrixWorld);
    geos.set(m.name.replace(/\.\d+$/, ''), g);
  });
  return { geos, bytes: buf.byteLength };
}

export function standMaterial() {
  return new THREE.MeshLambertMaterial({ vertexColors: true });
}

export const triangles = (g: THREE.BufferGeometry) => (g.index ? g.index.count : g.getAttribute('position').count) / 3;

export class StandLayer {
  private lods: (THREE.InstancedMesh | null)[] = [null, null, null, null];
  ready = false;
  /** Triangles of each level of detail, bytes loaded, load time (ms), and how many stands each level drew last frame. */
  tris: number[] = [0, 0, 0, 0];
  bytes = 0;
  loadMs = 0;
  drawn = [0, 0, 0, 0];
  private lod0Wanted = false;
  private mat = standMaterial();
  private m4 = new THREE.Matrix4();
  private p = new THREE.Vector3();
  private q = new THREE.Quaternion();
  private s = new THREE.Vector3();
  private up = new THREE.Vector3(0, 1, 0);

  constructor(private r: MapRenderer, readonly max = 1024) {
    this.s.setScalar(FIGURE / SOLDIER_M);
  }

  private add(k: number, g: THREE.BufferGeometry) {
    const im = new THREE.InstancedMesh(g, this.mat, this.max);
    im.count = 0;
    im.frustumCulled = false;
    im.renderOrder = 2;
    this.r.scene.add(im);
    this.lods[k] = im;
    this.tris[k] = triangles(g);
  }

  async load() {
    const t0 = performance.now();
    const { geos, bytes } = await loadStand('infantry_stand.glb');
    for (const k of [1, 2, 3]) {
      const g = geos.get(`stand_lod${k}`);
      if (!g) throw new Error(`infantry_stand.glb: no stand_lod${k}`);
      this.add(k, g);
    }
    this.bytes = bytes;
    this.loadMs = Math.round(performance.now() - t0);
    this.ready = true;
  }

  /** The full detail, fetched the first time a stand shows that large. */
  private async loadLod0() {
    const { geos, bytes } = await loadStand('infantry_stand_lod0.glb');
    const g = geos.get('stand_lod0');
    if (g) this.add(0, g);
    this.bytes += bytes;
  }

  /** Draw stands at these spots this frame, each at the level of detail its size on screen calls for. */
  frame(spots: StandSpot[]) {
    if (!this.ready) return;
    const cam = this.r.camera;
    const k = (this.r.renderer.domElement.clientHeight || 720) / (2 * Math.tan(THREE.MathUtils.degToRad(cam.fov / 2)));
    const height = STAND_M * this.s.x;
    const n = [0, 0, 0, 0];
    for (const sp of spots) {
      if (n[0] + n[1] + n[2] + n[3] >= this.max) break;
      this.p.set(sp.x, sp.y, sp.z);
      const px = (height * k) / Math.max(1e-3, this.p.distanceTo(cam.position));
      let lod = px >= LOD_PX[0] ? 0 : px >= LOD_PX[1] ? 1 : px >= LOD_PX[2] ? 2 : 3;
      if (lod === 0 && !this.lods[0]) {
        if (!this.lod0Wanted) { this.lod0Wanted = true; this.loadLod0().catch(() => {}); }
        lod = 1;
      }
      this.q.setFromAxisAngle(this.up, sp.yaw);
      this.m4.compose(this.p, this.q, this.s);
      this.lods[lod]!.setMatrixAt(n[lod]++, this.m4);
    }
    this.lods.forEach((im, i) => {
      if (!im) return;
      im.count = n[i];
      im.instanceMatrix.needsUpdate = true;
    });
    this.drawn = n;
    this.r.invalidate();
  }

  dispose() {
    for (const im of this.lods) if (im) { this.r.scene.remove(im); im.dispose(); }
    this.lods = [null, null, null, null];
    this.ready = false;
  }
}
