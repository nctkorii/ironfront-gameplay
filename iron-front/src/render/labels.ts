// Country names painted flat onto the map, oriented along each territory's main axis.
import * as THREE from 'three';
import type { GameState } from '../game/types';
import type { MapRenderer } from './MapRenderer';
import { WORLD_PER_PX } from '../map/projection';

interface Label {
  mesh: THREE.Mesh;
  fontWorld: number;
}

export class LabelLayer {
  group = new THREE.Group();
  private labels: Label[] = [];
  private lastKey = '';

  constructor(private r: MapRenderer) {
    r.scene.add(this.group);
  }

  update(g: GameState, force = false) {
    const key = g.provinces.map((p) => p.owner).join(',') + Object.values(g.nations).map((n) => n.name).join(',');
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

    // connected clusters of provinces per owner
    const seen = new Uint8Array(g.provinces.length);
    for (const start of g.provinces) {
      if (!start.id || seen[start.id] || !start.owner || !start.area) continue;
      const owner = start.owner;
      const cluster: number[] = [];
      const stack = [start.id];
      seen[start.id] = 1;
      while (stack.length) {
        const id = stack.pop()!;
        cluster.push(id);
        for (const nb of g.provinces[id].neighbors) {
          if (seen[nb] || g.provinces[nb].owner !== owner) continue;
          seen[nb] = 1;
          stack.push(nb);
        }
      }
      const area = cluster.reduce((s, id) => s + g.provinces[id].area, 0);
      if (area < 900) continue;
      // weighted PCA of province centres (unwrapped around the first one)
      const x0 = g.provinces[cluster[0]].x;
      let sw = 0, mx = 0, my = 0;
      const pts = cluster.map((id) => {
        const p = g.provinces[id];
        let x = p.x;
        if (x - x0 > 2048) x -= 4096;
        else if (x0 - x > 2048) x += 4096;
        return { x, y: p.y, w: p.area };
      });
      for (const p of pts) {
        sw += p.w;
        mx += p.x * p.w;
        my += p.y * p.w;
      }
      mx /= sw;
      my /= sw;
      let cxx = 0, cyy = 0, cxy = 0;
      for (const p of pts) {
        const dx = p.x - mx, dy = p.y - my;
        cxx += dx * dx * p.w;
        cyy += dy * dy * p.w;
        cxy += dx * dy * p.w;
      }
      cxx /= sw;
      cyy /= sw;
      cxy /= sw;
      // include each province's own extent so single-province countries get a sane size
      const own = area / cluster.length / 6;
      cxx += own;
      cyy += own;
      const tr = cxx + cyy, det = cxx * cyy - cxy * cxy;
      const l1 = tr / 2 + Math.sqrt(Math.max(0, (tr * tr) / 4 - det));
      let angle = Math.atan2(l1 - cxx, cxy || 1e-6);
      if (Math.abs(cxy) < 1e-6) angle = cxx >= cyy ? 0 : Math.PI / 2;
      if (angle > Math.PI / 2) angle -= Math.PI;
      if (angle < -Math.PI / 2) angle += Math.PI;
      angle = THREE.MathUtils.clamp(angle, -0.6, 0.6);
      const lenPx = Math.min(Math.sqrt(l1) * 3.2, Math.sqrt(area) * 1.6);
      const name = (g.nations[owner]?.name ?? owner).toUpperCase();
      const fontPx = THREE.MathUtils.clamp(lenPx / (name.length * 0.72), 6, 150);
      this.addLabel(name, (mx + 4096) % 4096, my, angle, fontPx * WORLD_PER_PX);
    }
  }

  private addLabel(text: string, px: number, py: number, angle: number, fontWorld: number) {
    const cv = document.createElement('canvas');
    const fontSize = 64;
    const ctx = cv.getContext('2d')!;
    const font = `600 ${fontSize}px "Cinzel", "Trajan Pro", Georgia, serif`;
    ctx.font = font;
    const spacing = fontSize * 0.18;
    const w = Math.ceil(ctx.measureText(text).width + spacing * text.length + 20);
    cv.width = w;
    cv.height = fontSize + 24;
    ctx.font = font;
    ctx.textBaseline = 'middle';
    ctx.lineJoin = 'round';
    let x = 10;
    for (const ch of text) {
      ctx.strokeStyle = 'rgba(255,248,230,0.35)';
      ctx.lineWidth = 6;
      ctx.strokeText(ch, x, cv.height / 2);
      ctx.fillStyle = 'rgba(28,22,16,0.72)';
      ctx.fillText(ch, x, cv.height / 2);
      x += ctx.measureText(ch).width + spacing;
    }
    const tex = new THREE.CanvasTexture(cv);
    tex.colorSpace = THREE.SRGBColorSpace;
    tex.anisotropy = 4;
    const hWorld = fontWorld * (cv.height / fontSize);
    const wWorld = hWorld * (cv.width / cv.height);
    const geo = new THREE.PlaneGeometry(wWorld, hWorld).rotateX(-Math.PI / 2);
    const mat = new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false, opacity: 1 });
    const mesh = new THREE.Mesh(geo, mat);
    const pos = this.r.worldOf(px, py, 0.03);
    mesh.position.copy(pos);
    mesh.rotation.y = -angle;
    mesh.renderOrder = 3;
    this.group.add(mesh);
    this.labels.push({ mesh, fontWorld });
  }

  frame() {
    const pxw = this.r.pxWorld();
    for (const l of this.labels) {
      const screen = l.fontWorld / pxw;
      // fade out when too small to read or so big it covers the view
      const a = THREE.MathUtils.smoothstep(screen, 7, 13) * (1 - THREE.MathUtils.smoothstep(screen, 90, 160));
      const m = l.mesh.material as THREE.MeshBasicMaterial;
      m.opacity = a;
      l.mesh.visible = a > 0.02;
    }
  }
}
