// Town names and, beneath each, what has been built there: factory level, fortification level, development, and a
// marker while construction is under way — so a new factory or fort shows on the map the moment it is ordered and
// when it is finished. Labels declutter: where they would overlap, the larger town keeps its label.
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

  constructor(private r: MapRenderer, private map: MapData, overlay: HTMLDivElement) {
    this.root = document.createElement('div');
    this.root.className = 'place-names';
    overlay.appendChild(this.root);
  }

  update(v: View, cat: Catalog) {
    const capitals = new Set(Object.values(v.nations).filter((n) => n.alive).map((n) => n.capital));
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
      const [, , popK, dev, ind, fort] = row;
      const [x, z] = pxToWorld(gp.seedX, gp.seedY);
      const cap = capitals.has(id);
      const icons: string[] = [];
      if (ind > 0) icons.push(`<i class="pi pi-factory" title="Factory level ${ind}">${ICON.factory}<b>${ind}</b></i>`);
      if (fort > 0) icons.push(`<i class="pi pi-fort" title="Fortifications level ${fort}">${ICON.fort}<b>${fort}</b></i>`);
      if (dev >= 5) icons.push(`<i class="pi pi-city" title="Development ${dev}">${ICON.city}<b>${dev}</b></i>`);
      const b = building.get(id);
      if (b) icons.push(`<i class="pi pi-build" title="Building ${b.join(', ')}">${ICON.build}</i>`);
      const html = `<span class="pn-name${cap ? ' cap' : ''}">${cap ? ICON.star : ''}${def.name}</span>${icons.length ? `<span class="pn-icons">${icons.join('')}</span>` : ''}`;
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
      el.style.transform = `translate(${Math.round(s.x)}px, ${Math.round(s.y)}px) translate(-50%, 0)`;
      el.style.opacity = String(Math.min(1, (46 - h) / 10));
      if (++n > 140) break;
    }
    for (let i = n; i < this.pool.length; i++) this.pool[i].style.display = 'none';
  }
}
