// Fleets at sea and in harbour: each drawn as a short line of its ships (the heaviest classes first) in its nation's
// livery, at a fixed physical size, steaming smoothly along the engine's sea lanes between daily updates; a
// clickable ensign-and-hull icon on screen; the area of its mission (patrol, blockade…) as a ring on the water.
import * as THREE from 'three';
import type { FleetView, View } from '../types';
import type { MapRenderer } from './MapRenderer';
import { MAP_W, nearestCopy, pxToWorld } from '../map/world';
import { shipGeometry } from './craft';
import { flagURL } from '../ui/flags';

/** World units per model metre for ships (a battleship's 26 m model is ~0.13 world units, about 13 km: exaggerated so it reads). */
export const SHIP_SCALE = 0.005;

const CLASS_ORDER: [number, string][] = [[3, 'cv'], [0, 'bb'], [1, 'cr'], [2, 'sub']];

interface Anim {
  x0: number; y0: number; x1: number; y1: number;
  t0: number; t1: number;
  dx: number; dy: number;
  x: number; y: number;
  /** Under way on a known course: the rounded course, and the fraction of it steamed at t0 and at t1. */
  path?: Course; key?: string; f0: number; f1: number;
  /** The heading drawn (radians), turning towards the course rather than snapping. */
  yaw: number;
}

/** A course as a polyline of map pixels with its cumulative length (km), corners rounded off. */
interface Course { pts: number[]; cum: number[]; }

const DEG = Math.PI / 180;
function segKm(x0: number, y0: number, x1: number, y1: number) {
  const la0 = latOfPx(y0) * DEG, la1 = latOfPx(y1) * DEG;
  const dLon = ((x1 - x0) / MAP_W) * 2 * Math.PI;
  const a = Math.sin((la1 - la0) / 2) ** 2 + Math.cos(la0) * Math.cos(la1) * Math.sin(dLon / 2) ** 2;
  return 12742 * Math.asin(Math.min(1, Math.sqrt(a)));
}

/**
 * Round the engine's course (straight runs between water cells) into a smooth track: each corner is replaced by a
 * short quadratic curve that starts at most ~6 px (or a quarter of the leg) before the turn, so the ship swings round
 * instead of pivoting, while staying hard against the course the engine proved to be open water.
 */
function makeCourse(r: number[]): Course {
  const n = r.length / 2;
  const pts: number[] = [];
  if (n < 3) pts.push(...r);
  else {
    pts.push(r[0], r[1]);
    for (let i = 1; i < n - 1; i++) {
      const px = r[i * 2 - 2], py = r[i * 2 - 1], cx = r[i * 2], cy = r[i * 2 + 1], nx = r[i * 2 + 2], ny = r[i * 2 + 3];
      const l0 = Math.hypot(cx - px, cy - py), l1 = Math.hypot(nx - cx, ny - cy);
      const c0 = Math.min(6, l0 * 0.25), c1 = Math.min(6, l1 * 0.25);
      if (l0 < 1e-3 || l1 < 1e-3) { pts.push(cx, cy); continue; }
      const ax = cx - ((cx - px) / l0) * c0, ay = cy - ((cy - py) / l0) * c0;
      const bx = cx + ((nx - cx) / l1) * c1, by = cy + ((ny - cy) / l1) * c1;
      for (let k = 0; k <= 4; k++) {
        const t = k / 4, u = 1 - t;
        pts.push(u * u * ax + 2 * u * t * cx + t * t * bx, u * u * ay + 2 * u * t * cy + t * t * by);
      }
    }
    pts.push(r[n * 2 - 2], r[n * 2 - 1]);
  }
  const cum = [0];
  for (let i = 2; i + 1 < pts.length; i += 2) cum.push(cum[cum.length - 1] + segKm(pts[i - 2], pts[i - 1], pts[i], pts[i + 1]));
  return { pts, cum };
}

/** The point and direction a fraction of the way along a course. */
function along(c: Course, frac: number): [number, number, number, number] {
  const total = c.cum[c.cum.length - 1];
  const d = Math.max(0, Math.min(1, frac)) * total;
  let i = 1;
  while (i < c.cum.length - 1 && c.cum[i] < d) i++;
  const s0 = c.cum[i - 1], s1 = c.cum[i] ?? s0;
  const f = s1 > s0 ? (d - s0) / (s1 - s0) : 1;
  const x0 = c.pts[i * 2 - 2], y0 = c.pts[i * 2 - 1], x1 = c.pts[i * 2] ?? x0, y1 = c.pts[i * 2 + 1] ?? y0;
  const l = Math.hypot(x1 - x0, y1 - y0) || 1;
  return [x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, (x1 - x0) / l, (y1 - y0) / l];
}

export interface FleetCallbacks {
  onClick: (id: number, ev: MouseEvent) => void;
  onContext: (id: number, ev: MouseEvent) => void;
}

class InstancePool {
  private meshes = new Map<string, THREE.InstancedMesh>();
  private counts = new Map<string, number>();
  constructor(private group: THREE.Group, private material: THREE.Material) {}
  begin() { for (const k of this.counts.keys()) this.counts.set(k, 0); }
  add(key: string, geo: () => THREE.BufferGeometry | null, m: THREE.Matrix4) {
    let mesh = this.meshes.get(key);
    const n = this.counts.get(key) ?? 0;
    if (!mesh || n >= mesh.instanceMatrix.count) {
      const g = mesh?.geometry ?? geo();
      if (!g) return;
      const next = new THREE.InstancedMesh(g, this.material, Math.max(16, (mesh?.instanceMatrix.count ?? 8) * 2));
      next.frustumCulled = false;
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
  end() {
    for (const [k, mesh] of this.meshes) {
      const n = this.counts.get(k) ?? 0;
      mesh.count = n;
      mesh.visible = n > 0;
      if (n > 0) mesh.instanceMatrix.needsUpdate = true;
    }
  }
}

export class FleetLayer {
  group = new THREE.Group();
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.6, metalness: 0.15 });
  private pool: InstancePool;
  private fleets: FleetView[] = [];
  private anims = new Map<number, Anim>();
  private icons = new Map<number, HTMLDivElement>();
  private ringGeo = new THREE.RingGeometry(0.97, 1, 72).rotateX(-Math.PI / 2);
  private ringMat = new THREE.MeshBasicMaterial({ color: '#8fc4ff', transparent: true, opacity: 0.55, depthWrite: false });
  private rings: THREE.Mesh[] = [];
  private wakeGeo = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2);
  private wakeMat: THREE.MeshBasicMaterial;
  private wakes: THREE.InstancedMesh;
  private view: View | null = null;
  selected = 0;

  constructor(private r: MapRenderer, private overlay: HTMLDivElement, private cb: FleetCallbacks) {
    r.scene.add(this.group);
    this.pool = new InstancePool(this.group, this.material);
    const cv = document.createElement('canvas');
    cv.width = 16; cv.height = 64;
    const ctx = cv.getContext('2d')!;
    const grd = ctx.createLinearGradient(0, 0, 0, 64);
    grd.addColorStop(0, 'rgba(255,255,255,0.75)');
    grd.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = grd;
    ctx.beginPath(); ctx.moveTo(8, 0); ctx.lineTo(16, 64); ctx.lineTo(0, 64); ctx.closePath(); ctx.fill();
    const tex = new THREE.CanvasTexture(cv);
    this.wakeMat = new THREE.MeshBasicMaterial({ map: tex, transparent: true, depthWrite: false });
    this.wakes = new THREE.InstancedMesh(this.wakeGeo, this.wakeMat, 256);
    this.wakes.frustumCulled = false;
    this.wakes.renderOrder = 3;
    this.group.add(this.wakes);
  }

  sync(v: View, ms: number) {
    this.view = v;
    this.fleets = v.fleets ?? [];
    const now = performance.now();
    const keep = new Set<number>();
    for (const f of this.fleets) {
      keep.add(f.id);
      let a = this.anims.get(f.id);
      const key = f.route && f.km > 0 ? `${f.route.length}:${f.route[0]}:${f.route[1]}:${f.route[f.route.length - 2]}:${f.route[f.route.length - 1]}` : undefined;
      if (!a) {
        a = { x0: f.x, y0: f.y, x1: f.x, y1: f.y, t0: now, t1: now, dx: 0, dy: -1, x: f.x, y: f.y, f0: 0, f1: 0, yaw: Math.PI };
        this.anims.set(f.id, a);
      }
      if (key) {
        // steam along the course itself, from where the ship is drawn to where the engine now has it
        const frac = Math.min(1, f.done / f.km);
        if (a.key !== key) {
          a.path = makeCourse(f.route!);
          a.key = key;
          a.f0 = frac;
        } else a.f0 = a.t1 > a.t0 ? a.f0 + (a.f1 - a.f0) * Math.min(1, (now - a.t0) / (a.t1 - a.t0)) : a.f1;
        a.f1 = frac;
        a.t0 = now; a.t1 = now + Math.max(150, ms);
      } else if (a.path) {
        // arrived (or the course was withdrawn): settle from where it is drawn
        a.path = undefined; a.key = undefined;
        a.x0 = a.x; a.y0 = a.y; a.x1 = f.x; a.y1 = f.y; a.t0 = now; a.t1 = now + Math.max(150, ms);
      } else {
        let tx = f.x;
        if (tx - a.x > MAP_W / 2) tx -= MAP_W;
        else if (a.x - tx > MAP_W / 2) tx += MAP_W;
        a.x0 = a.x; a.y0 = a.y; a.x1 = tx; a.y1 = f.y; a.t0 = now; a.t1 = now + Math.max(150, ms);
        const dl = Math.hypot(tx - a.x, f.y - a.y);
        if (dl > 0.3) { a.dx = (tx - a.x) / dl; a.dy = (f.y - a.y) / dl; }
      }
      let el = this.icons.get(f.id);
      if (!el) {
        el = document.createElement('div');
        el.className = 'fleet-icon';
        el.addEventListener('pointerdown', (e) => e.stopPropagation());
        el.addEventListener('click', (e) => { e.stopPropagation(); this.cb.onClick(f.id, e); });
        el.addEventListener('contextmenu', (e) => { e.preventDefault(); e.stopPropagation(); this.cb.onContext(f.id, e); });
        this.overlay.appendChild(el);
        this.icons.set(f.id, el);
      }
      const n = v.nations[f.owner];
      const ships = f.ships[0] + f.ships[1] + f.ships[2] + f.ships[3];
      const mine = f.owner === v.player;
      const enemy = !!v.player && v.wars.some((w) => (w.attackers.includes(v.player!) && w.defenders.includes(f.owner)) || (w.defenders.includes(v.player!) && w.attackers.includes(f.owner)));
      const html = `<img src="${flagURL(n?.flag ?? '', 30, 20)}" alt=""><svg viewBox="0 0 24 12"><path d="M1 7h22l-3 4H4z" fill="currentColor"/><path d="M7 7V4h9v3M11 4V1" stroke="currentColor" stroke-width="1.4" fill="none"/></svg><b>${ships}</b>${f.mission !== 'Port' ? `<i class="fm">${MISSION_SHORT[f.mission] ?? ''}</i>` : ''}`;
      if (el.dataset.html !== html) { el.innerHTML = html; el.dataset.html = html; }
      el.className = `fleet-icon ${mine ? 'mine' : enemy ? 'enemy' : 'other'}${this.selected === f.id ? ' selected' : ''}${f.returning ? ' returning' : ''}`;
      el.style.setProperty('--nation', n?.color ?? '#888');
      el.dataset.tip = `${f.name} (${n?.name ?? f.owner})\n${shipList(f)}\nCondition ${f.str}% · readiness ${f.org}%\n${MISSION_NAME[f.mission]}${f.returning ? ' — returning to refit' : ''}${mine ? '\nClick to select · right-click for orders' : ''}`;
    }
    for (const [id, el] of this.icons) if (!keep.has(id)) { el.remove(); this.icons.delete(id); this.anims.delete(id); }
  }

  setSelected(id: number) {
    this.selected = id;
    for (const [fid, el] of this.icons) el.classList.toggle('selected', fid === id);
  }

  animating() {
    const now = performance.now();
    for (const a of this.anims.values()) if (now < a.t1) return true;
    return false;
  }

  frame(_dt: number, h: number) {
    const now = performance.now();
    const camX = this.r.rig.target.x;
    const w = this.overlay.clientWidth || window.innerWidth, hh = this.overlay.clientHeight || window.innerHeight;
    // the models only while they are big enough to see (a fixed physical size shrinks away from afar)
    const pxw = this.r.pxWorld();
    const shipPx = (26 * SHIP_SCALE) / pxw;
    const showModels = shipPx > 5;
    this.pool.begin();
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), p = new THREE.Vector3(), up = new THREE.Vector3(0, 1, 0);
    let wakeN = 0, ringN = 0;
    for (const f of this.fleets) {
      const a = this.anims.get(f.id);
      const el = this.icons.get(f.id);
      if (!a || !el) continue;
      const t = a.t1 > a.t0 ? Math.min(1, (now - a.t0) / (a.t1 - a.t0)) : 1;
      if (a.path) {
        const [px, py, tx, ty] = along(a.path, a.f0 + (a.f1 - a.f0) * t);
        a.x = px; a.y = py;
        if (tx || ty) { a.dx = tx; a.dy = ty; }
      } else {
        a.x = a.x0 + (a.x1 - a.x0) * t;
        a.y = a.y0 + (a.y1 - a.y0) * t;
      }
      let [x, z] = pxToWorld(a.x, a.y);
      x = nearestCopy(x, camX);
      const moving = t < 1 || (f.route != null && f.done < f.km);
      // the helm answers smoothly: turn towards the course, never flip in a frame
      const want = Math.atan2(a.dx, a.dy);
      let turn = want - a.yaw;
      while (turn > Math.PI) turn -= 2 * Math.PI;
      while (turn < -Math.PI) turn += 2 * Math.PI;
      a.yaw += turn * Math.min(1, _dt * 4);
      const yaw = a.yaw;
      if (showModels) {
        // up to five hulls in line ahead, the heaviest leading
        const hulls: string[] = [];
        for (const [idx, cls] of CLASS_ORDER) for (let k = 0; k < Math.min(2, f.ships[idx]) && hulls.length < 5; k++) hulls.push(cls);
        const n = this.view?.nations[f.owner];
        hulls.forEach((cls, i) => {
          // under way: line ahead behind the leader; at anchor: moored side by side
          let sx: number, sz: number;
          if (moving) {
            const back = i * 28 * SHIP_SCALE, side = (i % 2 ? 1 : -1) * (i ? 7 : 0) * SHIP_SCALE;
            sx = x - a.dx * back + a.dy * side;
            sz = z - a.dy * back - a.dx * side;
          } else {
            const col = i % 3, row = Math.floor(i / 3);
            sx = x + (col - 1) * 9 * SHIP_SCALE;
            sz = z + (row - 0.5) * 30 * SHIP_SCALE;
          }
          p.set(sx, 0.002, sz);
          q.setFromAxisAngle(up, yaw + Math.PI);
          sc.setScalar(SHIP_SCALE);
          m4.compose(p, q, sc);
          this.pool.add(`${cls}:${f.owner}`, () => shipGeometry(cls, f.owner, n?.color ?? '#888'), m4);
          if (moving && wakeN < 256) {
            p.set(sx - Math.sin(yaw) * 0.06, 0.001, sz - Math.cos(yaw) * 0.06);
            q.setFromAxisAngle(up, yaw);
            sc.set(0.05, 1, 0.14);
            m4.compose(p, q, sc);
            this.wakes.setMatrixAt(wakeN++, m4);
          }
        });
      }
      // the mission area of the selected fleet (and of our fleets on station, faintly)
      const mine = f.owner === this.view?.player;
      if ((this.selected === f.id || (mine && f.mission !== 'Port')) && f.mission !== 'Port') {
        let ring = this.rings[ringN];
        if (!ring) { ring = new THREE.Mesh(this.ringGeo, this.ringMat); ring.renderOrder = 5; this.group.add(ring); this.rings.push(ring); }
        const [cx, cz] = pxToWorld(f.tx, f.ty);
        ring.position.set(nearestCopy(cx, camX), 0.004, cz);
        // km to world units at that latitude (Miller: ~9.78 km a pixel at the equator, less towards the poles)
        const lat = latOfPx(f.ty);
        const kmPerPx = 9.784 * Math.cos((lat * Math.PI) / 180);
        const rw = (f.radius / Math.max(1, kmPerPx)) * 0.1;
        ring.scale.set(rw, 1, rw);
        (ring.material as THREE.MeshBasicMaterial).opacity = this.selected === f.id ? 0.7 : 0.25;
        ring.visible = true;
        ringN++;
      }
      // the icon: a steady size on screen, above the ships
      const pr = this.r.project(p.set(x, 0.05, z));
      const on = pr.visible && pr.x > -40 && pr.x < w + 40 && pr.y > -30 && pr.y < hh + 30;
      el.style.display = on ? '' : 'none';
      if (on) el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y - (showModels ? Math.min(40, shipPx * 1.2) : 0))}px) translate(-50%, -100%)`;
      el.classList.toggle('far', h > 70);
    }
    for (let i = ringN; i < this.rings.length; i++) this.rings[i].visible = false;
    this.wakes.count = wakeN;
    this.wakes.instanceMatrix.needsUpdate = true;
    this.pool.end();
  }

  /** Where a fleet is drawn now (map px). */
  position(id: number): [number, number] | null {
    const a = this.anims.get(id);
    return a ? [((a.x % MAP_W) + MAP_W) % MAP_W, a.y] : null;
  }
}

export const MISSION_NAME: Record<string, string> = {
  Port: 'In harbour', Patrol: 'Patrolling', Intercept: 'Hunting enemy squadrons', Escort: 'Escorting convoys', Raid: 'Raiding enemy shipping',
  Bombard: 'Bombarding the coast', Blockade: 'Blockading',
};
const MISSION_SHORT: Record<string, string> = { Patrol: 'P', Intercept: 'H', Escort: 'E', Raid: 'R', Bombard: 'B', Blockade: 'BL' };

export function shipList(f: FleetView) {
  const names = ['battleship', 'cruiser', 'submarine', 'carrier'];
  return f.ships.map((n, i) => (n ? `${n} ${names[i]}${n === 1 ? '' : 's'}` : '')).filter(Boolean).join(', ') || 'no ships';
}

/** Latitude of a map row (Miller projection, 80°N to 58°S). */
export function latOfPx(py: number) {
  const yTop = 1.25 * Math.log(Math.tan(Math.PI / 4 + 0.4 * (80 * Math.PI) / 180));
  const my = yTop - py / (MAP_W / (2 * Math.PI));
  return ((Math.atan(Math.exp(my / 1.25)) - Math.PI / 4) / 0.4) * (180 / Math.PI);
}
