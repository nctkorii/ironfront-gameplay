// Card pictures for the army, navy and air panels, rendered from the game's own 3D models: a small offscreen
// renderer photographs a soldier squad, a gun team, a tank or a ship in its nation's uniform or livery, once, and
// the picture is cached as an image URL.
import * as THREE from 'three';
import { geometry } from '../render/models';
import { procGeometry } from '../render/vehicles';
import { planeGeometry, shipGeometry } from '../render/craft';
import { store } from '../app/store';

let r: THREE.WebGLRenderer | null = null;
let scene: THREE.Scene;
let cam: THREE.PerspectiveCamera;
let mat: THREE.MeshStandardMaterial;
const cache = new Map<string, string>();
const W = 160, H = 112;

function setup() {
  if (r) return;
  const canvas = document.createElement('canvas');
  canvas.width = W;
  canvas.height = H;
  r = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, preserveDrawingBuffer: true });
  r.setPixelRatio(1);
  r.setSize(W, H, false);
  r.outputColorSpace = THREE.SRGBColorSpace;
  r.toneMapping = THREE.ACESFilmicToneMapping;
  scene = new THREE.Scene();
  scene.add(new THREE.HemisphereLight(0xf0ece0, 0x3a3326, 1.5));
  const sun = new THREE.DirectionalLight(0xfff0dc, 2.2);
  sun.position.set(-3, 5, 4);
  scene.add(sun);
  cam = new THREE.PerspectiveCamera(30, W / H, 0.05, 200);
  mat = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.75, metalness: 0.05 });
}

/** Photograph a set of geometries (already placed) framed to fit. */
function shoot(key: string, parts: { g: THREE.BufferGeometry; m: THREE.Matrix4 }[], yaw = 0.7, pitch = 0.32): string {
  setup();
  const group = new THREE.Group();
  const box = new THREE.Box3();
  for (const p of parts) {
    const mesh = new THREE.Mesh(p.g, mat);
    mesh.applyMatrix4(p.m);
    group.add(mesh);
    mesh.updateMatrixWorld();
    if (!p.g.boundingBox) p.g.computeBoundingBox();
    box.union(p.g.boundingBox!.clone().applyMatrix4(mesh.matrixWorld));
  }
  scene.add(group);
  const c = box.getCenter(new THREE.Vector3());
  const size = box.getSize(new THREE.Vector3()).length();
  const dist = size * 1.35;
  cam.position.set(c.x + Math.sin(yaw) * Math.cos(pitch) * dist, c.y + Math.sin(pitch) * dist, c.z + Math.cos(yaw) * Math.cos(pitch) * dist);
  cam.lookAt(c);
  r!.render(scene, cam);
  const url = r!.domElement.toDataURL('image/png');
  scene.remove(group);
  cache.set(key, url);
  return url;
}

const M = (x = 0, y = 0, z = 0, s = 1, yaw = 0) => new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), yaw), new THREE.Vector3(s, s, s));

/** A picture of an arm ('inf', 'art', 'hart', 'cav', 'tank', 'motinf', or a division type) in a nation's kit. */
export function armImage(tag: string, arm: string): string | null {
  const v = store.v;
  const keys: string[] | undefined = (v as any)?.models?.[tag] ?? (v as any)?.models?.[Object.keys((v as any)?.models ?? {})[0]];
  if (!keys) return null;
  const [soldier, rider, gun, tank, lorry] = keys;
  const key = `arm:${tag}:${arm}:${keys.join('|')}`;
  const hit = cache.get(key);
  if (hit) return hit;
  const parts: { g: THREE.BufferGeometry; m: THREE.Matrix4 }[] = [];
  const add = (k: string | undefined, m: THREE.Matrix4) => { if (!k) return; const g = k.startsWith('proc:') ? procGeometry(k) : geometry(k); if (g) parts.push({ g, m }); };
  switch (arm) {
    case 'art': case 'hart':
      add(gun, M(0, 0, 0, 1, Math.PI));
      add(soldier + '#2', M(1.4, 0, 0.6, 1, Math.PI * 1.1));
      add(soldier + '#0', M(-1.2, 0, 1.2, 1, Math.PI));
      if (arm === 'hart') add(rider, M(2.8, 0, -1.5, 1, Math.PI * 0.9));
      break;
    case 'cav':
      add(rider, M(0, 0, 0, 1, Math.PI));
      add(rider, M(1.6, 0, 1.2, 1, Math.PI * 1.05));
      break;
    case 'tank':
      add(tank, M(0, 0, 0, 1, Math.PI));
      add(soldier + '#0', M(2.2, 0, 1.4, 1, Math.PI));
      break;
    case 'motinf': case 'mot':
      add(lorry, M(0, 0, 0, 1, Math.PI));
      add(soldier + '#0', M(2, 0, 1, 1, Math.PI));
      add(soldier + '#2', M(2.8, 0, 0, 1, Math.PI));
      break;
    default:
      add(soldier + '#0', M(0, 0, 0, 1, Math.PI));
      add(soldier + '#2', M(0.9, 0, 0.7, 1, Math.PI));
      add(soldier + '#0', M(-0.9, 0, 0.8, 1, Math.PI * 0.95));
  }
  if (!parts.length) return null;
  return shoot(key, parts);
}

/** A picture of a warship class ('bb', 'cr', 'sub', 'cv', 'tr') or an aircraft ('ftr', 'bmb', 'rcn', 'nav', 'trn'). */
export function craftImage(tag: string, kind: string): string | null {
  const v = store.v;
  const color = v?.nations[tag]?.color ?? '#888';
  const year = v?.date.y ?? 1914;
  const key = `craft:${tag}:${kind}:${year >= 1934 ? 1 : 0}`;
  const hit = cache.get(key);
  if (hit) return hit;
  const ship = ['bb', 'cr', 'sub', 'cv', 'tr'].includes(kind);
  const g = ship ? shipGeometry(kind, tag, color) : planeGeometry(kind, tag, color, year, v?.nations[tag]?.gov === 'Communist');
  if (!g) return null;
  return shoot(key, [{ g, m: M() }], ship ? 0.9 : 0.6, ship ? 0.28 : 0.55);
}
