// 3D miniatures for army stacks, troop convoys and battle effects, plus their HTML counters.
import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { GameState, Tag, Unit, UnitType } from '../game/types';
import type { MapRenderer } from './MapRenderer';
import { flagCanvas } from '../ui/flags';
import { LAND_UNITS } from '../data/units';

function part(geo: THREE.BufferGeometry, color: string, x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0) {
  const g = (geo.index ? geo.toNonIndexed() : geo).clone();
  g.rotateX(rx);
  g.rotateY(ry);
  g.rotateZ(rz);
  g.translate(x, y, z);
  const c = new THREE.Color(color);
  const n = g.getAttribute('position').count;
  const arr = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) {
    arr[i * 3] = c.r;
    arr[i * 3 + 1] = c.g;
    arr[i * 3 + 2] = c.b;
  }
  g.setAttribute('color', new THREE.BufferAttribute(arr, 3));
  if (g.getAttribute('uv')) g.deleteAttribute('uv');
  return g;
}

const box = (w: number, h: number, d: number) => new THREE.BoxGeometry(w, h, d);
const cyl = (r1: number, r2: number, h: number, s = 8) => new THREE.CylinderGeometry(r1, r2, h, s);
const sph = (r: number) => new THREE.SphereGeometry(r, 8, 6);

function soldier(x: number, z: number, uniform: string): THREE.BufferGeometry[] {
  return [
    part(box(0.018, 0.05, 0.016), '#3b3a33', x - 0.011, 0.025, z),
    part(box(0.018, 0.05, 0.016), '#3b3a33', x + 0.011, 0.025, z),
    part(box(0.05, 0.06, 0.03), uniform, x, 0.08, z),
    part(sph(0.018), '#d7ae88', x, 0.125, z),
    part(new THREE.SphereGeometry(0.022, 8, 4, 0, Math.PI * 2, 0, Math.PI / 2), '#4b4c3e', x, 0.13, z),
    part(box(0.008, 0.11, 0.008), '#3a2a1a', x + 0.03, 0.1, z - 0.012, 0.2, 0, -0.15),
  ];
}

function buildModels(): Record<UnitType | 'ship', THREE.BufferGeometry> {
  const uni = '#6b6a52';
  const inf = mergeGeometries([...soldier(-0.06, 0.02, uni), ...soldier(0.06, 0.02, uni), ...soldier(0, -0.05, uni)])!;
  const horse = '#6e4a2e';
  const cav = mergeGeometries([
    part(box(0.14, 0.055, 0.05), horse, 0, 0.1, 0),
    ...[-0.05, 0.05].flatMap((x) => [-0.018, 0.018].map((z) => part(box(0.014, 0.075, 0.014), horse, x, 0.04, z))),
    part(box(0.03, 0.07, 0.03), horse, 0.075, 0.15, 0, 0, 0, -0.5),
    part(box(0.05, 0.025, 0.025), horse, 0.1, 0.18, 0),
    part(box(0.035, 0.06, 0.03), uni, -0.01, 0.16, 0),
    part(sph(0.016), '#d7ae88', -0.01, 0.2, 0),
    part(new THREE.SphereGeometry(0.019, 8, 4, 0, Math.PI * 2, 0, Math.PI / 2), '#4b4c3e', -0.01, 0.205, 0),
    part(box(0.12, 0.006, 0.006), '#9a9a9a', 0.03, 0.2, 0.03, 0, 0, 0.4),
  ])!;
  const art = mergeGeometries([
    part(cyl(0.013, 0.016, 0.17, 8), '#3c3f38', 0.03, 0.085, 0, 0, 0, Math.PI / 2 - 0.35),
    part(box(0.06, 0.035, 0.05), '#4d5043', -0.01, 0.05, 0),
    part(cyl(0.042, 0.042, 0.012, 12), '#3a2c20', -0.01, 0.042, 0.035, Math.PI / 2),
    part(cyl(0.042, 0.042, 0.012, 12), '#3a2c20', -0.01, 0.042, -0.035, Math.PI / 2),
    part(box(0.1, 0.012, 0.018), '#4d5043', -0.07, 0.02, 0, 0, 0, 0.2),
    ...soldier(-0.1, 0.07, uni).map((g) => g.scale(0.8, 0.8, 0.8) && g),
  ])!;
  const hull = '#59604a';
  const tank = mergeGeometries([
    part(box(0.17, 0.04, 0.1), hull, 0, 0.045, 0),
    part(box(0.18, 0.035, 0.025), '#2e2f2a', 0, 0.025, 0.055),
    part(box(0.18, 0.035, 0.025), '#2e2f2a', 0, 0.025, -0.055),
    part(cyl(0.04, 0.045, 0.035, 10), hull, -0.01, 0.083, 0),
    part(cyl(0.008, 0.008, 0.12, 6), '#2e2f2a', 0.07, 0.085, 0, 0, 0, Math.PI / 2),
  ])!;
  const mot = mergeGeometries([
    part(box(0.05, 0.05, 0.07), '#56603f', 0.06, 0.05, 0),
    part(box(0.1, 0.035, 0.08), '#4a5236', -0.025, 0.05, 0),
    part(box(0.1, 0.03, 0.08), '#6e6b52', -0.025, 0.085, 0),
    ...[-0.05, 0.05].flatMap((x) => [-0.042, 0.042].map((z) => part(cyl(0.022, 0.022, 0.012, 10), '#222', x, 0.022, z, Math.PI / 2))),
  ])!;
  const ship = mergeGeometries([
    part(box(0.34, 0.05, 0.09), '#5e6468', 0, 0.03, 0),
    part(new THREE.ConeGeometry(0.045, 0.1, 4), '#5e6468', 0.21, 0.03, 0, 0, Math.PI / 4, -Math.PI / 2),
    part(box(0.12, 0.05, 0.06), '#7b8185', -0.02, 0.08, 0),
    part(cyl(0.015, 0.015, 0.07, 8), '#3b3f42', 0.02, 0.13, 0),
    part(cyl(0.015, 0.015, 0.07, 8), '#3b3f42', -0.05, 0.13, 0),
  ])!;
  for (const g of [inf, cav, art, tank, mot, ship]) g.computeVertexNormals();
  return { inf, cav, art, tank, mot, ship };
}

interface StackView {
  key: string;
  owner: Tag;
  prov: number;
  units: number[];
  type: UnitType | 'ship';
  obj: THREE.Group;
  model: THREE.Mesh;
  target: THREE.Vector3;
  pos: THREE.Vector3;
  badge: HTMLDivElement;
  selected: boolean;
  transit: boolean;
}

interface Effect {
  sprite: THREE.Sprite;
  life: number;
  max: number;
  grow: number;
  rise: number;
}

export interface UnitLayerCallbacks {
  onStackClick: (units: number[], owner: Tag, prov: number, ev: MouseEvent) => void;
  onStackContext: (prov: number, ev: MouseEvent) => void;
}

export class UnitLayer {
  group = new THREE.Group();
  private models = buildModels();
  private mat = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.75, metalness: 0.1 });
  private baseGeo = new THREE.CylinderGeometry(0.2, 0.22, 0.035, 24).translate(0, 0.0175, 0);
  private baseMats = new Map<string, THREE.MeshStandardMaterial>();
  private flagMats = new Map<string, THREE.MeshBasicMaterial>();
  private flagGeo = new THREE.PlaneGeometry(0.16, 0.1).translate(0.08, 0, 0);
  private poleGeo = new THREE.CylinderGeometry(0.005, 0.005, 0.32, 5).translate(0, 0.16, 0);
  private poleMat = new THREE.MeshStandardMaterial({ color: '#5a4630' });
  private ringGeo = new THREE.RingGeometry(0.24, 0.3, 32).rotateX(-Math.PI / 2);
  private ringMat = new THREE.MeshBasicMaterial({ color: '#ffd76a', transparent: true, opacity: 0.9, depthWrite: false });
  private stacks = new Map<string, StackView>();
  private unitPos = new Map<number, THREE.Vector3>();
  private effects: Effect[] = [];
  private flashTex: THREE.Texture;
  private smokeTex: THREE.Texture;
  private scale = 1;
  private visibleBadges = true;

  constructor(private r: MapRenderer, private overlay: HTMLDivElement, private cb: UnitLayerCallbacks) {
    r.scene.add(this.group);
    this.flashTex = radialTexture(['rgba(255,240,180,1)', 'rgba(255,150,40,0.8)', 'rgba(255,80,0,0)']);
    this.smokeTex = radialTexture(['rgba(90,85,80,0.8)', 'rgba(90,85,80,0.4)', 'rgba(90,85,80,0)']);
  }

  private baseMat(g: GameState, tag: Tag) {
    const color = g.nations[tag]?.color ?? '#888';
    let m = this.baseMats.get(tag + color);
    if (!m) this.baseMats.set(tag + color, (m = new THREE.MeshStandardMaterial({ color, roughness: 0.6, metalness: 0.1 })));
    return m;
  }

  private flagMat(g: GameState, tag: Tag) {
    const spec = g.nations[tag]?.flag ?? 'plain:#888';
    let m = this.flagMats.get(spec);
    if (!m) {
      const tex = new THREE.CanvasTexture(flagCanvas(spec, 64, 40));
      tex.colorSpace = THREE.SRGBColorSpace;
      this.flagMats.set(spec, (m = new THREE.MeshBasicMaterial({ map: tex, side: THREE.DoubleSide })));
    }
    return m;
  }

  sync(g: GameState, selected: Set<number>) {
    const groups = new Map<string, { owner: Tag; prov: number; units: Unit[]; transit?: Unit['transit'] }>();
    for (const u of Object.values(g.units)) {
      const key = u.transit ? `t|${u.owner}|${u.transit.from}|${u.transit.to}` : `${u.prov}|${u.owner}`;
      let e = groups.get(key);
      if (!e) groups.set(key, (e = { owner: u.owner, prov: u.transit ? u.transit.to : u.prov, units: [], transit: u.transit }));
      e.units.push(u);
    }
    // multiple nations in one province sit side by side
    const perProv = new Map<number, string[]>();
    for (const [key, e] of groups) {
      if (e.transit) continue;
      let l = perProv.get(e.prov);
      if (!l) perProv.set(e.prov, (l = []));
      l.push(key);
    }
    for (const l of perProv.values()) l.sort();

    for (const [key, e] of groups) {
      let target: THREE.Vector3;
      if (e.transit) {
        const a = g.provinces[e.transit.from], b = g.provinces[e.transit.to];
        const f = THREE.MathUtils.clamp(1 - (e.transit.turns - 0.5) / e.transit.total, 0.15, 0.85);
        let bx = b.x;
        if (Math.abs(bx - a.x) > 2048) bx += bx < a.x ? 4096 : -4096;
        target = this.r.worldOf(a.x + (bx - a.x) * f, a.y + (b.y - a.y) * f);
      } else {
        const p = g.provinces[e.prov];
        const list = perProv.get(e.prov)!;
        const k = list.indexOf(key);
        target = this.r.worldOf(p.px, p.py);
        if (list.length > 1) target.x += (k - (list.length - 1) / 2) * 0.5;
      }
      const type = e.transit ? 'ship' : dominantType(e.units);
      let s = this.stacks.get(key);
      if (!s) {
        const start = averagePos(e.units.map((u) => this.unitPos.get(u.id)).filter(Boolean) as THREE.Vector3[]) ?? target.clone();
        const obj = new THREE.Group();
        const base = new THREE.Mesh(this.baseGeo, this.baseMat(g, e.owner));
        base.castShadow = true;
        const model = new THREE.Mesh(this.models[type], this.mat);
        model.castShadow = true;
        model.position.y = type === 'ship' ? 0 : 0.035;
        const pole = new THREE.Mesh(this.poleGeo, this.poleMat);
        pole.position.set(-0.16, 0.02, -0.08);
        const flag = new THREE.Mesh(this.flagGeo, this.flagMat(g, e.owner));
        flag.position.set(-0.16, 0.28, -0.08);
        const ring = new THREE.Mesh(this.ringGeo, this.ringMat);
        ring.position.y = 0.01;
        ring.name = 'ring';
        ring.visible = false;
        if (type !== 'ship') obj.add(base);
        obj.add(model, pole, flag, ring);
        obj.position.copy(start);
        this.group.add(obj);
        const badge = document.createElement('div');
        badge.className = 'unit-badge';
        badge.addEventListener('mousedown', (ev) => ev.stopPropagation());
        badge.addEventListener('click', (ev) => {
          ev.stopPropagation();
          const st = this.stacks.get(key);
          if (st) this.cb.onStackClick(st.units, st.owner, st.prov, ev);
        });
        badge.addEventListener('contextmenu', (ev) => {
          ev.preventDefault();
          ev.stopPropagation();
          const st = this.stacks.get(key);
          if (st && !st.transit) this.cb.onStackContext(st.prov, ev);
        });
        this.overlay.appendChild(badge);
        s = { key, owner: e.owner, prov: e.prov, units: [], type, obj, model, target, pos: start.clone(), badge, selected: false, transit: !!e.transit };
        this.stacks.set(key, s);
      }
      if (s.type !== type) {
        s.model.geometry = this.models[type];
        s.type = type;
      }
      s.units = e.units.map((u) => u.id);
      s.target = target;
      s.prov = e.prov;
      s.selected = e.units.some((u) => selected.has(u.id));
      (s.obj.getObjectByName('ring') as THREE.Mesh).visible = s.selected;
      const avg = e.units.reduce((a, u) => a + u.str, 0) / e.units.length;
      const n = g.nations[e.owner];
      const moved = e.units.every((u) => u.moves <= 0);
      s.badge.className = `unit-badge${s.selected ? ' selected' : ''}${e.owner === g.player ? ' mine' : ''}${moved && e.owner === g.player ? ' spent' : ''}${e.units.some((u) => u.oos) ? ' oos' : ''}`;
      s.badge.style.setProperty('--nation', n?.color ?? '#888');
      s.badge.innerHTML = `<span class="ub-type">${e.transit ? '⚓' : LAND_UNITS[type as UnitType]?.short ?? ''}</span><span class="ub-count">${e.units.length}</span><span class="ub-bar"><i style="width:${Math.round(avg)}%;background:${avg > 66 ? '#7fd36b' : avg > 33 ? '#e6c14a' : '#e0553b'}"></i></span>`;
      s.badge.title = `${n?.name ?? e.owner}: ${e.units.length} division${e.units.length > 1 ? 's' : ''}, ${Math.round(avg)}% strength${e.transit ? ' (at sea)' : ''}`;
    }
    for (const [key, s] of this.stacks) {
      if (groups.has(key)) continue;
      this.group.remove(s.obj);
      s.badge.remove();
      this.stacks.delete(key);
    }
    // remember where every unit currently is, for movement animation
    for (const s of this.stacks.values()) for (const id of s.units) this.unitPos.set(id, s.pos);
  }

  battle(pos: THREE.Vector3, won: boolean) {
    const flash = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.flashTex, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
    flash.position.copy(pos).setY(0.25);
    this.group.add(flash);
    this.effects.push({ sprite: flash, life: 0, max: 0.7, grow: 1.4, rise: 0.1 });
    for (let i = 0; i < 4; i++) {
      const sm = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.smokeTex, transparent: true, depthWrite: false }));
      sm.position.copy(pos).add(new THREE.Vector3((Math.random() - 0.5) * 0.4, 0.15, (Math.random() - 0.5) * 0.4));
      this.group.add(sm);
      this.effects.push({ sprite: sm, life: -i * 0.12, max: 2.2, grow: 0.8, rise: 0.25 });
    }
    void won;
  }

  frame(dt: number, cameraHeight: number) {
    const k = 1 - Math.exp(-dt * 5);
    this.scale = THREE.MathUtils.clamp(cameraHeight / 40, 1, 4);
    const showBadges = cameraHeight < 200;
    if (showBadges !== this.visibleBadges) {
      this.overlay.classList.toggle('hide-badges', !showBadges);
      this.visibleBadges = showBadges;
    }
    for (const s of this.stacks.values()) {
      s.pos.lerp(s.target, k);
      s.obj.position.copy(s.pos);
      s.obj.scale.setScalar(this.scale * (s.transit ? 1.2 : 1));
      if (s.transit) s.obj.position.y = 0.01 + Math.sin(performance.now() / 500 + s.pos.x) * 0.01;
      if (!showBadges) continue;
      const p = this.r.project(s.pos.clone().setY(0.42 * this.scale));
      if (!p.visible) {
        s.badge.style.display = 'none';
        continue;
      }
      s.badge.style.display = '';
      s.badge.style.transform = `translate(${Math.round(p.x)}px, ${Math.round(p.y)}px) translate(-50%, -100%)`;
    }
    for (const e of [...this.effects]) {
      e.life += dt;
      const t = e.life / e.max;
      if (t >= 1) {
        this.group.remove(e.sprite);
        e.sprite.material.dispose();
        this.effects.splice(this.effects.indexOf(e), 1);
        continue;
      }
      if (t < 0) {
        e.sprite.visible = false;
        continue;
      }
      e.sprite.visible = true;
      const s = (0.2 + t * e.grow) * this.scale;
      e.sprite.scale.set(s, s, s);
      e.sprite.position.y += e.rise * dt * this.scale;
      e.sprite.material.opacity = 1 - t;
    }
  }

  stackAt(prov: number, owner: Tag) {
    return this.stacks.get(`${prov}|${owner}`);
  }
}

function dominantType(units: Unit[]): UnitType {
  const count: Record<string, number> = {};
  for (const u of units) count[u.type] = (count[u.type] ?? 0) + (u.type === 'tank' ? 1.5 : 1);
  let best: UnitType = 'inf';
  for (const t of Object.keys(count) as UnitType[]) if (count[t] > (count[best] ?? 0)) best = t;
  return best;
}

function averagePos(ps: THREE.Vector3[]) {
  if (!ps.length) return null;
  const v = new THREE.Vector3();
  for (const p of ps) v.add(p);
  return v.multiplyScalar(1 / ps.length);
}

function radialTexture(stops: string[]) {
  const cv = document.createElement('canvas');
  cv.width = cv.height = 64;
  const ctx = cv.getContext('2d')!;
  const grd = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
  stops.forEach((s, i) => grd.addColorStop(i / (stops.length - 1), s));
  ctx.fillStyle = grd;
  ctx.fillRect(0, 0, 64, 64);
  const t = new THREE.CanvasTexture(cv);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}
