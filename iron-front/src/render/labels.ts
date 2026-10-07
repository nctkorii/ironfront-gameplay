// Realm names painted across the land, along each territory's main axis, as on a printed atlas.
import * as THREE from 'three';
import type { View } from '../types';
import type { MapData } from '../map/world';
import { nearestCopy, pxToWorld, WORLD_PER_PX } from '../map/world';
import type { MapRenderer } from './MapRenderer';
import { groundAt } from './ground';
import { tr as translate, zh } from '../i18n';

/** A label's width per character, in font sizes (letters with their spacing; Chinese characters are square). */
const CHAR_W = zh ? 1.4 : 0.72;

interface Label {
  mesh: THREE.Mesh;
  x: number;
  z: number;
  fontWorld: number;
}

export class LabelLayer {
  group = new THREE.Group();
  private labels: Label[] = [];
  private lastKey = '';

  constructor(private r: MapRenderer, private map: MapData) {
    r.scene.add(this.group);
  }

  update(v: View, force = false) {
    const key = v.prov.map((p) => (p ? p[0] : '')).join(',') + Object.values(v.nations).map((n) => n.name).join(',');
    if (!force && key === this.lastKey) return;
    this.lastKey = key;
    for (const l of this.labels) {
      this.group.remove(l.mesh);
      l.mesh.geometry.dispose();
      const m = l.mesh.material as THREE.MeshBasicMaterial;
      m.map?.dispose();
      m.dispose();
    }
    this.labels = [];
    const geo = this.map.provinces;
    const owner = (id: number) => v.prov[id]?.[0] ?? '';
    const seen = new Uint8Array(v.prov.length);
    for (let start = 1; start < v.prov.length; start++) {
      const g0 = geo[start];
      if (!g0 || seen[start] || !owner(start) || !g0.area) continue;
      const o = owner(start);
      const cluster: number[] = [];
      const stack = [start];
      seen[start] = 1;
      while (stack.length) {
        const id = stack.pop()!;
        cluster.push(id);
        for (const nb of geo[id]!.neighbors) {
          if (seen[nb] || owner(nb) !== o) continue;
          seen[nb] = 1;
          stack.push(nb);
        }
      }
      const area = cluster.reduce((s, id) => s + geo[id]!.area, 0);
      if (area < 600) continue;
      // weighted principal axis of the province centres (unwrapped around the first province)
      const ref = geo[cluster[0]]!.cx;
      const ux = (x: number) => (Math.abs(x - ref) > this.map.width / 2 ? x + (x < ref ? this.map.width : -this.map.width) : x);
      let sw = 0, mx = 0, my = 0;
      const pts = cluster.map((id) => ({ x: ux(geo[id]!.cx), y: geo[id]!.cy, w: geo[id]!.area }));
      for (const p of pts) { sw += p.w; mx += p.x * p.w; my += p.y * p.w; }
      mx /= sw; my /= sw;
      let cxx = 0, cyy = 0, cxy = 0;
      for (const p of pts) {
        const dx = p.x - mx, dy = p.y - my;
        cxx += dx * dx * p.w; cyy += dy * dy * p.w; cxy += dx * dy * p.w;
      }
      cxx /= sw; cyy /= sw; cxy /= sw;
      const own = area / cluster.length / 6;
      cxx += own; cyy += own;
      const tr = cxx + cyy, det = cxx * cyy - cxy * cxy;
      const l1 = tr / 2 + Math.sqrt(Math.max(0, (tr * tr) / 4 - det));
      let angle = Math.abs(cxy) < 1e-6 ? (cxx >= cyy ? 0 : Math.PI / 2) : Math.atan2(l1 - cxx, cxy);
      if (angle > Math.PI / 2) angle -= Math.PI;
      if (angle < -Math.PI / 2) angle += Math.PI;
      angle = THREE.MathUtils.clamp(angle, -0.6, 0.6);
      const lenPx = Math.min(Math.sqrt(l1) * 3.2, Math.sqrt(area) * 1.6);
      const name = zh ? translate(v.nations[o]?.name ?? o) : (v.nations[o]?.name ?? o).toUpperCase();
      const fontPx = THREE.MathUtils.clamp(lenPx / (name.length * CHAR_W), 5, 160);
      let best = cluster[0], bd = Infinity;
      for (const id of cluster) {
        const d = (ux(geo[id]!.cx) - mx) ** 2 + (geo[id]!.cy - my) ** 2;
        if (d < bd) { bd = d; best = id; }
      }
      const inside = bd < area * 0.4;
      const lx = inside ? mx : geo[best]!.cx, ly = inside ? my : geo[best]!.cy;
      // the name must lie on its own land: shrink it until nearly all of it does, so it never runs across a neighbour
      const fit = this.fitInside(name, lx, ly, angle, fontPx, o, owner);
      if (!fit) continue;
      const [x, z] = pxToWorld(lx, ly);
      this.addLabel(name, x, z, angle, fit * WORLD_PER_PX);
    }
  }

  /** The largest font size (map px, at most `fontPx`) at which the name's box stays on the realm's land, or 0. */
  private fitInside(name: string, cx: number, cy: number, angle: number, fontPx: number, tag: string, owner: (id: number) => string): number {
    const W = this.map.width, H = this.map.height, ids = this.map.ids;
    const ax = Math.cos(angle), ay = Math.sin(angle);
    for (let f = fontPx; f >= 5; f *= 0.85) {
      const half = (name.length * CHAR_W * f) / 2, hh = f * 0.35;
      let hit = 0, n = 0;
      for (let i = 0; i <= 12; i++) {
        const t = -half + (2 * half * i) / 12;
        for (const o of [-hh, 0, hh]) {
          const px = cx + ax * t - ay * o, py = cy + ay * t + ax * o;
          const ix = ((Math.round(px) % W) + W) % W, iy = Math.round(py);
          n++;
          if (iy >= 0 && iy < H && owner(ids[iy * W + ix]) === tag) hit++;
        }
      }
      if (hit / n >= 0.82) return f;
    }
    return 0;
  }

  private addLabel(text: string, x: number, z: number, angle: number, fontWorld: number) {
    const cv = document.createElement('canvas');
    const fontSize = 64;
    const ctx = cv.getContext('2d')!;
    const font = zh
      ? `600 ${fontSize}px "Songti SC", "STSong", "SimSun", "Noto Serif CJK SC", "Source Han Serif SC", serif`
      : `500 ${fontSize}px "Iowan Old Style", "Palatino Linotype", Palatino, Georgia, serif`;
    ctx.font = font;
    // Chinese characters stand further apart on the map, as on a printed atlas
    const spacing = fontSize * (zh ? 0.42 : 0.22);
    const w = Math.ceil(ctx.measureText(text).width + spacing * text.length + 20);
    cv.width = w;
    cv.height = fontSize + 24;
    ctx.font = font;
    ctx.textBaseline = 'middle';
    ctx.lineJoin = 'round';
    let px = 10;
    for (const ch of text) {
      ctx.strokeStyle = 'rgba(255,248,232,0.22)';
      ctx.lineWidth = 6;
      ctx.strokeText(ch, px, cv.height / 2);
      ctx.fillStyle = 'rgba(28,24,20,0.5)';
      ctx.fillText(ch, px, cv.height / 2);
      px += ctx.measureText(ch).width + spacing;
    }
    const tex = new THREE.CanvasTexture(cv);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.anisotropy = 4;
    const hWorld = fontWorld * (cv.height / fontSize);
    const wWorld = hWorld * (cv.width / cv.height);
    const geo = new THREE.PlaneGeometry(wWorld, hWorld).rotateX(-Math.PI / 2);
    const mat = new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false, depthTest: false, toneMapped: false });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.rotation.y = -angle;
    mesh.renderOrder = 5;
    this.group.add(mesh);
    this.labels.push({ mesh, x, z, fontWorld });
  }

  frame() {
    const pxw = this.r.pxWorld();
    const camX = this.r.rig.target.x;
    for (const l of this.labels) {
      const screen = l.fontWorld / pxw;
      const a = THREE.MathUtils.smoothstep(screen, 8, 14) * (1 - THREE.MathUtils.smoothstep(screen, 90, 170));
      const m = l.mesh.material as THREE.MeshBasicMaterial;
      m.opacity = a;
      l.mesh.visible = a > 0.02;
      if (!l.mesh.visible) continue;
      const x = nearestCopy(l.x, camX);
      l.mesh.position.set(x, groundAt(x, l.z) + 0.05, l.z);
    }
  }
}
