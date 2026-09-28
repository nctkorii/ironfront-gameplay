// The procedural models baked by the tools (`tools/Sim webmodels` → data/models.bin.gz): soldiers and cavalry in
// each nation's uniform of the period, field guns, tanks and lorries, and trees. Geometries are built on first use.
import * as THREE from 'three';

interface RawMesh {
  pos: Float32Array;
  nrm: Int8Array;
  col: Uint8Array;
  uv: Uint16Array;
  idx: Uint32Array;
}

const raw = new Map<string, RawMesh>();
const alias = new Map<string, string>();
const built = new Map<string, THREE.BufferGeometry>();
let foliage: THREE.Texture | null = null;

async function fetchBytes(url: string): Promise<Uint8Array> {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`Could not load ${url} (${res.status})`);
  const buf = new Uint8Array(await res.arrayBuffer());
  if (buf[0] === 0x1f && buf[1] === 0x8b) {
    const stream = new Blob([buf]).stream().pipeThrough(new DecompressionStream('gzip'));
    return new Uint8Array(await new Response(stream).arrayBuffer());
  }
  return buf;
}

export async function loadModels() {
  const base = new URL('data/', document.baseURI).href;
  const bin = await fetchBytes(base + 'models.bin.gz');
  const dv = new DataView(bin.buffer, bin.byteOffset, bin.byteLength);
  const td = new TextDecoder();
  if (td.decode(bin.subarray(0, 7)) !== 'IFMDL02') throw new Error('Unexpected model data — run the model bake');
  let o = 7;
  const count = dv.getInt32(o, true);
  o += 4;
  const str = () => {
    const n = dv.getUint16(o, true);
    o += 2;
    const s = td.decode(bin.subarray(o, o + n));
    o += n;
    return s;
  };
  const copy = <T extends ArrayBufferView>(Ctor: new (n: number) => T, n: number, bytes: number): T => {
    const a = new Ctor(n);
    new Uint8Array(a.buffer).set(bin.subarray(o, o + bytes));
    o += bytes;
    return a;
  };
  for (let k = 0; k < count; k++) {
    const key = str();
    const kind = bin[o++];
    if (kind === 1) {
      alias.set(key, str());
      continue;
    }
    const nv = dv.getInt32(o, true), ni = dv.getInt32(o + 4, true);
    o += 8;
    const pos = copy(Float32Array, nv * 3, nv * 12);
    const nrm = copy(Int8Array, nv * 4, nv * 4);
    const col = copy(Uint8Array, nv * 4, nv * 4);
    const uv = copy(Uint16Array, nv * 2, nv * 4);
    const idx = copy(Uint32Array, ni, ni * 4);
    raw.set(key, { pos, nrm, col, uv, idx });
  }
  foliage = await new THREE.TextureLoader().loadAsync(base + 'foliage.png');
  foliage.colorSpace = THREE.SRGBColorSpace;
  foliage.anisotropy = 4;
}

export const foliageAtlas = () => foliage!;

/** sRGB byte → linear float (vertex colours are lit in linear space). */
const LIN = new Float32Array(256).map((_, i) => {
  const c = i / 255;
  return c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
});

/** The geometry for a model key (following aliases), or null if the bake has no such model. Models face −Z. */
export function geometry(key: string): THREE.BufferGeometry | null {
  const k = alias.get(key) ?? key;
  let g = built.get(k);
  if (g) return g;
  const r = raw.get(k);
  if (!r) return null;
  const n = r.pos.length / 3;
  // the models were built for Unity's left-handed axes (facing +Z): mirror Z for three.js's right-handed ones;
  // the model then faces −Z
  const pos = new Float32Array(r.pos);
  for (let i = 0; i < n; i++) pos[i * 3 + 2] = -pos[i * 3 + 2];
  const nrm = new Float32Array(n * 3);
  const col = new Float32Array(n * 3);
  const uv = new Float32Array(n * 2);
  for (let i = 0; i < n; i++) {
    nrm[i * 3] = r.nrm[i * 4] / 127;
    nrm[i * 3 + 1] = r.nrm[i * 4 + 1] / 127;
    nrm[i * 3 + 2] = -r.nrm[i * 4 + 2] / 127;
    col[i * 3] = LIN[r.col[i * 4]];
    col[i * 3 + 1] = LIN[r.col[i * 4 + 1]];
    col[i * 3 + 2] = LIN[r.col[i * 4 + 2]];
    uv[i * 2] = r.uv[i * 2] / 65535;
    uv[i * 2 + 1] = r.uv[i * 2 + 1] / 65535;
  }
  g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('normal', new THREE.BufferAttribute(nrm, 3));
  g.setAttribute('color', new THREE.BufferAttribute(col, 3));
  g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
  // the mirror reverses each triangle's handedness: swap two corners so the front faces point outward again
  const idx = new Uint32Array(r.idx);
  for (let t = 0; t + 2 < idx.length; t += 3) {
    const b = idx[t + 1];
    idx[t + 1] = idx[t + 2];
    idx[t + 2] = b;
  }
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeBoundingSphere();
  g.computeBoundingBox();
  built.set(k, g);
  return g;
}

export function hasModel(key: string) {
  return raw.has(alias.get(key) ?? key);
}
