import type { GameState, Nation, Tag } from './types';
import type { Gov, Ideology } from '../data/nations';
import { LAW_BY_ID } from '../data/laws';
import { GOV_IDEOLOGY, GOV_NAMES, IDEOLOGY_NAMES, clamp, getMods, log, rand, touchMods } from './util';
import { isAtWar, warsOf } from './query';

export function govBaseStability(g: GameState, gov: Gov) {
  const y = g.date.y;
  switch (gov) {
    case 'absolute_monarchy':
      return 58 - clamp((y - 1905) * 0.7, 0, 28);
    case 'constitutional_monarchy':
      return 62;
    case 'republic':
      return 60;
    case 'communist':
      return 52;
    case 'fascist':
      return 56;
  }
}

export function occupiedCoreShare(g: GameState, tag: Tag) {
  let total = 0, lost = 0;
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.owner !== tag || !p.cores.includes(tag)) continue;
    const w = p.vp + 1;
    total += w;
    if (p.controller !== tag) lost += w;
  }
  return total ? lost / total : 0;
}

export function hasLostCores(g: GameState, tag: Tag) {
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.owner !== tag && p.cores.includes(tag) && p.vp >= 1) return true;
  }
  return false;
}

export interface PoliticsBreakdown {
  stability: [string, number][];
  warSupport: [string, number][];
}

export function politicsBreakdown(g: GameState, tag: Tag): PoliticsBreakdown {
  const n = g.nations[tag];
  const mods = getMods(g, tag);
  const ruling = GOV_IDEOLOGY[n.gov];
  const occ = occupiedCoreShare(g, tag);
  const wars = warsOf(g, tag);
  const defensive = wars.some((w) => w.defenders.includes(tag));
  const lost = hasLostCores(g, tag);
  const stab: [string, number][] = [
    [GOV_NAMES[n.gov], govBaseStability(g, n.gov)],
    ['Laws, technology & modifiers', mods.stability],
    [`${IDEOLOGY_NAMES[ruling]} support`, (n.pop[ruling] - 45) * 0.2],
  ];
  if (n.warExhaustion > 0.5) stab.push(['War exhaustion', -n.warExhaustion * 0.5]);
  if (occ > 0) stab.push(['Occupied homeland', -occ * 40]);
  if (n.flags.debt) stab.push(['National debt', -15]);
  if (n.reparations.length) stab.push(['Paying reparations', -8]);
  const ws: [string, number][] = [
    ['Base', 20],
    ['Nationalist support', n.pop.nat * 0.35],
    ['Laws, government & modifiers', mods.warSupport],
  ];
  if (wars.length) ws.push([defensive ? 'Defending the homeland' : 'At war', defensive ? 25 : 12]);
  if (n.warExhaustion > 0.5) ws.push(['War exhaustion', -n.warExhaustion * 0.7]);
  if (lost) ws.push(['Lost territories', 10]);
  return { stability: stab, warSupport: ws };
}

export function monthlyPolitics(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  const b = politicsBreakdown(g, tag);
  const st = clamp(b.stability.reduce((s, [, v]) => s + v, 0), 0, 100);
  const wt = clamp(b.warSupport.reduce((s, [, v]) => s + v, 0), 0, 100);
  n.last.stabilityTarget = st;
  n.last.warSupportTarget = wt;
  n.stability = clamp(n.stability + (st - n.stability) * 0.1, 0, 100);
  n.warSupport = clamp(n.warSupport + (wt - n.warSupport) * 0.12, 0, 100);
  if (isAtWar(g, tag)) n.warExhaustion = clamp(n.warExhaustion + 0.2, 0, 100);
  else n.warExhaustion *= 0.9;

  driftIdeology(g, n);

  // revolutions
  if (n.stability < 22 && !n.flags.revolution_cooldown && g.date.y >= 1905) {
    const ruling = GOV_IDEOLOGY[n.gov];
    let best: Ideology | null = null;
    for (const k of ['lib', 'con', 'soc', 'nat'] as Ideology[]) {
      if (k === ruling) continue;
      if (n.pop[k] >= 40 && (!best || n.pop[k] > n.pop[best])) best = k;
    }
    if (best && rand(g) < 0.2) revolution(g, tag, best);
  }
  if (n.flags.revolution_cooldown) n.flags.revolution_cooldown--;
}

function driftIdeology(g: GameState, n: Nation) {
  const y = g.date.y;
  const d: Record<Ideology, number> = { lib: 0, con: 0, soc: 0, nat: 0 };
  // socialism needs an industrial working class
  const industrial = Math.min(1, n.last.industryDelta / (Math.max(1, corePopOf(g, n.tag)) * 0.6 + 5));
  d.soc += (0.02 + (n.stability < 40 ? (40 - n.stability) * 0.01 : 0) + (n.warExhaustion > 25 ? 0.1 : 0) + (g.flags.depression ? 0.12 : 0)) * (0.15 + industrial);
  d.nat += (n.reparations.length ? 0.25 : 0) + (hasLostCores(g, n.tag) ? 0.05 : 0) + (g.flags.depression ? 0.1 : 0) + (y >= 1919 ? 0.02 : 0);
  if ((n.gov === 'republic' || n.gov === 'constitutional_monarchy') && n.stability > 55) d.lib += 0.07;
  if (n.gov === 'absolute_monarchy') d.con += 0.03;
  if (y > 1910) d.con -= 0.04;
  const ruling = GOV_IDEOLOGY[n.gov];
  d[ruling] += 0.06 * (n.stability / 50);
  for (const k of Object.keys(d) as Ideology[]) n.pop[k] = Math.max(1, n.pop[k] + d[k]);
  normalizePop(n);
}

function corePopOf(g: GameState, tag: Tag) {
  let s = 0;
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.owner === tag && p.cores.includes(tag)) s += p.pop;
  }
  return s;
}

export function normalizePop(n: Nation) {
  const sum = n.pop.lib + n.pop.con + n.pop.soc + n.pop.nat;
  for (const k of Object.keys(n.pop) as Ideology[]) n.pop[k] = (n.pop[k] / sum) * 100;
}

export function addPopularity(n: Nation, ide: Ideology, amount: number) {
  n.pop[ide] = Math.max(1, n.pop[ide] + amount);
  normalizePop(n);
}

const SPECIAL_NAMES: Record<string, Partial<Record<Gov, string>>> = {
  RUS: { communist: 'Soviet Union', republic: 'Russian Republic' },
  GER: { fascist: 'German Reich', republic: 'Weimar Republic', communist: 'German Soviet Republic' },
  CHI: { republic: 'Republic of China', communist: "People's Republic of China" },
  ITA: { fascist: 'Kingdom of Italy', republic: 'Italian Republic', communist: 'Italian Soviet Republic' },
  AUH: { republic: 'Danubian Republic' },
  OTT: { republic: 'Turkey' },
  JAP: { fascist: 'Empire of Japan' },
  HUN: { communist: 'Hungarian Soviet Republic' },
  SPA: { republic: 'Spanish Republic', fascist: 'Spanish State' },
};

export const GOV_COLORS: Partial<Record<Gov, Record<string, string>>> = {
  communist: { RUS: '#a11f24', CHI: '#b8322a' },
};

export function setGovernment(g: GameState, tag: Tag, gov: Gov, opts: { rename?: boolean; silent?: boolean } = {}) {
  const n = g.nations[tag];
  if (!n || n.gov === gov) return;
  const old = n.gov;
  n.gov = gov;
  const ide = GOV_IDEOLOGY[gov];
  if (n.pop[ide] < 35) addPopularity(n, ide, 35 - n.pop[ide]);
  if (gov === 'communist') {
    n.laws.society = 'repression';
    n.laws.trade = 'autarky';
    n.laws.economy = 'partial_mob';
  } else if (gov === 'fascist') {
    n.laws.society = 'propaganda';
    n.laws.economy = n.laws.economy === 'laissez_faire' ? 'mixed' : n.laws.economy;
  } else if (gov === 'republic' && (n.laws.society === 'repression' || n.laws.society === 'propaganda')) {
    n.laws.society = 'liberal';
  }
  if (n.laws.society === 'repression' && (gov === 'republic' || gov === 'constitutional_monarchy')) n.laws.society = 'traditional';
  if (n.laws.trade === 'autarky' && gov !== 'communist' && gov !== 'fascist') n.laws.trade = 'protectionism';
  if (opts.rename !== false) {
    const special = SPECIAL_NAMES[tag]?.[gov];
    if (special) n.name = special;
    const c = GOV_COLORS[gov]?.[tag];
    if (c) n.color = c;
  }
  // ideological break-ups
  if (n.faction) {
    const f = g.factions.find((x) => x.id === n.faction);
    if (f) {
      const leader = g.nations[f.leader];
      const clash = (gov === 'communist') !== (leader.gov === 'communist') || (gov === 'fascist') !== (leader.gov === 'fascist');
      if (clash && f.leader !== tag) {
        f.members = f.members.filter((m) => m !== tag);
        n.faction = null;
        log(g, `${n.name} leaves the ${f.name} after its change of government.`, 'diplo', { tags: [tag] });
      }
    }
  }
  touchMods();
  g.flags.mapDirty = 1;
  if (!opts.silent) log(g, `${n.name}: the ${GOV_NAMES[old]} gives way to a ${GOV_NAMES[gov]}.`, 'event', { tags: [tag] });
}

export function revolution(g: GameState, tag: Tag, ide: Ideology) {
  const n = g.nations[tag];
  const y = g.date.y;
  const gov: Gov =
    ide === 'soc' ? 'communist' :
    ide === 'nat' ? (y >= 1920 ? 'fascist' : n.gov === 'absolute_monarchy' ? 'constitutional_monarchy' : 'republic') :
    ide === 'lib' ? 'republic' :
    n.gov === 'republic' ? 'constitutional_monarchy' : 'absolute_monarchy';
  if (gov === n.gov) {
    addPopularity(n, GOV_IDEOLOGY[gov], 10);
    return;
  }
  const oldName = n.name;
  setGovernment(g, tag, gov, { silent: true });
  addPopularity(n, ide, 15);
  n.stability = 45;
  n.warSupport = Math.max(20, n.warSupport - 15);
  n.flags.revolution_cooldown = 36;
  log(g, `Revolution in ${oldName}! A ${GOV_NAMES[gov]} seizes power.`, 'event', { tags: [tag] });
  if (tag === g.player) {
    g.pending.push({
      id: g.nextPendingId++, kind: 'notice', title: 'Revolution!',
      desc: `Years of instability have boiled over. The old order has fallen and a ${GOV_NAMES[gov]} now rules ${n.name}. Laws have been rewritten to suit the new regime.`,
      options: [{ label: 'A new era begins' }],
    });
  }
}

// ---- laws ---------------------------------------------------------------------------

export function lawChangeCost(n: Nation, lawId: string) {
  return LAW_BY_ID[lawId]?.cost ?? 50;
}

export function canChangeLaw(g: GameState, tag: Tag, lawId: string): string | null {
  const n = g.nations[tag];
  const l = LAW_BY_ID[lawId];
  if (!l) return 'Unknown law';
  if (n.laws[l.cat] === lawId) return 'Already in force';
  const reason = l.req?.(n, g, isAtWar(g, tag));
  if (reason) return reason;
  const cost = lawChangeCost(n, lawId);
  if (n.pp < cost) return `Needs ${cost} political power`;
  return null;
}

export function changeLaw(g: GameState, tag: Tag, lawId: string): boolean {
  if (canChangeLaw(g, tag, lawId)) return false;
  const n = g.nations[tag];
  const l = LAW_BY_ID[lawId];
  n.pp -= lawChangeCost(n, lawId);
  n.laws[l.cat] = lawId;
  touchMods();
  if (tag === g.player) log(g, `New law enacted: ${l.name}.`, 'info', { tags: [tag] });
  return true;
}

/** Laws that become illegal (e.g. total war after peace) are reverted. */
export function validateLaws(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  const atWar = isAtWar(g, tag);
  const fallback: Record<string, string> = { conscription: 'limited', economy: 'mixed', trade: 'export_focus', society: 'traditional' };
  for (const cat of Object.keys(n.laws) as (keyof Nation['laws'])[]) {
    const l = LAW_BY_ID[n.laws[cat]];
    if (!l?.req) continue;
    const reason = l.req(n, g, atWar);
    if (reason && !(atWar === false && n.warSupport >= 50 && cat === 'conscription')) {
      n.laws[cat] = fallback[cat];
      touchMods();
      if (tag === g.player) log(g, `${l.name} is no longer sustainable and has been repealed.`, 'bad', { tags: [tag] });
    }
  }
}
