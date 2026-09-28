import type { GameDate, GameState, LogEntry, Mods, Nation, Tag } from './types';
import { TECH_BY_ID } from '../data/techs';
import { LAW_BY_ID } from '../data/laws';

export const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
export const MONTHS_LONG = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

export function rand(g: GameState): number {
  let a = (g.rng + 0x6d2b79f5) | 0;
  g.rng = a;
  let t = Math.imul(a ^ (a >>> 15), 1 | a);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}

export function randRange(g: GameState, a: number, b: number) {
  return a + (b - a) * rand(g);
}

export function pick<T>(g: GameState, arr: T[]): T {
  return arr[Math.floor(rand(g) * arr.length)];
}

export function shuffle<T>(g: GameState, arr: T[]): T[] {
  for (let i = arr.length - 1; i > 0; i--) {
    const j = Math.floor(rand(g) * (i + 1));
    [arr[i], arr[j]] = [arr[j], arr[i]];
  }
  return arr;
}

export const monthIndex = (d: GameDate) => (d.y - 1900) * 12 + (d.m - 1);
export const nowIndex = (g: GameState) => monthIndex(g.date);
export const fmtDate = (d: GameDate) => `${MONTHS[d.m - 1]} ${d.y}`;
export const fmtDateLong = (d: GameDate) => `${MONTHS_LONG[d.m - 1]} ${d.y}`;

export const clamp = (v: number, lo: number, hi: number) => (v < lo ? lo : v > hi ? hi : v);

export function relKey(a: Tag, b: Tag) {
  return a < b ? `${a}|${b}` : `${b}|${a}`;
}
export function getRel(g: GameState, a: Tag, b: Tag): number {
  return g.relations[relKey(a, b)] ?? 0;
}
export function setRel(g: GameState, a: Tag, b: Tag, v: number) {
  if (a === b) return;
  g.relations[relKey(a, b)] = clamp(Math.round(v), -100, 100);
}
export function addRel(g: GameState, a: Tag, b: Tag, d: number) {
  setRel(g, a, b, getRel(g, a, b) + d);
}

export function log(g: GameState, text: string, kind: LogEntry['kind'] = 'info', extra: Partial<LogEntry> = {}) {
  g.log.push({ turn: g.turn, date: { ...g.date }, text, kind, ...extra });
  if (g.log.length > 400) g.log.splice(0, g.log.length - 400);
}

export function alive(g: GameState): Nation[] {
  return Object.values(g.nations).filter((n) => n.alive);
}

export function nationName(g: GameState, tag: Tag) {
  return g.nations[tag]?.name ?? tag;
}

// ---- modifiers ---------------------------------------------------------------

const EMPTY_MODS: Mods = {
  industry: 0, money: 0, research: 0, manpower: 0, construction: 0, stability: 0, warSupport: 0, pp: 0, oil: 0,
  atk: 0, def: 0, atk_inf: 0, def_inf: 0, atk_cav: 0, atk_art: 0, def_art: 0, atk_tank: 0, def_tank: 0, atk_mot: 0, def_mot: 0,
  entrench: 0, breakthrough: 0, naval_bb: 0, naval: 0, air_ftr: 0, air_bmb: 0,
};

export const GOV_EFFECTS: Record<string, Partial<Mods>> = {
  absolute_monarchy: { pp: 0.5, research: -0.1, warSupport: 5 },
  constitutional_monarchy: { money: 0.05 },
  republic: { money: 0.1, research: 0.1 },
  communist: { industry: 0.15, money: -0.1, pp: 1 },
  fascist: { industry: 0.1, warSupport: 20, pp: 1 },
};

export const GOV_NAMES: Record<string, string> = {
  absolute_monarchy: 'Absolute Monarchy',
  constitutional_monarchy: 'Constitutional Monarchy',
  republic: 'Democratic Republic',
  communist: 'Communist State',
  fascist: 'Fascist Regime',
};

export const IDEOLOGY_NAMES: Record<string, string> = {
  lib: 'Liberal', con: 'Conservative', soc: 'Socialist', nat: 'Nationalist',
};

export const GOV_IDEOLOGY: Record<string, 'lib' | 'con' | 'soc' | 'nat'> = {
  absolute_monarchy: 'con',
  constitutional_monarchy: 'con',
  republic: 'lib',
  communist: 'soc',
  fascist: 'nat',
};

let modsVersion = 1;
const modsCache = new Map<Tag, { v: number; mods: Mods }>();
export function touchMods() {
  modsVersion++;
}

export function getMods(g: GameState, tag: Tag): Mods {
  const c = modsCache.get(tag);
  if (c && c.v === modsVersion) return c.mods;
  const n = g.nations[tag];
  const m: Mods = { ...EMPTY_MODS };
  const add = (e: Partial<Mods>) => {
    for (const k in e) (m as any)[k] += (e as any)[k];
  };
  if (n) {
    for (const t of n.techs) {
      const def = TECH_BY_ID[t];
      if (def) add(def.effects);
    }
    for (const lawId of Object.values(n.laws)) {
      const l = LAW_BY_ID[lawId];
      if (l) add(l.effects);
    }
    add(GOV_EFFECTS[n.gov] || {});
    for (const mod of n.modifiers) add(mod.effects);
  }
  modsCache.set(tag, { v: modsVersion, mods: m });
  return m;
}

export function hasTech(n: Nation, id: string) {
  return n.techs.includes(id);
}

export function addModifier(g: GameState, tag: Tag, id: string, name: string, months: number, effects: Partial<Mods>) {
  const n = g.nations[tag];
  if (!n) return;
  n.modifiers = n.modifiers.filter((m) => m.id !== id);
  n.modifiers.push({ id, name, months, effects });
  touchMods();
}

export function removeModifier(g: GameState, tag: Tag, id: string) {
  const n = g.nations[tag];
  if (!n) return;
  n.modifiers = n.modifiers.filter((m) => m.id !== id);
  touchMods();
}

export function fmtMoney(v: number) {
  const a = Math.abs(v);
  const s = a >= 1000 ? (a / 1000).toFixed(1) + 'k' : a >= 100 ? a.toFixed(0) : a.toFixed(1);
  return (v < 0 ? '-' : '') + s;
}

export function fmtManpower(k: number) {
  if (k >= 1000) return (k / 1000).toFixed(2) + 'M';
  return Math.round(k) + 'k';
}

export function signed(v: number, digits = 1) {
  return (v >= 0 ? '+' : '') + v.toFixed(digits);
}
