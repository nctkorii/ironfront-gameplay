// Armies on the map, built from the baked procedural models: close up every division is a block of soldiers in their
// nation's uniform of the year (or its guns, tanks and lorries); from further out an army is one larger-than-life
// figure with its national flag, growing with the camera height so it always stands out; a counter hangs above each.
import * as THREE from 'three';
import type { Tag, UnitView, View } from '../types';
import type { MapRenderer } from './MapRenderer';
import type { MapData } from '../map/world';
import { nearestCopy, pxToWorld } from '../map/world';
import { groundAt } from './ground';
import { geometry } from './models';
import { flagCanvas } from '../ui/flags';

/** The short code on each counter. */
export const TYPE_CODE: Record<string, string> = { inf: 'INF', cav: 'CAV', art: 'ART', tank: 'ARM', mot: 'MOT', ship: 'SEA' };

type Kind = 'inf' | 'cav' | 'art' | 'tank' | 'mot';

interface Stack {
  key: string;
  owner: Tag;
  prov: number;
  units: number[];
  kinds: Kind[];
  dominant: Kind;
  transit: boolean;
  target: THREE.Vector3;
  pos: THREE.Vector3;
  yaw: number;
  badge: HTMLDivElement;
  selected: boolean;
  radius: number;
}

export interface UnitLayerCallbacks {
  onStackClick: (units: number[], owner: Tag, prov: number, ev: MouseEvent) => void;
  onStackContext: (prov: number, ev: MouseEvent) => void;
}

/** Instanced drawing of many models: one InstancedMesh per model key, refilled each frame. */
class Pool {
  private meshes = new Map<string, THREE.InstancedMesh>();
  private counts = new Map<string, number>();
  constructor(private group: THREE.Group, private material: THREE.Material) {}

  begin() {
    for (const k of this.counts.keys()) this.counts.set(k, 0);
  }

  add(key: string, m: THREE.Matrix4) {
    let mesh = this.meshes.get(key);
    const n = this.counts.get(key) ?? 0;
    if (!mesh || n >= mesh.instanceMatrix.count) {
      const geo = geometry(key);
      if (!geo) return;
      const cap = Math.max(64, (mesh?.instanceMatrix.count ?? 32) * 2);
      const next = new THREE.InstancedMesh(geo, this.material, cap);
      next.castShadow = true;
      next.receiveShadow = true;
      next.frustumCulled = false;
      if (mesh) {
        for (let i = 0; i < n; i++) {
          const t = new THREE.Matrix4();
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
      mesh.instanceMatrix.needsUpdate = true;
    }
  }
}

export class UnitLayer {
  group = new THREE.Group();
  private material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.78, metalness: 0.05 });
  private pool: Pool;
  private stacks = new Map<string, Stack>();
  private unitPos = new Map<number, THREE.Vector3>();
  private models: Record<Tag, string[]> = {};
  private flagGeo = new THREE.PlaneGeometry(1.5, 1.0).translate(0.75, 0, 0);
  private poleGeo = new THREE.CylinderGeometry(0.035, 0.035, 3.6, 5).translate(0, 1.8, 0);
  private poleMat = new THREE.MeshStandardMaterial({ color: '#3a2c20', roughness: 0.8 });
  private flagMats = new Map<string, THREE.MeshStandardMaterial>();
  private flags = new Map<string, THREE.Group>();
  private ringGeo = new THREE.RingGeometry(0.86, 1, 40).rotateX(-Math.PI / 2);
  private ringMat = new THREE.MeshBasicMaterial({ color: '#ffd76a', transparent: true, opacity: 0.85, depthWrite: false });
  private rings: THREE.Mesh[] = [];
  private effects: { sprite: THREE.Sprite; life: number; max: number; grow: number; rise: number }[] = [];
  private flashTex = radial(['rgba(255,240,180,1)', 'rgba(255,150,40,0.8)', 'rgba(255,80,0,0)']);
  private smokeTex = radial(['rgba(90,85,80,0.8)', 'rgba(90,85,80,0.4)', 'rgba(90,85,80,0)']);
  private scale = 0.05;
  standard = false;

  constructor(private r: MapRenderer, private map: MapData, private overlay: HTMLDivElement, private cb: UnitLayerCallbacks) {
    r.scene.add(this.group);
    // period uniforms are dark (Prussian blue, field grey, khaki): a soft fill and a warm rim keep the figures
    // readable against the ground at campaign distance, like the unit shaders of Total War
    this.material.onBeforeCompile = (s) => {
      s.fragmentShader = s.fragmentShader.replace(
        '#include <emissivemap_fragment>',
        `#include <emissivemap_fragment>
  float rim = pow(1.0 - clamp(dot(normal, normalize(vViewPosition)), 0.0, 1.0), 3.0);
  totalEmissiveRadiance += diffuseColor.rgb * 0.18 + vec3(1.0, 0.9, 0.72) * rim * 0.16;`,
      );
    };
    this.pool = new Pool(this.group, this.material);
  }

  private flagMat(owner: Tag, spec: string) {
    let m = this.flagMats.get(owner);
    if (!m) {
      const tex = new THREE.CanvasTexture(flagCanvas(spec, 96, 64));
      tex.colorSpace = THREE.SRGBColorSpace;
      this.flagMats.set(owner, (m = new THREE.MeshStandardMaterial({ map: tex, side: THREE.DoubleSide, roughness: 0.9 })));
    }
    return m;
  }

  private posOf(id: number) {
    const p = this.map.provinces[id]!;
    return { x: p.poleX, y: p.poleY };
  }

  sync(v: View, selected: Set<number>) {
    this.models = (v as any).models ?? {};
    const groups = new Map<string, { owner: Tag; prov: number; units: UnitView[]; transit: UnitView['transit'] }>();
    for (const u of v.units) {
      const key = u.transit ? `t|${u.owner}|${u.transit.from}|${u.transit.to}` : `${u.prov}|${u.owner}`;
      let e = groups.get(key);
      if (!e) groups.set(key, (e = { owner: u.owner, prov: u.transit ? u.transit.to : u.prov, units: [], transit: u.transit }));
      e.units.push(u);
    }
    const perProv = new Map<number, string[]>();
    for (const [key, e] of groups) {
      if (e.transit) continue;
      let l = perProv.get(e.prov);
      if (!l) perProv.set(e.prov, (l = []));
      l.push(key);
    }
    for (const l of perProv.values()) l.sort();

    for (const [key, e] of groups) {
      let tx: number, tz: number;
      if (e.transit) {
        const a = this.posOf(e.transit.from), b = this.posOf(e.transit.to);
        const f = THREE.MathUtils.clamp(1 - (e.transit.turns - 0.5) / e.transit.total, 0.15, 0.85);
        let bx = b.x;
        if (Math.abs(bx - a.x) > this.map.width / 2) bx += bx < a.x ? this.map.width : -this.map.width;
        [tx, tz] = pxToWorld(a.x + (bx - a.x) * f, a.y + (b.y - a.y) * f);
      } else {
        const p = this.posOf(e.prov);
        [tx, tz] = pxToWorld(p.x, p.y);
        const list = perProv.get(e.prov)!;
        const k = list.indexOf(key);
        if (list.length > 1) tx += (k - (list.length - 1) / 2) * 0.55;
      }
      const target = new THREE.Vector3(tx, 0, tz);
      const kinds = e.units.map((u) => (u.type as Kind) ?? 'inf');
      const weight: Record<string, number> = {};
      for (const k of kinds) weight[k] = (weight[k] ?? 0) + (k === 'tank' ? 2 : k === 'art' ? 1.2 : 1);
      const dominant = (Object.keys(weight).sort((a, b) => weight[b] - weight[a])[0] ?? 'inf') as Kind;
      let s = this.stacks.get(key);
      if (!s) {
        const known = e.units.map((u) => this.unitPos.get(u.id)).filter(Boolean) as THREE.Vector3[];
        const start = known.length ? known.reduce((a, p) => a.add(p), new THREE.Vector3()).multiplyScalar(1 / known.length) : target.clone();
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
        s = { key, owner: e.owner, prov: e.prov, units: [], kinds, dominant, transit: !!e.transit, target, pos: start, yaw: 0, badge, selected: false, radius: 0.3 };
        this.stacks.set(key, s);
      }
      s.units = e.units.map((u) => u.id);
      s.kinds = kinds;
      s.dominant = dominant;
      s.target = target;
      s.prov = e.prov;
      s.selected = e.units.some((u) => selected.has(u.id));
      // face where the army marches, else towards the viewer (south)
      const marching = e.units.find((u) => u.path.length);
      if (marching && !e.transit) {
        const here = this.posOf(marching.prov), next = this.posOf(marching.path[0]);
        let dx = next.x - here.x;
        if (Math.abs(dx) > this.map.width / 2) dx -= Math.sign(dx) * this.map.width;
        s.yaw = Math.atan2(dx, next.y - here.y);
      } else s.yaw = 0;
      const n = v.nations[e.owner];
      const avg = e.units.reduce((a, u) => a + u.str, 0) / e.units.length;
      const mine = e.owner === v.player;
      const spent = mine && e.units.every((u) => u.days <= 0.5);
      s.badge.className = `unit-badge${s.selected ? ' selected' : ''}${mine ? ' mine' : ''}${spent ? ' spent' : ''}${e.units.some((u) => u.oos) ? ' oos' : ''}${marching && mine ? ' marching' : ''}`;
      s.badge.style.setProperty('--nation', n?.color ?? '#888');
      s.badge.innerHTML = `<span class="ub-type">${e.transit ? 'SEA' : TYPE_CODE[dominant] ?? 'INF'}</span><span class="ub-count">${e.units.length}</span><span class="ub-bar"><i style="width:${Math.round(avg)}%;background:${avg > 66 ? '#8fcf6b' : avg > 33 ? '#e6c14a' : '#e0553b'}"></i></span>`;
      s.badge.title = `${n?.name ?? e.owner}: ${e.units.length} division${e.units.length > 1 ? 's' : ''}, ${Math.round(avg)}% strength${e.transit ? ' (at sea)' : ''}`;
      if (!this.flags.has(key)) {
        const fg = new THREE.Group();
        const pole = new THREE.Mesh(this.poleGeo, this.poleMat);
        pole.castShadow = true;
        const cloth = new THREE.Mesh(this.flagGeo, this.flagMat(e.owner, n?.flag ?? ''));
        cloth.position.y = 3.05;
        cloth.castShadow = true;
        fg.add(pole, cloth);
        this.group.add(fg);
        this.flags.set(key, fg);
      }
    }
    for (const [key, s] of this.stacks) {
      if (groups.has(key)) continue;
      s.badge.remove();
      this.stacks.delete(key);
      const fg = this.flags.get(key);
      if (fg) this.group.remove(fg);
      this.flags.delete(key);
    }
    for (const s of this.stacks.values()) for (const id of s.units) this.unitPos.set(id, s.pos);
  }

  battle(x: number, z: number) {
    const pos = new THREE.Vector3(x, groundAt(x, z), z);
    const flash = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.flashTex, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
    flash.position.copy(pos).setY(pos.y + 0.2);
    this.group.add(flash);
    this.effects.push({ sprite: flash, life: 0, max: 0.8, grow: 1.4, rise: 0.1 });
    for (let i = 0; i < 5; i++) {
      const sm = new THREE.Sprite(new THREE.SpriteMaterial({ map: this.smokeTex, transparent: true, depthWrite: false }));
      sm.position.copy(pos).add(new THREE.Vector3((Math.random() - 0.5) * 0.4, 0.15, (Math.random() - 0.5) * 0.4));
      this.group.add(sm);
      this.effects.push({ sprite: sm, life: -i * 0.12, max: 2.4, grow: 0.9, rise: 0.25 });
    }
  }

  private keys(owner: Tag) {
    return this.models[owner] ?? this.models[Object.keys(this.models)[0]] ?? [];
  }

  frame(dt: number, h: number) {
    const k = 1 - Math.exp(-dt * 5);
    const camX = this.r.rig.target.x;
    this.standard = h > 7;
    // model scale (world units per metre): figures grow as the camera rises so armies always stand out,
    // but stay well inside a province (the dense provinces of Europe are ~3 units across)
    this.scale = this.standard ? THREE.MathUtils.clamp(h * 0.0072, 0.05, 1.3) : 0.03 + h * 0.003;
    const s = this.scale;
    const showBadges = h < 230;
    this.overlay.classList.toggle('far', !showBadges);
    const showModels = h < 170;
    this.pool.begin();
    let ringN = 0;
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), sc = new THREE.Vector3(), p = new THREE.Vector3();
    const up = new THREE.Vector3(0, 1, 0);
    for (const st of this.stacks.values()) {
      st.pos.lerp(st.target, k);
      const x = nearestCopy(st.pos.x, camX), z = st.pos.z;
      const gy = st.transit ? 0.01 : groundAt(x, z);
      const fg = this.flags.get(st.key)!;
      fg.visible = showModels;
      const place = (lx: number, lz: number, key: string, yawExtra = 0, scaleMul = 1) => {
        const c = Math.cos(st.yaw), sn = Math.sin(st.yaw);
        const wx = x + (lx * c + lz * sn) * s, wz = z + (-lx * sn + lz * c) * s;
        p.set(wx, st.transit ? gy : Math.max(gy - 0.01, groundAt(wx, wz)), wz);
        q.setFromAxisAngle(up, st.yaw + yawExtra + Math.PI);
        sc.setScalar(s * scaleMul);
        m4.compose(p, q, sc);
        this.pool.add(key, m4);
      };
      const [soldier, rider, gun, tank, lorry] = this.keys(st.owner);
      if (showModels && soldier) {
        if (st.transit) {
          place(0, 0, lorry ?? soldier, Math.PI / 2, 1.3);
        } else if (this.standard) {
          // one figure for the army: its heaviest arm, with a soldier beside it
          // vehicles are drawn smaller than life beside the men, so every army reads at the same size
          const main = st.dominant === 'tank' ? tank : st.dominant === 'art' ? gun : st.dominant === 'mot' ? lorry : st.dominant === 'cav' ? rider : soldier + '#0';
          const vehicle = st.dominant === 'tank' || st.dominant === 'art' || st.dominant === 'mot';
          place(0, 0, main, 0, vehicle ? 0.42 : st.dominant === 'cav' ? 0.8 : 1);
          if (vehicle) place(-1.5, 0.8, soldier + '#1');
          else place(0.9, -0.5, soldier + '#2');
        } else {
          this.formation(st, place, { soldier, rider, gun, tank, lorry });
        }
      }
      // the national flag behind the army
      const fx = this.standard ? -1.0 : -3.2, fz = this.standard ? -0.8 : -3.4;
      const c = Math.cos(st.yaw), sn = Math.sin(st.yaw);
      const fwx = x + (fx * c + fz * sn) * s, fwz = z + (-fx * sn + fz * c) * s;
      fg.position.set(fwx, st.transit ? 0.01 : groundAt(fwx, fwz), fwz);
      fg.rotation.y = st.yaw;
      fg.scale.setScalar(s * (this.standard ? 0.75 : 1.3));
      st.radius = (this.standard ? 2.2 : 7) * s;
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
        ring.scale.setScalar(st.radius);
        ringN++;
      }
      if (!showBadges) continue;
      const pr = this.r.project(new THREE.Vector3(x, gy + (this.standard ? 3.2 : 3.4) * s + 0.03, z));
      if (!pr.visible) {
        st.badge.style.display = 'none';
        continue;
      }
      st.badge.style.display = '';
      st.badge.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -100%)`;
    }
    for (let i = ringN; i < this.rings.length; i++) this.rings[i].visible = false;
    this.pool.end();
    for (const e of [...this.effects]) {
      e.life += dt;
      const t = e.life / e.max;
      if (t >= 1) {
        this.group.remove(e.sprite);
        e.sprite.material.dispose();
        this.effects.splice(this.effects.indexOf(e), 1);
        continue;
      }
      e.sprite.visible = t >= 0;
      if (t < 0) continue;
      const sz = (0.25 + t * e.grow) * Math.max(1, h / 12);
      e.sprite.scale.set(sz, sz, sz);
      e.sprite.position.y += e.rise * dt * Math.max(1, h / 12);
      e.sprite.material.opacity = 1 - t;
    }
  }

  /** Close up: a block per division — riflemen in ranks, cavalry, guns with their crews, tanks, lorries. */
  private formation(
    st: Stack,
    place: (lx: number, lz: number, key: string, yawExtra?: number, scaleMul?: number) => void,
    m: { soldier: string; rider: string; gun: string; tank: string; lorry: string },
  ) {
    const order: Kind[] = ['tank', 'inf', 'mot', 'cav', 'art'];
    const kinds = [...st.kinds].sort((a, b) => order.indexOf(a) - order.indexOf(b)).slice(0, 6);
    const cols = Math.min(3, kinds.length);
    const bw = 5.2, bd = 5.4;
    kinds.forEach((kind, i) => {
      const col = i % cols, row = Math.floor(i / cols);
      const cx = (col - (cols - 1) / 2) * bw, cz = 2.2 - row * bd;
      const seed = (st.units[i] ?? i) * 2654435761;
      const jit = (n: number) => (((seed >>> n) & 255) / 255 - 0.5) * 0.3;
      switch (kind) {
        case 'inf':
          for (let r = 0; r < 2; r++)
            for (let f = 0; f < 3; f++) place(cx + (f - 1) * 1.25 + jit(f * 3), cz - r * 1.7 + jit(r * 5 + f), `${m.soldier}#${(r + f + i) % 3}`, jit(f + 7) * 0.3);
          break;
        case 'cav':
          place(cx - 1.3, cz, m.rider);
          place(cx + 1.3, cz - 0.8, m.rider, 0.1);
          break;
        case 'art':
          place(cx, cz, m.gun);
          place(cx - 1.4, cz - 1.6, `${m.soldier}#2`);
          place(cx + 1.3, cz - 1.8, `${m.soldier}#0`);
          break;
        case 'tank':
          place(cx, cz, m.tank);
          break;
        case 'mot':
          place(cx, cz + 0.4, m.lorry);
          place(cx - 1.6, cz - 2.2, `${m.soldier}#0`);
          place(cx + 1.4, cz - 2.4, `${m.soldier}#1`);
          break;
      }
    });
  }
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
