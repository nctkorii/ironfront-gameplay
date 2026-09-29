// Air forces on the map: each airfield with wings based on it carries a clickable marker; wings out on a mission fly
// sorties you can watch — out from the airfield to their target, circling over it (the fighters weaving, the
// bombers in formation), and home again — as small models at a fixed physical size in their nation's markings.
import * as THREE from 'three';
import type { View, WingView } from '../types';
import type { MapRenderer } from './MapRenderer';
import { MAP_W, nearestCopy, pxToWorld } from '../map/world';
import { groundAt } from './ground';
import { planeGeometry } from './craft';
import { flagURL } from '../ui/flags';

export const PLANE_SCALE = 0.0042;

export interface AirCallbacks {
  onBaseClick: (prov: number, wings: number[], ev: MouseEvent) => void;
  onBaseContext: (prov: number, wings: number[], ev: MouseEvent) => void;
}

const TYPE_KEY: Record<string, string> = { FTR: 'ftr', BMB: 'bmb', RCN: 'rcn', NAV: 'nav', TRN: 'trn' };
export const MISSION_LABEL: Record<string, string> = {
  Idle: 'On the ground', Superiority: 'Air superiority', Intercept: 'Interception', Recon: 'Reconnaissance', Bombing: 'Strategic bombing',
  Support: 'Close support', NavalPatrol: 'Maritime patrol', Airlift: 'Airlift',
};

export class AirLayer {
  group = new THREE.Group();
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.55, metalness: 0.2 });
  private meshes = new Map<string, THREE.InstancedMesh>();
  private counts = new Map<string, number>();
  private wings: WingView[] = [];
  private bases = new Map<number, HTMLDivElement>();
  private view: View | null = null;
  private seats: (id: number) => [number, number];
  selected = 0;
  private lineMat = new THREE.LineDashedMaterial({ color: '#ffe08a', dashSize: 0.08, gapSize: 0.05, transparent: true, opacity: 0.85, depthTest: false });
  private line: THREE.Line | null = null;

  constructor(private r: MapRenderer, private overlay: HTMLDivElement, seats: (id: number) => [number, number], private cb: AirCallbacks) {
    this.seats = seats;
    r.scene.add(this.group);
  }

  sync(v: View) {
    this.view = v;
    this.wings = v.wings ?? [];
    const byBase = new Map<number, WingView[]>();
    for (const w of this.wings) {
      let l = byBase.get(w.base);
      if (!l) byBase.set(w.base, (l = []));
      l.push(w);
    }
    for (const [prov, ws] of byBase) {
      let el = this.bases.get(prov);
      if (!el) {
        el = document.createElement('div');
        el.className = 'airbase-icon';
        el.addEventListener('pointerdown', (e) => e.stopPropagation());
        el.addEventListener('click', (e) => { e.stopPropagation(); const l = this.wings.filter((x) => x.base === prov); this.cb.onBaseClick(prov, l.map((x) => x.id), e); });
        el.addEventListener('contextmenu', (e) => { e.preventDefault(); e.stopPropagation(); const l = this.wings.filter((x) => x.base === prov); this.cb.onBaseContext(prov, l.map((x) => x.id), e); });
        this.overlay.appendChild(el);
        this.bases.set(prov, el);
      }
      const owner = ws[0].owner;
      const n = v.nations[owner];
      const mine = owner === v.player;
      const planes = ws.reduce((a, w) => a + w.planes, 0);
      const out = ws.filter((w) => w.sorties > 0).length;
      const html = `<img src="${flagURL(n?.flag ?? '', 30, 20)}" alt=""><svg viewBox="0 0 24 24"><path d="M21 15l-8-3V5.5a1.5 1.5 0 00-3 0V12l-8 3v2l8-2v4l-2 1.5V22l3.5-1 3.5 1v-1.5L13 19v-4l8 2z" fill="currentColor"/></svg><b>${ws.length}</b>${out ? `<i class="out">${out}↗</i>` : ''}`;
      if (el.dataset.html !== html) { el.innerHTML = html; el.dataset.html = html; }
      el.className = `airbase-icon ${mine ? 'mine' : 'other'}${ws.some((w) => w.id === this.selected) ? ' selected' : ''}`;
      el.style.setProperty('--nation', n?.color ?? '#888');
      el.dataset.tip = `Airfield — ${ws.length} wing${ws.length === 1 ? '' : 's'} (${planes} aircraft)\n${ws.map((w) => `${w.name}: ${w.planes}/${w.max} · ${MISSION_LABEL[w.mission]}`).join('\n')}${mine ? '\nClick to select · right-click for orders' : ''}`;
    }
    for (const [prov, el] of this.bases) if (!byBase.has(prov)) { el.remove(); this.bases.delete(prov); }
  }

  setSelected(id: number) {
    this.selected = id;
    for (const [prov, el] of this.bases) el.classList.toggle('selected', this.wings.some((w) => w.base === prov && w.id === id));
  }

  animating() {
    return this.wings.some((w) => w.sorties > 0);
  }

  private add(key: string, geo: () => THREE.BufferGeometry | null, m: THREE.Matrix4) {
    let mesh = this.meshes.get(key);
    const n = this.counts.get(key) ?? 0;
    if (!mesh || n >= mesh.instanceMatrix.count) {
      const g = mesh?.geometry ?? geo();
      if (!g) return;
      const next = new THREE.InstancedMesh(g, this.material, Math.max(16, (mesh?.instanceMatrix.count ?? 8) * 2));
      next.frustumCulled = false;
      next.renderOrder = 8;
      if (mesh) {
        const t = new THREE.Matrix4();
        for (let i = 0; i < n; i++) { mesh.getMatrixAt(i, t); next.setMatrixAt(i, t); }
        this.group.remove(mesh);
      }
      this.group.add(next);
      this.meshes.set(key, next);
      mesh = next;
    }
    mesh.setMatrixAt(n, m);
    this.counts.set(key, n + 1);
  }

  frame(t: number, h: number) {
    const v = this.view;
    for (const k of this.counts.keys()) this.counts.set(k, 0);
    const camX = this.r.rig.target.x;
    const pxw = this.r.pxWorld();
    const show = (14 * PLANE_SCALE) / pxw > 3.5 && !!v;
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), p = new THREE.Vector3();
    const e = new THREE.Euler();
    const year = v?.date.y ?? 1914;
    if (show && v) {
      for (const w of this.wings) {
        if (w.sorties <= 0 || w.mission === 'Idle') continue;
        const [bx0, by0] = this.seats(w.base);
        let ax = w.ax;
        if (ax - bx0 > MAP_W / 2) ax -= MAP_W;
        else if (bx0 - ax > MAP_W / 2) ax += MAP_W;
        const [bx, bz] = pxToWorld(bx0, by0);
        const [tx, tz] = pxToWorld(ax, w.ay);
        const dist = Math.hypot(tx - bx, tz - bz);
        const period = 6 + dist * 1.5;
        const planes = Math.min(w.type === 'FTR' ? 4 : 3, Math.max(1, Math.ceil(w.sorties / 10)));
        const n = v.nations[w.owner];
        const communist = n?.gov === 'Communist';
        const key = `${TYPE_KEY[w.type]}:${w.owner}:${year >= 1934 ? 1 : 0}:${communist ? 1 : 0}`;
        for (let k = 0; k < planes; k++) {
          const ph = ((t / period + (w.id * 0.137) % 1 + k * 0.02) % 1 + 1) % 1;
          let x: number, z: number, yaw: number, bank = 0;
          const alt = 0.14 + (w.type === 'BMB' ? 0.06 : 0);
          let y: number;
          if (ph < 0.4 || ph > 0.6) {
            // out and back along the line, climbing out and descending home
            const out = ph < 0.4;
            const f = out ? ph / 0.4 : 1 - (ph - 0.6) / 0.4;
            x = bx + (tx - bx) * f;
            z = bz + (tz - bz) * f;
            yaw = Math.atan2(out ? tx - bx : bx - tx, out ? tz - bz : bz - tz);
            y = groundAt(x, z) + alt * Math.min(1, f * 5);
          } else {
            // over the target: a wide circuit
            const f = (ph - 0.4) / 0.2;
            const ang = f * Math.PI * 2 + k;
            const rr = w.type === 'FTR' ? 0.12 : 0.08;
            x = tx + Math.cos(ang) * rr;
            z = tz + Math.sin(ang) * rr;
            yaw = Math.atan2(-Math.sin(ang), Math.cos(ang));
            bank = w.type === 'FTR' ? 0.5 : 0.25;
            y = groundAt(tx, tz) + alt;
          }
          // a loose formation
          const off = (k - (planes - 1) / 2) * 0.05;
          x += Math.cos(yaw) * off;
          z -= Math.sin(yaw) * off;
          p.set(nearestCopy(x, camX), y, z);
          e.set(0, yaw + Math.PI, bank, 'YXZ');
          q.setFromEuler(e);
          sc.setScalar(PLANE_SCALE);
          m4.compose(p, q, sc);
          this.add(key, () => planeGeometry(TYPE_KEY[w.type], w.owner, n?.color ?? '#888', year, communist), m4);
        }
      }
    }
    for (const [k, mesh] of this.meshes) {
      const n = this.counts.get(k) ?? 0;
      mesh.count = n;
      mesh.visible = n > 0;
      if (n > 0) mesh.instanceMatrix.needsUpdate = true;
    }
    // the selected wing's mission: a dashed line from its airfield to the target
    const sel = this.wings.find((w) => w.id === this.selected);
    if (this.line) { this.group.remove(this.line); this.line.geometry.dispose(); this.line = null; }
    if (sel && sel.mission !== 'Idle') {
      const [bx0, by0] = this.seats(sel.base);
      let ax = sel.ax;
      if (ax - bx0 > MAP_W / 2) ax -= MAP_W;
      else if (bx0 - ax > MAP_W / 2) ax += MAP_W;
      const [bx, bz] = pxToWorld(bx0, by0);
      const [tx, tz] = pxToWorld(ax, sel.ay);
      const cx = nearestCopy(bx, camX), dx = cx - bx;
      const g = new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(cx, groundAt(bx, bz) + 0.02, bz), new THREE.Vector3(tx + dx, groundAt(tx, tz) + 0.02, tz)]);
      this.line = new THREE.Line(g, this.lineMat);
      this.line.computeLineDistances();
      this.line.renderOrder = 9;
      this.group.add(this.line);
    }
    // airfield markers
    const w0 = this.overlay.clientWidth || window.innerWidth, h0 = this.overlay.clientHeight || window.innerHeight;
    for (const [prov, el] of this.bases) {
      const [px, py] = this.seats(prov);
      let [x, z] = pxToWorld(px, py);
      x = nearestCopy(x, camX) - 0.12;
      const pr = this.r.project(new THREE.Vector3(x, groundAt(x, z) + 0.02, z + 0.08));
      const on = pr.visible && pr.x > -30 && pr.x < w0 + 30 && pr.y > -30 && pr.y < h0 + 30 && h < 90;
      el.style.display = on ? '' : 'none';
      if (on) el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -50%)`;
    }
  }
}
