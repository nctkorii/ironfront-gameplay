// Armies on the map. Every division moves along the actual roads and railways between the engine's daily updates
// (smoothly, never hopping from province to province), by train on the railways, by lorry on the roads, on foot or on
// horseback, and by troopship along the sea lanes. Each corps is one period figure (its heaviest arm) at a fixed
// physical size — it does not swell as the camera rises; from afar the counters carry the army — dug-in corps sit in
// trench works, battles flash and smoke, and a counter carries the corps' designation, its commander's portrait, a
// NATO symbol for its arm, strength, cohesion and what it is doing. Counters that crowd together when zoomed out
// merge into one. Troops out of sight leave faded counters where they were last seen, or estimates from our agents.
import * as THREE from 'three';
import type { BattleView, Tag, UnitView, View } from '../types';
import type { MapRenderer } from './MapRenderer';
import type { MapData } from '../map/world';
import { MAP_W, nearestCopy, pxToWorld } from '../map/world';
import { groundAt } from './ground';
import { geometry } from './models';
import { flagCanvas } from '../ui/flags';
import { along, route, seat, type Route } from './routes';
import { natoSvg } from '../ui/nato';
import { procGeometry } from './vehicles';
import { portraitUrl } from '../ui/portrait';

/** A division's figure height in world units: fixed, whatever the zoom (about 8 km: exaggerated so it reads close up). */
export const FIGURE = 0.075;

/** The 3D pilot's stand belongs to a Chinese army of the period (render/stands.ts): everyone else keeps the figures. */
export const CHINESE = new Set(['CHI', 'KMT', 'CCP', 'ANH', 'ZHI', 'FNG', 'SHX', 'GXI', 'YUN', 'SZC', 'MAC', 'RNG']);

/** A sea lane from the engine as a route (unwrapped map px). */
const seaRoutes = new Map<string, Route>();
function seaRouteOf(t: { route: number[] | null; x: number; y: number }): Route {
  const pts = t.route && t.route.length >= 4 ? t.route : [t.x, t.y, t.x, t.y];
  const key = pts.length + ':' + pts[0] + ':' + pts[1] + ':' + pts[pts.length - 2] + ':' + pts[pts.length - 1];
  let r = seaRoutes.get(key);
  if (r) return r;
  const n = pts.length / 2;
  const P = new Float32Array(pts.length), C = new Float32Array(n);
  let len = 0;
  for (let i = 0; i < n; i++) {
    P[i * 2] = pts[i * 2];
    P[i * 2 + 1] = pts[i * 2 + 1];
    if (i) len += Math.hypot(P[i * 2] - P[i * 2 - 2], P[i * 2 + 1] - P[i * 2 - 1]);
    C[i] = len;
  }
  r = { pts: P, cum: C, len: Math.max(len, 1e-3) };
  if (seaRoutes.size > 400) seaRoutes.clear();
  seaRoutes.set(key, r);
  return r;
}

export const TYPE_CODE: Record<string, string> = { inf: 'INF', cav: 'CAV', art: 'ART', tank: 'ARM', mot: 'MOT' };

type Kind = 'inf' | 'cav' | 'art' | 'tank' | 'mot';

type Seg =
  | { kind: 'route'; r: Route; t0: number; t1: number; len: number }
  | { kind: 'line'; x0: number; y0: number; x1: number; y1: number; len: number };

interface Anim {
  id: number;
  segs: Seg[];
  len: number;
  x: number;
  y: number;
  dx: number;
  dy: number;
  /** Last engine state, to chain the next day's movement onto. */
  prov: number;
  next: number;
  prog: number;
  tFrom: number;
  tTo: number;
  seen: boolean;
}

interface Stack {
  key: string;
  owner: Tag;
  prov: number;
  units: UnitView[];
  lead: number;
  dominant: Kind;
  moving: boolean;
  mode: string;
  transit: boolean;
  entrenched: number;
  battle: number;
  stance: string;
  slot: number;
  /** Standing at (or marching across country to) a spot in the field rather than by its town. */
  field?: boolean;
  slots: number;
  badge: HTMLDivElement;
  html: string;
  selected: boolean;
  /** screen position this frame (for decluttering) */
  sx: number;
  sy: number;
  shown: boolean;
  wx: number;
  wz: number;
  merged: string[];
  formation: number;
  ghost: boolean;
}

export interface UnitLayerCallbacks {
  onStackClick: (units: number[], owner: Tag, prov: number, ev: MouseEvent, formation: number) => void;
  onStackContext: (prov: number, ev: MouseEvent, formation: number, owner: Tag) => void;
  onBattleClick: (battle: BattleView) => void;
  onClusterClick: (x: number, z: number) => void;
  /** A counter standing for several formations (merged where they would overlap): choose among them. */
  onStackChoose?: (stacks: { units: number[]; owner: Tag; prov: number; formation: number; name: string }[], ev: MouseEvent, x: number, z: number) => void;
}

/** How a figure moves while its division marches: on foot (a stride), on horseback (a gait), or not at all. */
export type Gait = '' | 'foot' | 'horse';

/**
 * The walk, done on the GPU so a hundred marching divisions cost nothing on the CPU: each leg of a soldier model
 * (hips at 0.92 m, feet at ±0.1 m, facing +z) swings about its hip between the baked marching pose and its mirror
 * image, the free (left) arm swings against the left leg, and a horse's body rocks with its gait. Each figure's phase
 * comes from where it stands, so neighbouring divisions are not in lockstep.
 */
function gaitShader(gait: Gait, time: { value: number }) {
  return (s: any) => {
    s.uniforms.uWalkTime = time;
    s.vertexShader = s.vertexShader
      .replace('#include <common>', '#include <common>\nuniform float uWalkTime;')
      .replace(
        '#include <begin_vertex>',
        gait === 'foot'
          ? `#include <begin_vertex>
  {
    float ph = uWalkTime * 9.0 + instanceMatrix[3].x * 37.0 + instanceMatrix[3].z * 53.0;
    float k = 0.5 - 0.5 * cos(ph);            // 0 → the baked stride, 1 → its mirror
    if (transformed.y < 0.95 && abs(transformed.x) < 0.24) {
      float a = (transformed.x > 0.0 ? -0.8 : 0.8) * k;   // the right leg swings back as the left comes through
      float dy = transformed.y - 0.92, dz = transformed.z;
      transformed.z = dz * cos(a) - dy * sin(a);
      transformed.y = 0.92 + dy * cos(a) + dz * sin(a);
    } else if (transformed.x < -0.17 && transformed.y > 0.7 && transformed.y < 1.46) {
      float a = -0.35 * (k - 0.5);
      float dy = transformed.y - 1.42, dz = transformed.z;
      transformed.z = dz * cos(a) - dy * sin(a);
      transformed.y = 1.42 + dy * cos(a) + dz * sin(a);
    }
  }`
          : `#include <begin_vertex>
  {
    float ph = uWalkTime * 7.0 + instanceMatrix[3].x * 37.0 + instanceMatrix[3].z * 53.0;
    float a = 0.06 * sin(ph);                   // the horse pitches with its stride
    float dy = transformed.y - 1.0, dz = transformed.z;
    transformed.z = dz * cos(a) - dy * sin(a);
    transformed.y = 1.0 + dy * cos(a) + dz * sin(a) + 0.03 * abs(sin(ph));
  }`,
      );
  };
}

/** Instanced drawing of many models: one InstancedMesh per model key (and gait), refilled each frame. */
class Pool {
  private meshes = new Map<string, THREE.InstancedMesh>();
  private counts = new Map<string, number>();
  constructor(private group: THREE.Group, private material: THREE.Material, private gaits: Record<string, THREE.Material> = {}) {}

  begin() {
    for (const k of this.counts.keys()) this.counts.set(k, 0);
  }

  add(model: string, m: THREE.Matrix4, gait: Gait = '') {
    const key = gait ? `${model}|${gait}` : model;
    let mesh = this.meshes.get(key);
    const n = this.counts.get(key) ?? 0;
    if (!mesh || n >= mesh.instanceMatrix.count) {
      const geo = model.startsWith('proc:') ? procGeometry(model) : geometry(model);
      if (!geo) return;
      const cap = Math.max(32, (mesh?.instanceMatrix.count ?? 16) * 2);
      const next = new THREE.InstancedMesh(geo, (gait && this.gaits[gait]) || this.material, cap);
      next.frustumCulled = false;
      if (mesh) {
        const t = new THREE.Matrix4();
        for (let i = 0; i < n; i++) {
          mesh.getMatrixAt(i, t);
          next.setMatrixAt(i, t);
        }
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
      if (n > 0) mesh.instanceMatrix.needsUpdate = true;
    }
  }
}

const flagUrls = new Map<string, string>();
function flagUrl(tag: Tag, spec: string) {
  let u = flagUrls.get(tag);
  if (!u) flagUrls.set(tag, (u = flagCanvas(spec, 30, 20).toDataURL()));
  return u;
}

const STATE_TEXT: Record<string, string> = {
  Idle: 'Standing ready', Moving: 'On the move', Embarking: 'Embarking', Embarked: 'At sea', Disembarking: 'Landing', Garrisoned: 'In garrison',
  Entrenched: 'Dug in', Encamped: 'In camp', InCombat: 'In battle', Retreating: 'Falling back', Reorganizing: 'Getting under way',
};

const STANCE_ICON: Record<string, string> = {
  March: '<svg viewBox="0 0 12 12"><path d="M2 3l4 3-4 3M6 3l4 3-4 3" fill="none" stroke="currentColor" stroke-width="1.6"/></svg>',
  Entrench: '<svg viewBox="0 0 12 12"><path d="M1 8h10M2 8c1-3 7-3 8 0" fill="none" stroke="currentColor" stroke-width="1.4"/><path d="M4 6l-1-4M8 6l1-4" stroke="currentColor" stroke-width="1"/></svg>',
  Battle: '<svg viewBox="0 0 12 12"><path d="M2 2l8 8M10 2l-8 8" stroke="currentColor" stroke-width="1.8"/></svg>',
  Rail: '<svg viewBox="0 0 12 12"><rect x="2" y="2" width="8" height="6" rx="1.5" fill="none" stroke="currentColor" stroke-width="1.3"/><path d="M3 10l1.5-2M9 10l-1.5-2" stroke="currentColor" stroke-width="1.2"/></svg>',
  Sea: '<svg viewBox="0 0 12 12"><path d="M6 1v8M3 4h6M2 7c1 3 7 3 8 0" fill="none" stroke="currentColor" stroke-width="1.3"/></svg>',
  Encamp: '<svg viewBox="0 0 12 12"><path d="M1 10L6 2l5 8zM6 2v8M4 10l2-3 2 3" fill="none" stroke="currentColor" stroke-width="1.2"/></svg>',
  ForcedMarch: '<svg viewBox="0 0 12 12"><path d="M1 3l3 3-3 3M5 3l3 3-3 3M9 3l2 3-2 3" fill="none" stroke="currentColor" stroke-width="1.5"/></svg>',
  Recon: '<svg viewBox="0 0 12 12"><circle cx="3.5" cy="7.5" r="2.3" fill="none" stroke="currentColor" stroke-width="1.2"/><circle cx="8.5" cy="7.5" r="2.3" fill="none" stroke="currentColor" stroke-width="1.2"/><path d="M4.5 5.2l.7-3h1.6l.7 3" fill="none" stroke="currentColor" stroke-width="1.1"/></svg>',
  Reserve: '<svg viewBox="0 0 12 12"><path d="M6 1l4.5 1.8v3C10.5 8.7 8.3 10.5 6 11 3.7 10.5 1.5 8.7 1.5 5.8v-3z" fill="none" stroke="currentColor" stroke-width="1.2"/><path d="M6 3.5v5M3.8 6h4.4" stroke="currentColor" stroke-width="1.1"/></svg>',
  Redeploy: '<svg viewBox="0 0 12 12"><rect x="2" y="2" width="8" height="6" rx="1.5" fill="none" stroke="currentColor" stroke-width="1.3"/><path d="M3 10l1.5-2M9 10l-1.5-2M4 5h4" stroke="currentColor" stroke-width="1.2"/></svg>',
};

export class UnitLayer {
  group = new THREE.Group();
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.78, metalness: 0.05 });
  private pool: Pool;
  private anims = new Map<number, Anim>();
  private stacks = new Map<string, Stack>();
  private models: Record<Tag, string[]> = {};
  private ringGeo = new THREE.RingGeometry(0.86, 1, 40).rotateX(-Math.PI / 2);
  private ringMat = new THREE.MeshBasicMaterial({ color: '#ffd76a', transparent: true, opacity: 0.85, depthWrite: false });
  private rings: THREE.Mesh[] = [];
  private shadowGeo = new THREE.CircleGeometry(1, 20).rotateX(-Math.PI / 2);
  private shadowMat = new THREE.MeshBasicMaterial({ color: '#000', transparent: true, opacity: 0.18, depthWrite: false });
  private shadows: THREE.InstancedMesh;
  private effects: { sprite: THREE.Sprite; life: number; max: number; grow: number; rise: number }[] = [];
  private flashTex = radial(['rgba(255,240,180,1)', 'rgba(255,150,40,0.8)', 'rgba(255,80,0,0)']);
  private smokeTex = radial(['rgba(90,85,80,0.75)', 'rgba(90,85,80,0.35)', 'rgba(90,85,80,0)']);
  private battles: BattleView[] = [];
  private battleEls = new Map<number, HTMLDivElement>();
  private nextFlash = 0;
  private view: View | null = null;
  /** figure height in world units this frame */
  figure = 0.1;
  /**
   * The 3D pilot (?stands=1, render/stands.ts): standing Chinese infantry are drawn as the Blender-made stand instead of
   * their figures; the stand layer reads these spots each frame.
   */
  useStands = false;
  standSpots: { x: number; y: number; z: number; yaw: number }[] = [];
  /** seconds, for the marching figures' stride (shared by the gait materials) */
  private walkTime = { value: 0 };

  constructor(private r: MapRenderer, _map: MapData, private overlay: HTMLDivElement, private cb: UnitLayerCallbacks) {
    r.scene.add(this.group);
    // period uniforms are dark (Prussian blue, field grey, khaki): a soft fill and a warm rim keep the figures
    // readable against the ground at campaign distance
    const rimLight = (s: any) => {
      s.fragmentShader = s.fragmentShader.replace(
        '#include <emissivemap_fragment>',
        `#include <emissivemap_fragment>
  float rim = pow(1.0 - clamp(dot(normal, normalize(vViewPosition)), 0.0, 1.0), 3.0);
  totalEmissiveRadiance += diffuseColor.rgb * 0.2 + vec3(1.0, 0.9, 0.72) * rim * 0.18;`,
      );
    };
    this.material.onBeforeCompile = rimLight;
    // the same material for marching figures, with the walk in the vertex shader
    const gaits: Record<string, THREE.Material> = {};
    for (const gait of ['foot', 'horse'] as const) {
      const mat = this.material.clone();
      const walk = gaitShader(gait, this.walkTime);
      mat.onBeforeCompile = (s) => { rimLight(s); walk(s); };
      mat.customProgramCacheKey = () => 'unit-gait-' + gait;
      gaits[gait] = mat;
    }
    this.pool = new Pool(this.group, this.material, gaits);
    this.shadows = new THREE.InstancedMesh(this.shadowGeo, this.shadowMat, 512);
    this.shadows.frustumCulled = false;
    this.shadows.renderOrder = 4;
    this.group.add(this.shadows);
  }

  // ---- engine updates ------------------------------------------------------------------------------

  /** Take a day's positions and plan the movement to them over `ms` milliseconds. */
  sync(v: View, units: UnitView[], selected: Set<number>, ms: number) {
    this.view = v;
    this.models = (v as any).models ?? this.models;
    const now = performance.now();
    for (const a of this.anims.values()) a.seen = false;
    for (const u of units) this.plan(u, now, ms);
    for (const [id, a] of this.anims) if (!a.seen) this.anims.delete(id);

    // stacks: the divisions of one corps standing together, marching together on the same stretch, or sailing together
    // (garrisons inside a town are shown by the town, not as field forces)
    const groups = new Map<string, UnitView[]>();
    for (const u of units) {
      if (u.city && !u.transit && u.next <= 0 && !u.battle) continue;
      const state = u.transit ? `T${u.transit.from}-${u.transit.to}-${Math.round((u.transit.done / Math.max(1, u.transit.km)) * 6)}`
        : u.next > 0 ? `M${u.prov}-${u.next}-${Math.round(u.prog * 8)}-${u.battle}`
        : u.sx >= 0 || u.gp > 0 ? `F${u.prov}@${Math.round(u.sx)},${Math.round(u.sy)}>${u.gp > 0 ? `${Math.round(u.gx)},${Math.round(u.gy)}` : ''}` : `S${u.prov}`;
      const key = `${u.owner}|${u.f ?? 0}|${state}`;
      let l = groups.get(key);
      if (!l) groups.set(key, (l = []));
      l.push(u);
    }
    // what we cannot see: estimates from our agents, and where enemy troops were last seen
    this.ghosts = (v.ghosts ?? []).filter((gh) => !units.some((u) => u.prov === gh[0] && u.owner === gh[1]));
    // standing stacks of several owners in one province sit side by side
    const slots = new Map<number, string[]>();
    for (const [key, l] of groups) {
      if (l[0].transit || l[0].next > 0 || key.includes('|F')) continue;
      let s = slots.get(l[0].prov);
      if (!s) slots.set(l[0].prov, (s = []));
      s.push(key);
    }
    for (const s of slots.values()) s.sort();
    for (const [key, l] of groups) {
      let st = this.stacks.get(key);
      if (!st) {
        const badge = document.createElement('div');
        badge.className = 'counter';
        badge.addEventListener('pointerdown', (ev) => ev.stopPropagation());
        badge.addEventListener('click', (ev) => {
          ev.stopPropagation();
          const s = this.stacks.get(key);
          if (!s) return;
          if (s.merged.length) {
            const [x, z] = [s.wx, s.wz];
            const all = [s, ...s.merged.map((k) => this.stacks.get(k)).filter((x): x is Stack => !!x)];
            if (this.cb.onStackChoose) this.cb.onStackChoose(all.map((x) => ({ units: x.units.map((u) => u.id), owner: x.owner, prov: x.prov, formation: x.formation, name: this.stackName(x) })), ev, x, z);
            else this.cb.onClusterClick(x, z);
            return;
          }
          this.cb.onStackClick(s.units.map((u) => u.id), s.owner, s.prov, ev, s.formation);
        });
        badge.addEventListener('contextmenu', (ev) => {
          ev.preventDefault();
          ev.stopPropagation();
          const s = this.stacks.get(key);
          if (s && !s.transit) this.cb.onStackContext(s.prov, ev, s.formation, s.owner);
        });
        this.overlay.appendChild(badge);
        st = {
          key, owner: l[0].owner, prov: l[0].prov, units: l, lead: l[0].id, dominant: 'inf', moving: false, mode: '', transit: false, entrenched: 0, battle: 0,
          stance: 'Idle', slot: 0, slots: 1, badge, html: '', selected: false, sx: 0, sy: 0, shown: false, wx: 0, wz: 0, merged: [], formation: l[0].f ?? 0, ghost: false,
        };
        this.stacks.set(key, st);
      }
      const weight: Record<string, number> = {};
      for (const u of l) weight[u.type] = (weight[u.type] ?? 0) + (u.type === 'tank' ? 2 : u.type === 'art' ? 1.2 : 1);
      st.units = l;
      st.lead = l[0].id;
      st.prov = l[0].prov;
      st.dominant = (Object.keys(weight).sort((a, b) => weight[b] - weight[a])[0] ?? 'inf') as Kind;
      st.transit = !!l[0].transit;
      st.moving = !st.transit && (l[0].next > 0 || l[0].gp > 0);
      st.field = !st.transit && l[0].next <= 0 && (l[0].sx >= 0 || l[0].gp > 0);
      st.mode = l[0].mode;
      st.battle = l.find((u) => u.battle)?.battle ?? 0;
      st.entrenched = Math.max(...l.map((u) => (u.stance === 'Entrench' && !st!.moving ? Math.max(1, u.ent) : 0)));
      st.formation = l[0].f ?? 0;
      const posture = l[0].stance;
      st.stance = st.battle ? 'Battle' : st.transit ? 'Sea' : st.moving && st.mode === 'r' && posture !== 'Redeploy' ? 'Rail' : ['ForcedMarch', 'Recon', 'Reserve', 'Redeploy'].includes(posture) && l.every((u) => u.stance === posture) ? posture : l.some((u) => u.stance === 'Entrench') ? 'Entrench' : l.every((u) => u.stance === 'Encamp') ? 'Encamp' : st.moving ? 'March' : 'Idle';
      st.selected = l.some((u) => selected.has(u.id));
      const sl = slots.get(st.prov);
      st.slot = sl && !st.moving && !st.transit ? sl.indexOf(key) : 0;
      st.slots = sl && !st.moving && !st.transit ? sl.length : 1;
      this.drawCounter(st, v);
    }
    for (const [key, s] of this.stacks) {
      if (groups.has(key)) continue;
      s.badge.remove();
      this.stacks.delete(key);
    }
    this.syncGhosts(v);
  }

  private ghosts: import('../types').Ghost[] = [];
  private ghostEls = new Map<string, HTMLDivElement>();

  /** Faded counters for troops out of sight: last seen (with how long ago), or estimated by our agents. */
  private syncGhosts(v: View) {
    const keep = new Set<string>();
    for (const g of this.ghosts) {
      const [prov, owner, count, arm, age, source, est] = g;
      const key = `${prov}|${owner}`;
      keep.add(key);
      let el = this.ghostEls.get(key);
      if (!el) {
        el = document.createElement('div');
        el.addEventListener('pointerdown', (ev) => ev.stopPropagation());
        this.overlay.appendChild(el);
        this.ghostEls.set(key, el);
      }
      const n = v.nations[owner];
      const src = source === 'spy' ? 'agents' : source === 'spy?' ? 'agents (doubtful)' : source === 'recon' ? 'aerial reconnaissance' : source === 'naval' ? 'naval patrols' : source === 'contact' ? 'the front line' : source;
      el.className = `counter ghost ${est ? 'estimated' : 'lastseen'}`;
      el.style.setProperty('--nation', n?.color ?? '#888');
      const html = `<img class="c-flag" src="${flagUrl(owner, n?.flag ?? '')}" alt=""><span class="c-nato">${natoSvg(arm)}</span><span class="c-body"><span class="c-name">${est ? '≈' : ''}${count} div.</span><span class="c-age">${age > 0 ? `${age}d ago` : 'estimate'}</span></span>`;
      if (el.dataset.html !== html) { el.innerHTML = html; el.dataset.html = html; }
      el.dataset.tip = `${n?.name ?? owner}: ${est ? 'about' : ''} ${count} division${count === 1 ? '' : 's'} (${arm})
${est ? `Estimated from the reports of our ${src}` : `Last seen ${age} day${age === 1 ? '' : 's'} ago by ${src} — they may have moved`}`;
      (el as any).__prov = prov;
    }
    for (const [key, el] of this.ghostEls) if (!keep.has(key)) { el.remove(); this.ghostEls.delete(key); }
  }

  /** Chain a division's movement since the last update onto the roads it took. */
  private plan(u: UnitView, now: number, ms: number) {
    let a = this.anims.get(u.id);
    const target = this.targetOf(u);
    if (!a) {
      a = { id: u.id, segs: [], len: 0, x: target.x, y: target.y, dx: target.dx, dy: target.dy, prov: u.prov, next: u.next, prog: u.prog, tFrom: now, tTo: now, seen: true };
      this.anims.set(u.id, a);
      return;
    }
    a.seen = true;
    const segs: Seg[] = [];
    const road = (from: number, to: number, t0: number, t1: number) => {
      const r = route(from, to);
      if (t1 > t0 + 1e-4) segs.push({ kind: 'route', r, t0, t1, len: (t1 - t0) * r.len });
    };
    if (u.transit) {
      const r = seaRouteOf(u.transit);
      const f1 = u.transit.km > 0 ? u.transit.done / u.transit.km : 0;
      const sameLeg = a.next === -2 && a.prov === u.transit.from && (a as any).leg === r;
      const f0 = sameLeg ? a.prog : 0;
      if (sameLeg && f1 > f0) segs.push({ kind: 'route', r, t0: f0, t1: f1, len: (f1 - f0) * r.len });
      (a as any).leg = r;
      a.prov = u.transit.from;
      a.next = -2;
      a.prog = f1;
    } else if (u.next > 0) {
      if (a.prov === u.prov && a.next === u.next) road(u.prov, u.next, a.prog, u.prog);
      else if (a.next === u.prov && a.next > 0) {
        road(a.prov, a.next, a.prog, 1);
        road(u.prov, u.next, 0, u.prog);
      } else if (a.prov === u.prov && a.next <= 0) road(u.prov, u.next, 0, u.prog);
      a.prov = u.prov;
      a.next = u.next;
      a.prog = u.prog;
    } else {
      if (a.next === u.prov && a.next > 0) road(a.prov, a.next, a.prog, 1);
      else if (a.next === -2 && (a as any).leg) {
        // landed from the sea: finish the voyage, then ashore
        const r = (a as any).leg as Route;
        if (a.prog < 1) segs.push({ kind: 'route', r, t0: a.prog, t1: 1, len: (1 - a.prog) * r.len });
        (a as any).leg = null;
      }
      a.prov = u.prov;
      a.next = -1;
      a.prog = 0;
    }
    if (!segs.length) {
      // anything else (a retreat, a redirected march): go straight to the new place
      const dist = Math.hypot(target.x - a.x, target.y - a.y);
      if (dist > 0.01) segs.push({ kind: 'line', x0: a.x, y0: a.y, x1: target.x, y1: target.y, len: dist });
    } else {
      // start from wherever the division is drawn now
      const first = this.segPoint(segs[0], 0);
      if (Math.hypot(first.x - a.x, first.y - a.y) > 2) segs.unshift({ kind: 'line', x0: a.x, y0: a.y, x1: first.x, y1: first.y, len: Math.hypot(first.x - a.x, first.y - a.y) });
      // and on from the road's end across country, to where it now stands in the field
      const last = this.segPoint(segs[segs.length - 1], 1);
      const off = Math.hypot(target.x - last.x, target.y - last.y);
      if (off > 0.05) segs.push({ kind: 'line', x0: last.x, y0: last.y, x1: target.x, y1: target.y, len: off });
    }
    a.segs = segs;
    a.len = segs.reduce((s, g) => s + g.len, 0);
    a.tFrom = now;
    a.tTo = now + Math.max(120, ms);
  }

  private targetOf(u: UnitView) {
    if (u.transit) {
      const r = seaRouteOf(u.transit);
      return along(r, u.transit.km > 0 ? u.transit.done / u.transit.km : 0);
    }
    if (u.next > 0) return along(route(u.prov, u.next), u.prog);
    if (u.sx >= 0) return { x: u.sx, y: u.sy, dx: 0, dy: 1 };
    const [x, y] = seat(u.prov);
    return { x, y, dx: 0, dy: 1 };
  }

  private segPoint(s: Seg, f: number) {
    if (s.kind === 'route') return along(s.r, s.t0 + (s.t1 - s.t0) * f);
    const dx = s.x1 - s.x0, dy = s.y1 - s.y0, l = Math.hypot(dx, dy) || 1;
    return { x: s.x0 + dx * f, y: s.y0 + dy * f, dx: dx / l, dy: dy / l };
  }

  private advance(a: Anim, now: number) {
    if (!a.segs.length) return;
    const t = a.tTo > a.tFrom ? Math.min(1, (now - a.tFrom) / (a.tTo - a.tFrom)) : 1;
    let d = t * a.len;
    for (const s of a.segs) {
      if (d <= s.len || s === a.segs[a.segs.length - 1]) {
        const p = this.segPoint(s, s.len > 0 ? Math.min(1, d / s.len) : 1);
        a.x = p.x;
        a.y = p.y;
        if (p.dx || p.dy) { a.dx = p.dx; a.dy = p.dy; }
        break;
      }
      d -= s.len;
    }
    if (t >= 1) a.segs = [];
  }

  /**
   * The army whose 3D figures are under the cursor, if any: a hit within the drawn figures' footprint on screen (the
   * models only count while they are drawn; from afar the counters are the click targets).
   */
  pickModel(clientX: number, clientY: number, canvas: HTMLCanvasElement): { units: number[]; owner: Tag; prov: number; formation: number } | null {
    const figPx = this.figure / this.r.pxWorld();
    if (figPx <= 5) return null;
    const rect = canvas.getBoundingClientRect();
    const mx = clientX - rect.left, my = clientY - rect.top;
    let best: Stack | null = null, bestD = Infinity;
    const v3 = new THREE.Vector3();
    for (const st of this.stacks.values()) {
      if (st.ghost || st.merged.length) continue;
      const pr = this.r.project(v3.set(st.wx, groundAt(st.wx, st.wz) + this.figure * 0.5, st.wz));
      if (!pr.visible) continue;
      // the figures stand about a figure-height tall and one and a half wide around their centre
      const dx = (mx - pr.x) / Math.max(10, figPx * 1.1), dy = (my - pr.y) / Math.max(12, figPx * 0.9);
      const d = dx * dx + dy * dy;
      if (d < 1 && d < bestD) { bestD = d; best = st; }
    }
    return best ? { units: best.units.map((u) => u.id), owner: best.owner, prov: best.prov, formation: best.formation } : null;
  }

  /** Are divisions still walking to where the last update put them? */
  animating() {
    for (const a of this.anims.values()) if (a.segs.length) return true;
    return this.effects.length > 0 || this.battles.length > 0;
  }

  setBattles(b: BattleView[]) {
    this.battles = b;
    const keep = new Set(b.map((x) => x.id));
    for (const [id, el] of this.battleEls) if (!keep.has(id)) { el.remove(); this.battleEls.delete(id); }
    for (const bt of b) {
      let el = this.battleEls.get(bt.id);
      if (!el) {
        el = document.createElement('div');
        el.className = 'battle-marker';
        el.addEventListener('pointerdown', (ev) => ev.stopPropagation());
        el.addEventListener('click', (ev) => {
          ev.stopPropagation();
          const cur = this.battles.find((x) => x.id === bt.id);
          if (cur) this.cb.onBattleClick(cur);
        });
        this.overlay.appendChild(el);
        this.battleEls.set(bt.id, el);
      }
      const v = this.view;
      const me = v?.player;
      const ours = me && (bt.atk.includes(me) || bt.def.includes(me));
      const good = me ? (bt.atk.includes(me) ? bt.progress : 100 - bt.progress) : bt.progress;
      const ac = v?.nations[bt.attacker]?.color ?? '#a33';
      const dc = v?.nations[bt.def[0]]?.color ?? '#339';
      el.className = `battle-marker${ours ? ' ours' : ''}`;
      el.innerHTML = `<div class="bm-icon">${STANCE_ICON.Battle}</div><div class="bm-bar" style="--a:${ac};--d:${dc}"><i style="width:${Math.round(bt.progress)}%"></i></div><div class="bm-days">${bt.days}d</div>`;
      el.dataset.tip = `${ours ? (good >= 50 ? 'Winning' : 'Losing') + ' — ' : ''}day ${bt.days}, odds ${bt.ratio.toFixed(2)}×, progress ${Math.round(bt.progress)}%`;
    }
  }

  /** The formation's name as the counter shows it. */
  private stackName(st: Stack) {
    const v = this.view;
    const f = st.formation && v ? v.formations?.find((x) => x.id === st.formation) : undefined;
    return f?.name ?? (st.units.length === 1 ? st.units[0].name : `${st.units.length} divisions`);
  }

  /**
   * The hover card for a counter. Our own: the formation, its commander, strength, cohesion, supply and orders. Foreign
   * troops: only what our intelligence has — an estimate of their strength, and the commander if he is known.
   */
  private tipFor(st: Stack, v: View, f: { name: string; cmd: string | null } | undefined, cmdName: string | null) {
    const n = v.nations[st.owner];
    const name = f?.name ?? (st.units.length === 1 ? st.units[0].name : `${st.units.length} divisions`);
    const avg = Math.round(st.units.reduce((a, u) => a + u.str, 0) / st.units.length);
    if (st.owner !== v.player) {
      const men = st.units.length * 12000 * avg / 100;
      const lo = Math.round(men * 0.75 / 1000) * 1000, hi = Math.round(men * 1.3 / 1000) * 1000;
      return `${name}\n${n?.name ?? st.owner}\nEstimated strength: ${lo.toLocaleString('en')}–${hi.toLocaleString('en')} men (${st.units.length} division${st.units.length === 1 ? '' : 's'})\nCommander: ${cmdName ?? 'unknown'}\nSeen now (our troops or scouts are in contact)`;
    }
    const org = Math.round(st.units.reduce((a, u) => a + (u.org ?? 100), 0) / st.units.length);
    const sup = Math.round(Math.min(...st.units.map((u) => u.sup ?? 1)) * 100);
    const lead = st.units[0];
    const o = lead.order;
    const order = o && (o.status === 'Active' || o.status === 'Blocked' || o.status === 'Queued') ? `${o.desc ?? o.type}${o.status === 'Blocked' ? ` — halted: ${o.reason}` : ''}` : o && o.status === 'Failed' ? `Order abandoned: ${o.reason}` : STATE_TEXT[lead.state ?? 'Idle'] ?? '';
    return `${name}\nCommander: ${cmdName ?? 'none'}\n${st.units.length} division${st.units.length === 1 ? '' : 's'} · strength ${avg}% · cohesion ${org}% · supply ${sup}%\n${order}${st.units.some((u) => u.oos) ? '\nOut of supply!' : ''}\nClick to select · ctrl-click to add or remove · right-click with troops selected: orders`;
  }

  private drawCounter(st: Stack, v: View) {
    const n = v.nations[st.owner];
    const me = v.player;
    const avg = st.units.reduce((a, u) => a + u.str, 0) / st.units.length;
    const lead = st.units[0];
    const rel = st.owner === me ? 'mine' : me && v.wars.some((w) => (w.attackers.includes(me) && w.defenders.includes(st.owner)) || (w.defenders.includes(me) && w.attackers.includes(st.owner))) ? 'enemy' : 'other';
    const f = st.formation ? v.formations?.find((x) => x.id === st.formation) : undefined;
    const corpsName = f ? shortCorps(f.name) : '';
    const title = st.units.length === 1 ? shortName(lead.name) : corpsName || `${st.units.length} divisions`;
    const ent = st.entrenched > 0 && st.stance === 'Entrench' ? `<span class="c-pips">${'▮'.repeat(st.entrenched)}</span>` : '';
    const known = st.owner === me;
    const org = st.units.reduce((a, u) => a + (u.org ?? 100), 0) / st.units.length;
    const cmd = f?.cmd ? v.leaders?.[f.cmd] : null;
    const face = cmd ? `<img class="c-cmd" src="${portraitUrl(cmd.id, cmd.tag || st.owner, { year: v.date.y })}" alt="">` : '';
    const html = `<img class="c-flag" src="${flagUrl(st.owner, n?.flag ?? '')}" alt="">${face}<span class="c-nato">${natoSvg(st.transit ? 'sea' : st.dominant)}</span>`
      + `<span class="c-body"><span class="c-name">${title}${st.units.length > 1 && corpsName ? ` <em>${st.units.length}</em>` : ''}</span><span class="c-bar"><i style="width:${Math.round(avg)}%;background:${avg > 66 ? '#9ccf6b' : avg > 33 ? '#e6c14a' : '#e0553b'}"></i></span>${known ? `<span class="c-org"><i style="width:${Math.round(org)}%"></i></span>` : ''}</span>`
      + (st.stance !== 'Idle' ? `<span class="c-stance s-${st.stance.toLowerCase()}">${STANCE_ICON[st.stance] ?? ''}${ent}</span>` : '')
      + (st.units.some((u) => u.oos) ? '<span class="c-oos" title="Out of supply">!</span>' : '');
    const cls = `counter ${rel}${st.selected ? ' selected' : ''}${st.stance === 'Battle' ? ' fighting' : ''}`;
    if (html !== st.html) {
      st.badge.innerHTML = html;
      st.html = html;
    }
    if (st.badge.className !== cls) st.badge.className = cls;
    const tip = this.tipFor(st, v, f, cmd?.name ?? null);
    if (st.badge.dataset.tip !== tip) st.badge.dataset.tip = tip;
    st.badge.style.setProperty('--nation', n?.color ?? '#888');
    const names = st.units.slice(0, 6).map((u) => `${u.name} (${Math.round(u.str)}% · org ${Math.round(u.org ?? 100)}%)`).join('\n');
    const sup = Math.min(...st.units.map((u) => u.sup ?? 1));
    st.badge.dataset.tip = `${f ? f.name + ' — ' : ''}${n?.name ?? st.owner}\n${names}${st.units.length > 6 ? `\n… and ${st.units.length - 6} more` : ''}${cmd ? `\nCommanded by ${cmd.name} (${cmd.traitName}, ${'★'.repeat(cmd.skill)})` : ''}${st.owner === me ? `\nSupply ${Math.round(sup * 100)}%` : ''}`;
  }

  /** Muzzle flashes and smoke at a place (a battle's front). */
  flash(x: number, z: number, big = false) {
    const pos = new THREE.Vector3(x, groundAt(x, z), z);
    const f = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.flashTex, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
    f.position.copy(pos).setY(pos.y + this.figure * 0.3);
    this.group.add(f);
    this.effects.push({ sprite: f, life: 0, max: 0.5, grow: big ? 1.6 : 0.9, rise: 0.05 });
    for (let i = 0; i < (big ? 4 : 2); i++) {
      const sm = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.smokeTex, transparent: true, depthWrite: false }));
      sm.position.copy(pos).add(new THREE.Vector3((Math.random() - 0.5) * this.figure * 1.5, this.figure * 0.2, (Math.random() - 0.5) * this.figure * 1.5));
      this.group.add(sm);
      this.effects.push({ sprite: sm, life: -i * 0.15, max: 2.2, grow: 1.1, rise: 0.4 });
    }
  }

  battle(x: number, z: number) {
    this.flash(x, z, true);
  }

  private keys(owner: Tag) {
    return this.models[owner] ?? this.models[Object.keys(this.models)[0]] ?? [];
  }

  // ---- drawing -------------------------------------------------------------------------------------------

  frame(dt: number, h: number, t: number) {
    const now = performance.now();
    const camX = this.r.rig.target.x;
    for (const a of this.anims.values()) this.advance(a, now);
    this.walkTime.value = t;
    // figure height: a fixed physical size — the models do not swell as the camera rises; once they would be only
    // a few pixels tall they are left out (the counters carry the army from afar)
    const fig = FIGURE;
    this.figure = fig;
    const s = fig / 1.8;
    const figPx = fig / this.r.pxWorld();
    const showModels = figPx > 5;
    this.standSpots.length = 0;
    this.pool.begin();
    let ringN = 0, shadowN = 0;
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), p = new THREE.Vector3();
    const up = new THREE.Vector3(0, 1, 0);
    const w = this.overlay.clientWidth || window.innerWidth, hh = this.overlay.clientHeight || window.innerHeight;
    const shown: Stack[] = [];
    for (const st of this.stacks.values()) {
      const a = this.anims.get(st.lead);
      if (!a) { st.badge.style.display = 'none'; continue; }
      let [x, z] = pxToWorld(a.x, a.y);
      x = nearestCopy(x, camX);
      if (!st.moving && !st.transit && !st.field) {
        // an army standing in a province camps just outside its town (east of it), so neither hides the other;
        // several armies stand in a row
        x += fig * 2.1 + (st.slot - (st.slots - 1) / 2) * fig * 1.6;
        z += fig * 0.5;
      }
      const onWater = st.transit;
      const gy = onWater ? 0 : groundAt(x, z);
      st.wx = x;
      st.wz = z;
      const yaw = Math.atan2(a.dx, a.dy);
      const place = (lx: number, lz: number, key: string, mul = 1, yawExtra = 0, lift = 0, gait: Gait = '') => {
        const c = Math.cos(yaw), sn = Math.sin(yaw);
        const wx = x + (lx * c + lz * sn) * s, wz = z + (-lx * sn + lz * c) * s;
        p.set(wx, (onWater ? 0 : Math.max(gy - 0.01, groundAt(wx, wz))) + lift, wz);
        q.setFromAxisAngle(up, yaw + yawExtra + Math.PI);
        sc.setScalar(s * mul);
        m4.compose(p, q, sc);
        this.pool.add(key, m4, gait);
      };
      if (showModels) {
        const [soldier, rider, gun, tank, lorry] = this.keys(st.owner);
        // stepping out only while actually on the move (a paused march stands still)
        const walking = st.moving && a.segs.length > 0;
        const foot: Gait = walking ? 'foot' : '', hoof: Gait = walking ? 'horse' : '';
        const bob = walking ? Math.abs(Math.sin(t * 9 + st.lead)) * s * 0.05 : 0;
        if (st.transit) {
          place(0, 0, 'proc:ship', 0.65);
        } else if (st.moving && st.mode === 'r') {
          // a short train: engine ahead, two wagons behind
          place(0, 1.0, 'proc:loco', 0.32);
          place(0, -0.5, 'proc:wagon', 0.32);
          place(0, -1.9, 'proc:wagon', 0.32);
        } else if (st.moving && (st.dominant === 'mot' || st.dominant === 'tank')) {
          place(0, 0, st.dominant === 'tank' ? tank : lorry, 0.55);
        } else if (this.useStands && st.dominant === 'inf' && !st.moving && CHINESE.has(st.owner)) {
          this.standSpots.push({ x, y: gy, z, yaw });
        } else {
          const main = st.dominant === 'tank' ? tank : st.dominant === 'art' ? gun : st.dominant === 'mot' ? lorry : st.dominant === 'cav' ? rider : soldier + '#0';
          const vehicle = st.dominant === 'tank' || st.dominant === 'art' || st.dominant === 'mot';
          if (main) place(0, 0, main, vehicle ? 0.5 : st.dominant === 'cav' ? 0.85 : 1, 0, vehicle ? 0 : bob, vehicle ? '' : st.dominant === 'cav' ? hoof : foot);
          if (soldier && st.units.length > 1 && h < 60) place(vehicle ? -1.4 : 0.95, -0.6, soldier + (st.moving ? '#0' : '#2'), 0.9, 0, bob * 0.8, foot);
        }
        if (st.entrenched > 0 && !st.moving && !st.transit) place(0, 0, 'proc:trench', 1 + 0.12 * st.entrenched);
        if (shadowN < 512 && !onWater) {
          m4.compose(p.set(x, gy + 0.003, z), q.identity(), sc.set(fig * 0.45, 1, fig * 0.45));
          this.shadows.setMatrixAt(shadowN++, m4);
        }
      }
      if (st.selected) {
        let ring = this.rings[ringN];
        if (!ring) {
          ring = new THREE.Mesh(this.ringGeo, this.ringMat);
          ring.renderOrder = 6;
          this.group.add(ring);
          this.rings.push(ring);
        }
        ring.visible = true;
        ring.position.set(x, gy + 0.01, z);
        ring.scale.setScalar(fig * 1.1);
        ringN++;
      }
      const pr = this.r.project(new THREE.Vector3(x, gy + fig * 1.35, z));
      st.sx = pr.x;
      st.sy = pr.y;
      st.shown = pr.visible && pr.x > -60 && pr.x < w + 60 && pr.y > -30 && pr.y < hh + 30;
      st.merged = [];
      if (st.shown) shown.push(st);
    }
    for (let i = ringN; i < this.rings.length; i++) this.rings[i].visible = false;
    this.shadows.count = shadowN;
    this.shadows.instanceMatrix.needsUpdate = true;
    this.pool.end();
    this.declutter(shown, h);
    this.placeGhosts(camX, w, hh, h);
    this.drawBattles(h, t, camX);
    this.runEffects(dt, h);
  }

  /**
   * Representation by zoom. Close in: every formation's counter (with its commander and name) above its figures. From
   * further out the counters turn compact, and those that would overlap merge into the one on top (×N). Further out
   * still the corps gather under their army — one marker per army where its corps stand — and at the strategic zoom
   * under their army group. A click on a merged or gathered marker offers the formations it stands for.
   */
  private declutter(shown: Stack[], h: number) {
    shown.sort((a, b) => (a.selected === b.selected ? a.sy - b.sy : a.selected ? -1 : 1));
    const placed: Stack[] = [];
    const compact = h > 40;
    // the level of aggregation: 0 formations, 1 armies, 2 army groups
    const level = h > 125 ? 2 : h > 80 ? 1 : 0;
    const W = level ? 140 : compact ? 60 : 84, H = level ? 22 : compact ? 18 : 24;
    const forms = new Map((this.view?.formations ?? []).map((f) => [f.id, f]));
    const groupOf = (st: Stack) => {
      if (level === 0 || st.transit || !st.formation) return null;
      let f = forms.get(st.formation);
      for (let k = 0; k < level && f?.parent; k++) f = forms.get(f.parent) ?? f;
      return f && f.id !== st.formation ? f : null;
    };
    for (const st of shown) st.badge.classList.toggle('compact', compact);
    const aggName = new Map<Stack, string>();
    const agg = new Map<string, Stack>();
    for (const st of shown) {
      const gf = groupOf(st);
      if (gf) {
        const key = `${st.owner}|${gf.id}`;
        const host = agg.get(key);
        if (host && !st.selected) {
          host.merged.push(st.key);
          // the gathered marker stands at the middle of its corps
          const n = host.merged.length + 1;
          host.sx += (st.sx - host.sx) / n;
          host.sy += (st.sy - host.sy) / n;
          st.badge.style.display = 'none';
          continue;
        }
        if (!host) { agg.set(key, st); aggName.set(st, gf.name); }
      }
      const host = placed.find((o) => o.owner === st.owner && Math.abs(o.sx - st.sx) < W && Math.abs(o.sy - st.sy) < H);
      if (host && !st.selected) {
        host.merged.push(st.key);
        st.badge.style.display = 'none';
        continue;
      }
      placed.push(st);
    }
    for (const st of this.stacks.values()) {
      if (!st.shown) {
        st.badge.style.display = 'none';
        continue;
      }
      if (!placed.includes(st)) continue;
      st.badge.style.display = '';
      st.badge.style.transform = `translate(${Math.round(st.sx)}px, ${Math.round(st.sy)}px) translate(-50%, -100%)`;
      const total = st.units.length + st.merged.reduce((a, k) => a + (this.stacks.get(k)?.units.length ?? 0), 0);
      const extra = st.badge.querySelector('.c-more') as HTMLElement | null;
      if (st.merged.length) {
        if (extra) extra.textContent = `×${total}`;
        else st.badge.insertAdjacentHTML('beforeend', `<span class="c-more">×${total}</span>`);
        st.html = '';
      } else if (extra) {
        extra.remove();
      }
      // gathered under an army (or army group): its name instead of the corps'
      const name = aggName.get(st);
      const tag = st.badge.querySelector('.c-agg') as HTMLElement | null;
      if (name && st.merged.length) {
        if (tag) { if (tag.textContent !== name) tag.textContent = name; }
        else st.badge.insertAdjacentHTML('beforeend', `<span class="c-agg">${name}</span>`);
        st.badge.classList.add('agg');
      } else {
        tag?.remove();
        st.badge.classList.remove('agg');
      }
    }
  }

  private placeGhosts(camX: number, w: number, hh: number, h: number) {
    for (const el of this.ghostEls.values()) {
      const prov = (el as any).__prov as number;
      const [px, py] = seat(prov);
      let [x, z] = pxToWorld(px, py);
      x = nearestCopy(x, camX) + this.figure * 2.1;
      const pr = this.r.project(new THREE.Vector3(x, groundAt(x, z) + this.figure * 1.3, z));
      const on = pr.visible && pr.x > -60 && pr.x < w + 60 && pr.y > -30 && pr.y < hh + 30 && h < 110;
      el.style.display = on ? '' : 'none';
      if (on) el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -100%)`;
    }
  }

  private drawBattles(h: number, t: number, camX: number) {
    for (const b of this.battles) {
      const el = this.battleEls.get(b.id);
      if (!el) continue;
      const [px, py] = seat(b.prov);
      let [x, z] = pxToWorld(px, py);
      x = nearestCopy(x, camX);
      const pr = this.r.project(new THREE.Vector3(x, groundAt(x, z) + this.figure * 2.2, z));
      if (!pr.visible) {
        el.style.display = 'none';
        continue;
      }
      el.style.display = '';
      el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -100%)`;
      // gunfire along the front, now and then
      if (h < 80 && t > this.nextFlash) {
        for (const f of b.fronts) {
          const r = route(f, b.prov);
          const pt = along(r, 0.35 + Math.random() * 0.2);
          let [fx, fz] = pxToWorld(pt.x, pt.y);
          fx = nearestCopy(fx, camX);
          this.flash(fx + (Math.random() - 0.5) * this.figure, fz + (Math.random() - 0.5) * this.figure);
        }
      }
    }
    if (t > this.nextFlash) this.nextFlash = t + 0.45 + Math.random() * 0.5;
  }

  private runEffects(dt: number, h: number) {
    for (let i = this.effects.length - 1; i >= 0; i--) {
      const e = this.effects[i];
      e.life += dt;
      const k = e.life / e.max;
      if (k >= 1) {
        this.group.remove(e.sprite);
        e.sprite.material.dispose();
        this.effects.splice(i, 1);
        continue;
      }
      e.sprite.visible = k >= 0;
      if (k < 0) continue;
      const sz = (0.3 + k * e.grow) * this.figure * 1.2;
      e.sprite.scale.set(sz, sz, sz);
      e.sprite.position.y += e.rise * dt * this.figure;
      e.sprite.material.opacity = 1 - k;
    }
    void h;
  }

  /** Our formations whose counters lie in a screen rectangle (for the drag box). */
  stacksInRect(x0: number, y0: number, x1: number, y1: number, owner: Tag): number[] {
    const ax = Math.min(x0, x1), bx = Math.max(x0, x1), ay = Math.min(y0, y1), by = Math.max(y0, y1);
    const out: number[] = [];
    for (const st of this.stacks.values()) {
      if (st.ghost || st.owner !== owner || st.transit || !st.shown) continue;
      // the counter (drawn above its figure) or the figure itself
      if (st.sx >= ax && st.sx <= bx && st.sy >= ay - 20 && st.sy <= by + 40) out.push(...st.units.map((u) => u.id));
    }
    return out;
  }

  /** The world position of a division as drawn now (for the camera and the orders). */
  unitWorld(id: number): [number, number] | null {
    const a = this.anims.get(id);
    if (!a) return null;
    return pxToWorld(((a.x % MAP_W) + MAP_W) % MAP_W, a.y);
  }
}

/** "XII. Armeekorps" → "XII. AK", "IIe Corps d'Armée" → "IIe CA", "IV Corps" stays. */
export function shortCorps(name: string) {
  return name
    .replace('. Armeekorps', '. AK')
    .replace(" Corps d'Armée", ' CA')
    .replace(" Corpo d'Armata", ' CdA')
    .replace(' Army Corps', ' AC')
    .replace('Heeresgruppe ', 'HGr ')
    .replace('Army Group', 'AG');
}

/** "3. Infanterie-Division" → "3. Inf.-Div."; "12th Infantry Division" → "12th Inf. Div." */
export function shortName(name: string) {
  if (!name) return '';
  return name
    .replace('Infanterie-Division (mot.)', 'ID (mot.)')
    .replace('Infanterie-Division', 'Inf.-Div.')
    .replace('Kavallerie-Division', 'Kav.-Div.')
    .replace('Artillerie-Brigade', 'Art.-Brig.')
    .replace('Panzer-Division', 'Pz.-Div.')
    .replace("Division d'Infanterie Motorisée", 'DIM')
    .replace("Division d'Infanterie", 'DI')
    .replace('Division de Cavalerie', 'DC')
    .replace("Brigade d'Artillerie", "Brig. d'Art.")
    .replace('Division Cuirassée', 'DCr')
    .replace('Infantry Division', 'Inf. Div.')
    .replace('Cavalry Division', 'Cav. Div.')
    .replace('Artillery Brigade', 'Art. Bde')
    .replace('Armoured Division', 'Armd Div.')
    .replace('Motorised Division', 'Mot. Div.')
    .replace('Rifle Division', 'Rifle Div.')
    .replace('Field Artillery Brigade', 'FA Bde')
    .replace('Divisione di Fanteria', 'Div. Fant.')
    .replace('Divisione di Cavalleria', 'Div. Cav.')
    .replace('Divisione Corazzata', 'Div. Cor.')
    .replace('Divisione Motorizzata', 'Div. Mot.')
    .replace('Infanterietruppendivision', 'ITD')
    .replace('Kavalleriedivision', 'KD')
    .replace('Feldartilleriebrigade', 'FAB');
}

function radial(stops: string[]) {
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
