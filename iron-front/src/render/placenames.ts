// Town names and, beneath each, what has been built there: factory level, fortification level, harbour and airfield,
// development, the garrison, and a marker while construction is under way — so a new factory or fort shows on the map
// the moment it is ordered and when it is finished. Foreign towns show only what our intelligence knows (a "?" for
// the unknown); towns hidden to us have no label. A label is the town's click target. Labels declutter: where they
// would overlap, the larger town keeps its label.
import * as THREE from 'three';
import type { Catalog, View } from '../types';
import { nearestCopy, pxToWorld, type MapData } from '../map/world';
import { groundY } from './ground';
import type { MapRenderer } from './MapRenderer';

const ICON = {
  factory: '<svg viewBox="0 0 16 14"><path d="M1 13V6l4 2.5V6l4 2.5V6l4 2.5V2h2v11z" fill="currentColor"/></svg>',
  fort: '<svg viewBox="0 0 16 14"><path d="M8 1l2 3h3l-1 3 2 3h-3l-3 3-3-3H2l2-3-1-3h3z" fill="currentColor"/></svg>',
  city: '<svg viewBox="0 0 16 14"><path d="M1 13V7h3V4h3v3h2V2h4v11z" fill="currentColor"/></svg>',
  build: '<svg viewBox="0 0 16 14"><path d="M2 12l7-7 2 2-7 7H2zM9 5l2-2 3 3-2 2" fill="currentColor"/></svg>',
  port: '<svg viewBox="0 0 16 14"><path d="M8 1v11M5 4h6M2 8c1 4 11 4 12 0" fill="none" stroke="currentColor" stroke-width="1.6"/></svg>',
  air: '<svg viewBox="0 0 16 14"><path d="M15 9L9 7V2.5a1 1 0 00-2 0V7L1 9v1.4l6-1.3v2.6l-1.5 1v1.1L8 13l2.5.8v-1.1l-1.5-1V9.1l6 1.3z" fill="currentColor"/></svg>',
  garrison: '<svg viewBox="0 0 16 14"><path d="M3 13V6h10v7M1 6l7-5 7 5" fill="none" stroke="currentColor" stroke-width="1.5"/></svg>',
  star: '<svg viewBox="0 0 16 16"><path d="M8 1l2 5h5l-4 3 1.6 5L8 11l-4.6 3L5 9 1 6h5z" fill="currentColor"/></svg>',
};

interface Place {
  id: number;
  x: number;
  z: number;
  y: number;
  rank: number;
  html: string;
  el: HTMLDivElement | null;
}

export class PlaceNames {
  private root: HTMLDivElement;
  private places: Place[] = [];
  private pool: HTMLDivElement[] = [];

  private hab: ((id: number, popK: number) => number) | null = null;
  selected = 0;

  constructor(private r: MapRenderer, private map: MapData, overlay: HTMLDivElement, private onPick?: (id: number, ev: MouseEvent) => void) {
    this.root = document.createElement('div');
    this.root.className = 'place-names';
    overlay.appendChild(this.root);
    this.root.addEventListener('pointerdown', (e) => { if ((e.target as HTMLElement).closest('.pn')) e.stopPropagation(); });
    this.root.addEventListener('click', (e) => {
      const el = (e.target as HTMLElement).closest('.pn') as HTMLDivElement | null;
      if (el && this.onPick) { e.stopPropagation(); this.onPick(+el.dataset.id!, e); }
    });
    this.root.addEventListener('contextmenu', (e) => {
      const el = (e.target as HTMLElement).closest('.pn') as HTMLDivElement | null;
      if (el && this.onPick) { e.preventDefault(); e.stopPropagation(); this.onPick(-+el.dataset.id!, e); }
    });
  }

  /** Towns that cannot stand (open desert, ice) get no label unless something is there. */
  setHabitability(f: (id: number, popK: number) => number) { this.hab = f; }

  update(v: View, cat: Catalog) {
    const capitals = new Set(Object.values(v.nations).filter((n) => n.alive).map((n) => n.capital));
    const cityVis = v.city ?? '';
    const garrisons = new Map<number, number>();
    for (const u of v.units) if (u.city && !u.transit) garrisons.set(u.prov, (garrisons.get(u.prov) ?? 0) + 1);
    const bases = new Set((v.wings ?? []).map((w) => w.base));
    const building = new Map<number, string[]>();
    for (const c of v.me?.constructions ?? []) {
      let l = building.get(c.prov);
      if (!l) building.set(c.prov, (l = []));
      l.push(`${c.kind === 'Factory' ? 'factory' : c.kind === 'Fort' ? 'fortifications' : 'urban development'} (${Math.max(0, Math.ceil(c.months))} mo)`);
    }
    this.places = [];
    for (let id = 1; id < v.prov.length; id++) {
      const row = v.prov[id];
      const gp = this.map.provinces[id];
      const def = cat.provinces[id];
      if (!row || !gp || !gp.area || !def) continue;
      const [owner, , popK, dev, ind, fort, , port, airfield] = row;
      const vis = +(cityVis[id] ?? '3');
      if (vis === 0) continue;
      const hab = this.hab ? this.hab(id, popK) : 3;
      if (hab === 0 && !(fort > 0) && owner !== v.player) continue;
      const [x, z] = pxToWorld(gp.seedX, gp.seedY);
      const cap = capitals.has(id);
      const icons: string[] = [];
      const known = vis >= 3;
      if (ind > 0) icons.push(`<i class="pi pi-factory${known ? '' : ' est'}" title="Factory level ${ind}${known ? '' : ' (as last reported)'}">${ICON.factory}<b>${ind}</b></i>`);
      else if (ind < 0 && vis >= 1 && owner !== v.player) icons.push(`<i class="pi pi-factory unknown" title="Industry unknown — reconnaissance needed">${ICON.factory}<b>?</b></i>`);
      if (fort > 0) icons.push(`<i class="pi pi-fort" title="Fortifications level ${fort}">${ICON.fort}<b>${fort}</b></i>`);
      if (port > 0 && vis >= 1) icons.push(`<i class="pi pi-port" title="${port >= 3 ? 'Major naval base' : port === 2 ? 'Naval base' : 'Harbour'}">${ICON.port}<b>${port}</b></i>`);
      if (airfield > 0 && !bases.has(id)) icons.push(`<i class="pi pi-air" title="Airfield level ${airfield}">${ICON.air}<b>${airfield}</b></i>`);
      if (dev >= 5 && vis >= 2) icons.push(`<i class="pi pi-city" title="Development ${dev}">${ICON.city}<b>${dev}</b></i>`);
      const g = garrisons.get(id);
      if (g) icons.push(`<i class="pi pi-garrison" title="${g} division${g === 1 ? '' : 's'} garrisoned in the town">${ICON.garrison}<b>${g}</b></i>`);
      if (bases.has(id)) icons.push(`<i class="pi pi-air" title="Air wings based here">${ICON.air}</i>`);
      const b = building.get(id);
      if (b) icons.push(`<i class="pi pi-build" title="Building ${b.join(', ')}">${ICON.build}</i>`);
      const html = `<span class="pn-name${cap ? ' cap' : ''}${hab <= 1 ? ' post' : ''}">${cap ? ICON.star : ''}${def.name}</span>${icons.length ? `<span class="pn-icons">${icons.join('')}</span>` : ''}`;
      this.places.push({ id, x, z, y: groundY(gp.seedX, gp.seedY), rank: (cap ? 100 : 0) + def.vp * 3 + dev * 2 + Math.log2(1 + popK), html, el: null });
    }
    this.places.sort((a, b) => b.rank - a.rank);
  }

  frame(h: number, townScale: number) {
    if (h > 46) {
      this.root.style.display = 'none';
      return;
    }
    this.root.style.display = '';
    this.root.classList.toggle('icons', h < 30);
    const cam = this.r.rig.target;
    const w = this.root.clientWidth || window.innerWidth, hh = this.root.clientHeight || window.innerHeight;
    const taken: { x: number; y: number }[] = [];
    let n = 0;
    const v3 = new THREE.Vector3();
    const minGap = h < 12 ? 70 : 90;
    for (const p of this.places) {
      const x = nearestCopy(p.x, cam.x);
      if (Math.abs(x - cam.x) > h * 1.6 + 4 || Math.abs(p.z - cam.y) > h * 1.4 + 4) continue;
      // below the town, so the name never hides its buildings
      const s = this.r.project(v3.set(x, p.y, p.z + townScale * 28));
      if (!s.visible || s.x < -80 || s.x > w + 80 || s.y < -20 || s.y > hh + 40) continue;
      if (taken.some((t) => Math.abs(t.x - s.x) < minGap && Math.abs(t.y - s.y) < 22)) continue;
      taken.push({ x: s.x, y: s.y });
      let el = this.pool[n];
      if (!el) {
        el = document.createElement('div');
        el.className = 'pn';
        this.root.appendChild(el);
        this.pool.push(el);
      }
      if (el.dataset.id !== String(p.id) || el.dataset.html !== p.html) {
        el.innerHTML = p.html;
        el.dataset.id = String(p.id);
        el.dataset.html = p.html;
      }
      el.style.display = '';
      el.classList.toggle('selected', p.id === this.selected);
      el.style.transform = `translate(${Math.round(s.x)}px, ${Math.round(s.y)}px) translate(-50%, 0)`;
      el.style.opacity = String(Math.min(1, (46 - h) / 10));
      if (++n > 140) break;
    }
    for (let i = n; i < this.pool.length; i++) this.pool[i].style.display = 'none';
  }
}
