import type { ConstructionKind, GameState, Nation, Tag, UnitType } from './types';
import { LAND_UNITS, SHIPS, AIRCRAFT, buildCost } from '../data/units';
import { LAW_BY_ID } from '../data/laws';
import { TECH_BY_ID, TECHS } from '../data/techs';
import { clamp, getMods, hasTech, log, touchMods } from './util';
import { isAtWar, isBlockaded, touchUnits, unitsOf } from './query';

export interface EconomyReport {
  tax: number;
  occupationTax: number;
  gold: number;
  income: number;
  upkeep: number;
  oilProd: number;
  oilUse: number;
  oilImportCost: number;
  oilShortage: boolean;
  reparationsOut: number;
  industry: number; // industry points / month
  factories: number;
  manpowerMax: number;
  manpowerCap: number; // max minus men in service
  manpowerRegen: number;
  research: number;
  pp: number;
  blockaded: boolean;
  resourceNote: string;
  net: number;
}

export function resourceActive(p: { res: string | null; resYear: number }, year: number) {
  return !!p.res && year >= p.resYear;
}

export function computeEconomy(g: GameState, tag: Tag): EconomyReport {
  const n = g.nations[tag];
  const mods = getMods(g, tag);
  const year = g.date.y;
  let tax = 0, occupationTax = 0, gold = 0, oil = 0, coal = 0, iron = 0, factories = 0;
  let corePop = 0, colPop = 0, devSum = 0;
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.controller !== tag) continue;
    const base = 0.08 * Math.pow(p.dev, 1.5) * (0.4 + Math.sqrt(p.pop));
    if (p.owner !== tag) {
      occupationTax += base * 0.25;
      continue;
    }
    const core = p.cores.includes(tag);
    tax += base * (core ? 1 : p.colony ? 0.5 : 0.35);
    factories += p.ind * (core ? 1 : 0.6);
    if (resourceActive(p, year)) {
      if (p.res === 'gold') gold += 2;
      else if (p.res === 'oil') oil += 3 + p.dev * 0.3;
      else if (p.res === 'coal') coal++;
      else if (p.res === 'iron') iron++;
    }
    if (core) {
      corePop += p.pop;
      devSum += Math.pow(p.dev, 1.3);
    } else colPop += p.pop;
  }

  const blockaded = isBlockaded(g, tag);
  const stabF = 0.7 + (0.6 * n.stability) / 100;
  let income = (tax * n.admin + occupationTax) * (1 + mods.money) * stabF;
  if (blockaded) income *= 0.75;
  income += gold;

  // upkeep
  let upkeep = 0, oilUse = 0, inService = 0;
  for (const u of unitsOf(g, tag)) {
    const d = LAND_UNITS[u.type];
    upkeep += d.upkeep;
    oilUse += d.oil;
    inService += (d.manpower * u.str) / 100;
  }
  for (const k of Object.keys(n.navy) as (keyof typeof SHIPS)[]) {
    upkeep += n.navy[k] * SHIPS[k].upkeep;
    oilUse += n.navy[k] * SHIPS[k].oil * (year >= 1912 || k !== 'bb' ? 1 : 0);
  }
  for (const k of Object.keys(n.air) as (keyof typeof AIRCRAFT)[]) {
    upkeep += n.air[k] * AIRCRAFT[k].upkeep;
    oilUse += n.air[k] * AIRCRAFT[k].oil;
  }

  // industry
  const imports = !blockaded && n.laws.trade !== 'autarky';
  let resF = 1 + Math.min(0.2, (coal + iron) * 0.02);
  let resourceNote = '';
  if (factories > 10 && (coal === 0 || iron === 0)) {
    const miss = (coal === 0 ? 1 : 0) + (iron === 0 ? 1 : 0);
    const pen = imports ? 0.03 * miss : 0.12 * miss;
    resF -= pen;
    resourceNote = `Missing ${coal === 0 ? 'coal' : ''}${miss === 2 ? ' & ' : ''}${iron === 0 ? 'iron' : ''} (${Math.round(pen * 100)}% industry${imports ? ', imported' : ''})`;
  }
  const industry = factories * 0.3 * Math.max(0.2, 1 + mods.industry) * resF * (0.8 + (0.4 * n.stability) / 100);

  const oilProd = oil + (mods.oil > 0 ? factories * mods.oil : 0);
  const deficit = Math.max(0, oilUse - oilProd);
  let oilImportCost = 0;
  let oilShortage = false;
  if (deficit > 0.01) {
    if (imports) oilImportCost = deficit * 1.5;
    else oilShortage = true;
  }

  const reparationsOut = n.reparations.reduce((s, r) => s + r.share, 0) * Math.max(0, income);

  const law = LAW_BY_ID[n.laws.conscription];
  const rate = (law?.conscription ?? 0.03) * (1 + mods.manpower);
  const manpowerMax = (corePop * rate + colPop * rate * 0.1) * 1000;
  const manpowerCap = Math.max(0, manpowerMax - inService);

  const research = (1 + devSum / 60) * Math.max(0.2, 1 + mods.research) * (0.5 + n.admin * 0.5);
  const pp = 1.5 + mods.pp + (n.stability - 50) / 100;

  const net = income - upkeep - oilImportCost - reparationsOut;
  return {
    tax: tax * n.admin, occupationTax, gold, income, upkeep, oilProd, oilUse, oilImportCost, oilShortage, reparationsOut,
    industry, factories, manpowerMax, manpowerCap, manpowerRegen: manpowerMax * 0.02, research, pp, blockaded, resourceNote, net,
  };
}

export function initEconomy(g: GameState) {
  for (const n of Object.values(g.nations)) {
    if (!n.alive) continue;
    const e = computeEconomy(g, n.tag);
    n.money = 40 + Math.max(0, e.income) * 8;
    n.industry = e.industry * 4;
    n.manpower = e.manpowerCap * 0.5;
    snapshot(n, e);
  }
}

function snapshot(n: Nation, e: EconomyReport) {
  n.last.tax = e.income;
  n.last.gold = e.gold;
  n.last.upkeep = e.upkeep;
  n.last.reparationsOut = e.reparationsOut;
  n.last.moneyDelta = e.net;
  n.last.industryDelta = e.industry;
  n.last.research = e.research;
  n.last.oilProd = e.oilProd;
  n.last.oilUse = e.oilUse;
  n.last.manpowerMax = e.manpowerMax;
  n.last.ppDelta = e.pp;
  n.last.blockade = e.blockaded ? 1 : 0;
}

// ---- monthly tick --------------------------------------------------------------

export function monthlyEconomy(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  const e = computeEconomy(g, tag);
  snapshot(n, e);

  n.money += e.net;
  for (const r of n.reparations) {
    const pay = r.share * Math.max(0, e.income);
    const to = g.nations[r.to];
    if (to?.alive) {
      to.money += pay;
      to.last.reparationsIn = (to.last.reparationsIn || 0) + pay;
    }
    r.months--;
  }
  const before = n.reparations.length;
  n.reparations = n.reparations.filter((r) => r.months > 0);
  if (before && !n.reparations.length) log(g, `${n.name} has finished paying reparations.`, 'econ', { tags: [tag] });

  n.industry += e.industry;
  // full warehouses: surplus output is exported
  const cap = industryCap(e.industry);
  if (n.industry > cap) {
    const surplus = n.industry - cap;
    n.industry = cap;
    n.money += surplus * EXPORT_RATE;
    n.last.construction = surplus * EXPORT_RATE;
  } else n.last.construction = 0;
  n.pp = Math.min(999, n.pp + e.pp);
  const prevOil = !!n.flags.oilShortage;
  n.flags.oilShortage = e.oilShortage ? 1 : 0;
  if (e.oilShortage && !prevOil && tag === g.player) log(g, 'Oil shortage! Motorised units, aircraft and fleets fight at reduced strength.', 'bad', { tags: [tag] });

  // manpower
  if (n.manpower < e.manpowerCap) n.manpower = Math.min(e.manpowerCap, n.manpower + e.manpowerRegen);
  else n.manpower = Math.max(e.manpowerCap, n.manpower - e.manpowerRegen * 2);
  n.last.manpowerDelta = e.manpowerRegen;

  // debt
  if (n.money < 0) {
    n.flags.debt = 1;
    n.stability -= 1;
  } else n.flags.debt = 0;

  // reinforce units in supply
  for (const u of unitsOf(g, tag)) {
    if (u.str >= 100 || u.transit) continue;
    if (u.oos) continue;
    const need = Math.min(100 - u.str, 20);
    const mp = (need / 100) * LAND_UNITS[u.type].manpower;
    if (n.manpower >= mp) {
      n.manpower -= mp;
      u.str += need;
    }
  }

  // research
  if (n.research.tech) {
    n.research.progress += e.research;
    const cost = techCost(g, n, n.research.tech);
    if (n.research.progress >= cost) {
      const done = n.research.tech;
      n.techs.push(done);
      n.research = { tech: null, progress: n.research.progress - cost };
      touchMods();
      const def = TECH_BY_ID[done];
      if (tag === g.player) log(g, `Research complete: ${def.name}.`, 'good', { tags: [tag] });
      else if (n.major && def.year >= 1905) log(g, `${n.name} has developed ${def.name}.`, 'info', { tags: [tag] });
    }
  } else n.research.progress = Math.min(n.research.progress + e.research, 60);

  // construction
  const mods = getMods(g, tag);
  for (const c of n.construction) c.months -= 1 + mods.construction;
  const finished = n.construction.filter((c) => c.months <= 0);
  n.construction = n.construction.filter((c) => c.months > 0);
  for (const c of finished) completeConstruction(g, tag, c.prov, c.kind);

  // production
  for (const item of n.production) item.months -= 1;
  const built = n.production.filter((i) => i.months <= 0);
  n.production = n.production.filter((i) => i.months > 0);
  for (const b of built) deliver(g, tag, b.kind, b.prov);

  // modifiers
  let changed = false;
  for (const m of n.modifiers) {
    if (m.months > 0) {
      m.months--;
      if (m.months === 0) changed = true;
    }
  }
  if (changed) {
    n.modifiers = n.modifiers.filter((m) => m.months !== 0);
    touchMods();
  }
}

function completeConstruction(g: GameState, tag: Tag, prov: number, kind: ConstructionKind) {
  const p = g.provinces[prov];
  if (p.owner !== tag) return;
  if (kind === 'factory') p.ind++;
  else if (kind === 'infra') p.infra = Math.min(5, p.infra + 1);
  else if (kind === 'fort') p.fort = Math.min(3, p.fort + 1);
  else if (kind === 'develop') p.dev = Math.min(10, p.dev + 1);
  if (tag === g.player) log(g, `${CONSTRUCTION[kind].name} completed in ${p.name}.`, 'econ', { prov, tags: [tag] });
  g.flags.mapDirty = 1;
}

function deliver(g: GameState, tag: Tag, kind: string, prov: number) {
  const n = g.nations[tag];
  if (kind in LAND_UNITS) {
    let target = prov;
    const p = g.provinces[target];
    if (!p || p.controller !== tag) target = n.capital && g.provinces[n.capital].controller === tag ? n.capital : 0;
    if (!target) {
      const any = g.provinces.find((q) => q.id && q.controller === tag && q.owner === tag);
      if (!any) return;
      target = any.id;
    }
    const id = g.nextUnitId++;
    g.units[id] = { id, owner: tag, type: kind as UnitType, prov: target, str: 100, moves: 0, entrench: 0, exp: 0, path: [] };
    touchUnits();
    if (tag === g.player) log(g, `New ${LAND_UNITS[kind as UnitType].name} division ready in ${g.provinces[target].name}.`, 'good', { prov: target, tags: [tag] });
  } else if (kind in SHIPS) {
    n.navy[kind as keyof typeof SHIPS]++;
    if (tag === g.player) log(g, `A new ${SHIPS[kind as keyof typeof SHIPS].name} joins the fleet.`, 'good', { tags: [tag] });
  } else if (kind in AIRCRAFT) {
    n.air[kind as keyof typeof AIRCRAFT]++;
    if (tag === g.player) log(g, `A new ${AIRCRAFT[kind as keyof typeof AIRCRAFT].name} is operational.`, 'good', { tags: [tag] });
  }
}

export const EXPORT_RATE = 0.2;
export function industryCap(perMonth: number) {
  return Math.max(150, perMonth * 12);
}

// ---- construction & production orders --------------------------------------------

export const CONSTRUCTION: Record<ConstructionKind, { name: string; desc: string; months: number }> = {
  factory: { name: 'Factory', desc: '+1 factory: more industry points every month.', months: 6 },
  infra: { name: 'Railways', desc: '+1 infrastructure: faster reinforcement and supply.', months: 3 },
  fort: { name: 'Fortifications', desc: '+1 fort level: +15% defence per level.', months: 4 },
  develop: { name: 'Development', desc: '+1 development: more taxes and research.', months: 6 },
};

export function constructionCost(g: GameState, tag: Tag, prov: number, kind: ConstructionKind): { money: number; industry: number } {
  const p = g.provinces[prov];
  const colonial = p.cores.includes(tag) ? 1 : 1.25;
  const [m, i] =
    kind === 'factory' ? [30 + p.ind * 5, 40 + p.ind * 10] :
    kind === 'infra' ? [20 + p.infra * 8, 20 + p.infra * 8] :
    kind === 'fort' ? [20 + p.fort * 15, 40 + p.fort * 25] :
    [25 + p.dev * p.dev * 2, 0];
  return { money: Math.round(m * colonial), industry: Math.round(i * colonial) };
}

export function constructionSlots(g: GameState, tag: Tag): number {
  const e = g.nations[tag].last.industryDelta;
  return 2 + Math.floor(e / 8);
}

export function canConstruct(g: GameState, tag: Tag, prov: number, kind: ConstructionKind): string | null {
  const n = g.nations[tag];
  const p = g.provinces[prov];
  if (p.owner !== tag || p.controller !== tag) return 'Not under your control';
  if (n.construction.length >= constructionSlots(g, tag)) return 'All construction slots busy';
  if (n.construction.some((c) => c.prov === prov && c.kind === kind)) return 'Already under construction';
  if (kind === 'factory' && p.ind >= Math.max(2, p.dev + 2)) return 'Needs more development first';
  if (kind === 'infra' && p.infra >= 5) return 'Maximum reached';
  if (kind === 'fort' && p.fort >= 3) return 'Maximum reached';
  if (kind === 'develop' && p.dev >= 10) return 'Maximum reached';
  const cost = constructionCost(g, tag, prov, kind);
  if (n.money < cost.money) return `Needs ${cost.money} money`;
  if (n.industry < cost.industry) return `Needs ${cost.industry} industry`;
  return null;
}

export function queueConstruction(g: GameState, tag: Tag, prov: number, kind: ConstructionKind): boolean {
  if (canConstruct(g, tag, prov, kind)) return false;
  const n = g.nations[tag];
  const cost = constructionCost(g, tag, prov, kind);
  n.money -= cost.money;
  n.industry -= cost.industry;
  const months = CONSTRUCTION[kind].months;
  n.construction.push({ prov, kind, months, total: months });
  return true;
}

export function canBuild(g: GameState, tag: Tag, kind: string): string | null {
  const n = g.nations[tag];
  const c = buildCost(kind as any);
  if (c.tech && !hasTech(n, c.tech)) return `Requires ${TECH_BY_ID[c.tech]?.name ?? c.tech}`;
  if (kind in SHIPS && !g.provinces.some((p) => p.owner === tag && p.coastal)) return 'No coastline';
  if (n.money < c.money) return `Needs ${c.money} money`;
  if (n.industry < c.industry) return `Needs ${c.industry} industry`;
  if (n.manpower < c.manpower) return `Needs ${c.manpower}k manpower`;
  return null;
}

export function queueBuild(g: GameState, tag: Tag, kind: string, prov = -1): boolean {
  if (canBuild(g, tag, kind)) return false;
  const n = g.nations[tag];
  const c = buildCost(kind as any);
  n.money -= c.money;
  n.industry -= c.industry;
  n.manpower -= c.manpower;
  n.production.push({ kind: kind as any, prov, months: c.months, total: c.months });
  return true;
}

// ---- research ---------------------------------------------------------------------

export function techCost(g: GameState, n: Nation, id: string): number {
  const t = TECH_BY_ID[id];
  const base = 40 + Math.max(0, t.year - 1900) * 2.5;
  const diff = t.year - g.date.y;
  const f = diff > 0 ? 1 + 0.4 * diff : Math.max(0.4, 1 + 0.08 * diff);
  void n;
  return Math.round(base * f);
}

export function canResearch(n: Nation, id: string): boolean {
  const t = TECH_BY_ID[id];
  if (!t || n.techs.includes(id)) return false;
  return (t.req ?? []).every((r) => n.techs.includes(r));
}

export function availableTechs(n: Nation) {
  return TECHS.filter((t) => canResearch(n, t.id));
}

export function setResearch(g: GameState, tag: Tag, id: string | null) {
  const n = g.nations[tag];
  if (id && !canResearch(n, id)) return;
  if (n.research.tech && n.research.tech !== id) n.research.progress *= 0.5;
  n.research.tech = id;
}

export function atWarNow(g: GameState, tag: Tag) {
  return isAtWar(g, tag);
}

export function clampStats(n: Nation) {
  n.stability = clamp(n.stability, 0, 100);
  n.warSupport = clamp(n.warSupport, 0, 100);
  n.warExhaustion = clamp(n.warExhaustion, 0, 100);
}
