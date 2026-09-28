// Small helpers used by scripted events.
import type { GameState, Mods, Tag, UnitType, War } from './types';
import type { Gov, Ideology } from '../data/nations';
import { addModifier, addRel, getRel, log, nowIndex, touchMods } from './util';
import { atWar, isAtWar, sideOf, touchUnits, warsOf } from './query';
import {
  annexNation, createFaction, declareWar, endWar, joinFaction, joinWar, leaveFaction, leaveWar, releaseNation, transferProvince,
  type PeaceTerms,
} from './diplomacy';
import { addPopularity, setGovernment } from './politics';
import { setControl } from './military';

export function P(g: GameState, name: string): number {
  const p = g.provinces.find((x) => x.name === name);
  if (!p) throw new Error(`No province named ${name}`);
  return p.id;
}

export function owns(g: GameState, tag: Tag, name: string) {
  return g.provinces[P(g, name)].owner === tag;
}

export function controls(g: GameState, tag: Tag, name: string) {
  return g.provinces[P(g, name)].controller === tag;
}

export function exists(g: GameState, tag: Tag) {
  return !!g.nations[tag]?.alive;
}

export const fx = {
  money: (g: GameState, tag: Tag, v: number) => g.nations[tag] && (g.nations[tag].money += v),
  industry: (g: GameState, tag: Tag, v: number) => g.nations[tag] && (g.nations[tag].industry += v),
  pp: (g: GameState, tag: Tag, v: number) => g.nations[tag] && (g.nations[tag].pp += v),
  manpower: (g: GameState, tag: Tag, v: number) => g.nations[tag] && (g.nations[tag].manpower = Math.max(0, g.nations[tag].manpower + v)),
  stability: (g: GameState, tag: Tag, v: number) => {
    const n = g.nations[tag];
    if (n) n.stability = Math.max(0, Math.min(100, n.stability + v));
  },
  warSupport: (g: GameState, tag: Tag, v: number) => {
    const n = g.nations[tag];
    if (n) n.warSupport = Math.max(0, Math.min(100, n.warSupport + v));
  },
  pop: (g: GameState, tag: Tag, ide: Ideology, v: number) => g.nations[tag] && addPopularity(g.nations[tag], ide, v),
  rel: (g: GameState, a: Tag, b: Tag, v: number) => addRel(g, a, b, v),
  modifier: (g: GameState, tag: Tag, id: string, name: string, months: number, effects: Partial<Mods>) => addModifier(g, tag, id, name, months, effects),
  gov: (g: GameState, tag: Tag, gov: Gov) => setGovernment(g, tag, gov),
  rename: (g: GameState, tag: Tag, name: string, color?: string, adj?: string) => {
    const n = g.nations[tag];
    if (!n) return;
    n.name = name;
    if (color) n.color = color;
    if (adj) n.adj = adj;
    g.flags.mapDirty = 1;
  },
  flag: (g: GameState, key: string, v = 1) => (g.flags[key] = v),
  tech: (g: GameState, tag: Tag, id: string) => {
    const n = g.nations[tag];
    if (n && !n.techs.includes(id)) {
      n.techs.push(id);
      touchMods();
    }
  },
  units: (g: GameState, tag: Tag, prov: string | number, type: UnitType, count: number, str = 100) => {
    const id = typeof prov === 'number' ? prov : P(g, prov);
    for (let i = 0; i < count; i++) {
      const uid = g.nextUnitId++;
      g.units[uid] = { id: uid, owner: tag, type, prov: id, str, moves: 0, entrench: 0, exp: 0.1, path: [] };
    }
    touchUnits();
  },
  transfer: (g: GameState, names: string[], to: Tag, cond?: (owner: Tag) => boolean) => {
    for (const nm of names) {
      const id = P(g, nm);
      if (!cond || cond(g.provinces[id].owner)) transferProvince(g, id, to);
    }
  },
  control: (g: GameState, name: string, tag: Tag) => setControl(g, P(g, name), tag),
  release: (g: GameState, tag: Tag, from?: Tag) => releaseNation(g, tag, from),
  annex: (g: GameState, tag: Tag, by: Tag) => exists(g, tag) && annexNation(g, tag, by),
  war: (g: GameState, a: Tag, b: Tag, opts: Parameters<typeof declareWar>[3] = {}) =>
    exists(g, a) && exists(g, b) && !atWar(g, a, b) ? declareWar(g, a, b, { noPenalty: true, ...opts }) : null,
  join: (g: GameState, war: War | null | undefined, tag: Tag, side: 'A' | 'D') => war && exists(g, tag) && joinWar(g, war, tag, side),
  leaveWar: (g: GameState, war: War | null | undefined, tag: Tag) => war && leaveWar(g, war, tag),
  endWar: (g: GameState, war: War | null | undefined, terms: PeaceTerms = { cede: [], reparations: [], release: [] }) => war && endWar(g, war, terms, 'peace'),
  faction: (g: GameState, leader: Tag, name: string, members: Tag[], color?: string) => {
    if (!exists(g, leader)) return null;
    if (g.nations[leader].faction) leaveFaction(g, leader);
    const id = createFaction(g, leader, name, color);
    for (const m of members) if (m !== leader && exists(g, m)) joinFaction(g, id, m);
    return id;
  },
  joinFactionOf: (g: GameState, tag: Tag, of: Tag) => {
    const f = g.nations[of]?.faction;
    if (f && exists(g, tag)) joinFaction(g, f, tag);
  },
  leaveFaction: (g: GameState, tag: Tag) => leaveFaction(g, tag),
  guarantee: (g: GameState, a: Tag, b: Tag) => {
    const n = g.nations[a];
    if (n && !n.guarantees.includes(b)) n.guarantees.push(b);
  },
  access: (g: GameState, a: Tag, through: Tag) => {
    const n = g.nations[a];
    if (n && !n.access.includes(through)) n.access.push(through);
  },
  revokeAccess: (g: GameState, a: Tag, through: Tag) => {
    const n = g.nations[a];
    if (n) n.access = n.access.filter((t) => t !== through);
  },
  nap: (g: GameState, a: Tag, b: Tag, months: number) => {
    const until = nowIndex(g) + months;
    g.nations[a]?.naps.push({ tag: b, until });
    g.nations[b]?.naps.push({ tag: a, until });
  },
  reparations: (g: GameState, from: Tag, to: Tag, share: number, months: number) => {
    const n = g.nations[from];
    if (n && exists(g, to)) {
      n.reparations.push({ to, share, months });
      log(g, `${n.name} must pay ${Math.round(share * 100)}% of its income to ${g.nations[to].name} for ${Math.round(months / 12)} years.`, 'econ', { tags: [from, to] });
    }
  },
  claim: (g: GameState, tag: Tag, names: string[]) => {
    for (const nm of names) {
      const p = g.provinces[P(g, nm)];
      if (!p.claims.includes(tag) && !p.cores.includes(tag)) p.claims.push(tag);
    }
  },
  core: (g: GameState, tag: Tag, names: string[]) => {
    for (const nm of names) {
      const p = g.provinces[P(g, nm)];
      if (!p.cores.includes(tag)) p.cores.push(tag);
    }
  },
  disbandTo: (g: GameState, tag: Tag, keep: number) => {
    const us = Object.values(g.units).filter((u) => u.owner === tag).sort((a, b) => b.str - a.str);
    for (const u of us.slice(keep)) delete g.units[u.id];
    touchUnits();
  },
  news: (g: GameState, title: string, desc: string) => {
    g.pending.push({ id: g.nextPendingId++, kind: 'notice', title, desc, options: [{ label: 'Noted' }], data: { news: true } });
  },
};

export function warNamed(g: GameState, name: string): War | undefined {
  return g.wars.find((w) => w.name === name);
}

export function warById(g: GameState, id: number | undefined): War | undefined {
  return id == null ? undefined : g.wars.find((w) => w.id === id);
}

export function inWar(g: GameState, war: War | undefined, tag: Tag) {
  return !!war && !!sideOf(war, tag);
}

export { atWar, isAtWar, warsOf, getRel };
