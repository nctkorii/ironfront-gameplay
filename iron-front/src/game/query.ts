import type { GameState, Province, Tag, Unit, War } from './types';
import { LAND_UNITS, SHIPS, AIRCRAFT } from '../data/units';
import { getMods, getRel } from './util';

// ---- unit index --------------------------------------------------------------

let unitsVersion = 1;
let indexVersion = 0;
let indexState: GameState | null = null;
let index = new Map<number, Unit[]>();
export function touchUnits() {
  unitsVersion++;
}

export function unitsIn(g: GameState, prov: number): Unit[] {
  if (indexVersion !== unitsVersion || indexState !== g) {
    index = new Map();
    for (const u of Object.values(g.units)) {
      if (u.transit) continue;
      let l = index.get(u.prov);
      if (!l) index.set(u.prov, (l = []));
      l.push(u);
    }
    indexVersion = unitsVersion;
    indexState = g;
  }
  return index.get(prov) ?? [];
}

export function unitsOf(g: GameState, tag: Tag): Unit[] {
  return Object.values(g.units).filter((u) => u.owner === tag);
}

// ---- wars & alliances ----------------------------------------------------------

export function warsOf(g: GameState, tag: Tag): War[] {
  return g.wars.filter((w) => w.attackers.includes(tag) || w.defenders.includes(tag));
}

export function sideOf(w: War, tag: Tag): 'A' | 'D' | null {
  if (w.attackers.includes(tag)) return 'A';
  if (w.defenders.includes(tag)) return 'D';
  return null;
}

export function atWar(g: GameState, a: Tag, b: Tag): boolean {
  if (a === b) return false;
  for (const w of g.wars) {
    const sa = sideOf(w, a);
    if (!sa) continue;
    const sb = sideOf(w, b);
    if (sb && sb !== sa) return true;
  }
  return false;
}

export function isAtWar(g: GameState, tag: Tag): boolean {
  return g.wars.some((w) => w.attackers.includes(tag) || w.defenders.includes(tag));
}

export function enemiesOf(g: GameState, tag: Tag): Set<Tag> {
  const s = new Set<Tag>();
  for (const w of g.wars) {
    const side = sideOf(w, tag);
    if (!side) continue;
    for (const t of side === 'A' ? w.defenders : w.attackers) s.add(t);
  }
  return s;
}

export function warAllies(g: GameState, tag: Tag): Set<Tag> {
  const s = new Set<Tag>();
  for (const w of g.wars) {
    const side = sideOf(w, tag);
    if (!side) continue;
    for (const t of side === 'A' ? w.attackers : w.defenders) if (t !== tag) s.add(t);
  }
  return s;
}

export function factionOf(g: GameState, tag: Tag) {
  const f = g.nations[tag]?.faction;
  return f ? g.factions.find((x) => x.id === f) ?? null : null;
}

export function sameFaction(g: GameState, a: Tag, b: Tag) {
  const fa = g.nations[a]?.faction;
  return !!fa && fa === g.nations[b]?.faction;
}

/** Can units of `tag` stand in / pass through provinces controlled by `other` without fighting? */
export function friendly(g: GameState, tag: Tag, other: Tag): boolean {
  if (tag === other) return true;
  if (atWar(g, tag, other)) return false;
  if (warAllies(g, tag).has(other)) return true;
  if (sameFaction(g, tag, other)) return true;
  if (g.nations[tag]?.access.includes(other)) return true;
  return false;
}

export function canEnter(g: GameState, tag: Tag, prov: Province): 'move' | 'attack' | null {
  if (friendly(g, tag, prov.controller)) return 'move';
  if (atWar(g, tag, prov.controller)) return 'attack';
  return null;
}

export function ownedProvinces(g: GameState, tag: Tag): Province[] {
  const out: Province[] = [];
  for (let i = 1; i < g.provinces.length; i++) if (g.provinces[i].owner === tag) out.push(g.provinces[i]);
  return out;
}

export function controlledProvinces(g: GameState, tag: Tag): Province[] {
  const out: Province[] = [];
  for (let i = 1; i < g.provinces.length; i++) if (g.provinces[i].controller === tag) out.push(g.provinces[i]);
  return out;
}

export function hostileUnitsIn(g: GameState, tag: Tag, prov: number): Unit[] {
  return unitsIn(g, prov).filter((u) => atWar(g, tag, u.owner));
}

// ---- strength ---------------------------------------------------------------

export function unitPower(u: Unit) {
  const d = LAND_UNITS[u.type];
  return ((d.atk + d.def) / 2) * (u.str / 100);
}

export function armyStrength(g: GameState, tag: Tag): number {
  let s = 0;
  for (const u of Object.values(g.units)) if (u.owner === tag) s += unitPower(u);
  return s;
}

export function divisionCount(g: GameState, tag: Tag): number {
  let c = 0;
  for (const u of Object.values(g.units)) if (u.owner === tag) c++;
  return c;
}

export function navalPower(g: GameState, tag: Tag): number {
  const n = g.nations[tag];
  if (!n) return 0;
  const m = getMods(g, tag);
  let p = 0;
  for (const k of Object.keys(n.navy) as (keyof typeof n.navy)[]) {
    let v = n.navy[k] * SHIPS[k].power;
    if (k === 'bb') v *= 1 + m.naval_bb;
    p += v;
  }
  return p * (1 + m.naval) * (n.flags.oilShortage ? 0.7 : 1);
}

export function airPower(g: GameState, tag: Tag): number {
  const n = g.nations[tag];
  if (!n) return 0;
  const m = getMods(g, tag);
  return (n.air.ftr * AIRCRAFT.ftr.power * (1 + m.air_ftr) + n.air.bmb * AIRCRAFT.bmb.power * (1 + m.air_bmb)) * (n.flags.oilShortage ? 0.7 : 1);
}

export function sideNavalPower(g: GameState, tags: Iterable<Tag>) {
  let s = 0;
  for (const t of tags) s += navalPower(g, t);
  return s;
}

/** True if enemy fleets heavily outgun ours (trade blockaded, transports at risk). */
export function isBlockaded(g: GameState, tag: Tag): boolean {
  const enemies = enemiesOf(g, tag);
  if (!enemies.size) return false;
  const coastal = ownedProvinces(g, tag).some((p) => p.coastal);
  if (!coastal) return false;
  const mine = navalPower(g, tag) + sideNavalPower(g, warAllies(g, tag)) * 0.5;
  const theirs = sideNavalPower(g, enemies);
  return theirs > 20 && theirs > mine * 1.3;
}

export function totalVP(g: GameState, tag: Tag) {
  let v = 0;
  for (let i = 1; i < g.provinces.length; i++) if (g.provinces[i].owner === tag) v += g.provinces[i].vp;
  return v;
}

export function relationWord(v: number) {
  if (v >= 75) return 'Allied';
  if (v >= 40) return 'Friendly';
  if (v >= 10) return 'Cordial';
  if (v > -10) return 'Neutral';
  if (v > -40) return 'Cool';
  if (v > -75) return 'Hostile';
  return 'Enemies';
}

export function opinion(g: GameState, a: Tag, b: Tag) {
  return getRel(g, a, b);
}

export function wrapDist(ax: number, ay: number, bx: number, by: number, W = 4096) {
  let dx = Math.abs(ax - bx);
  if (dx > W / 2) dx = W - dx;
  return Math.hypot(dx, ay - by);
}
