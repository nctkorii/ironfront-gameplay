import type { MapData } from '../map/generate';
import { PROVINCES } from '../data/provinces';
import { NATIONS } from '../data/nations';
import { startingTechs } from '../data/techs';
import type { GameState, Nation, Province, Tag, UnitType } from './types';
import { relKey, touchMods } from './util';
import { touchUnits } from './query';

const FORTS: Record<string, number> = {
  Metz: 2, Strasbourg: 1, Nancy: 2, Reims: 1, Dijon: 1, Liège: 2, Antwerp: 2, Königsberg: 1, Kiel: 1, Posen: 1,
  Lemberg: 1, Krakau: 1, Trento: 2, Trieste: 1, Warsaw: 1, Kovno: 1, 'Brest-Litovsk': 1, Kars: 1,
  Adrianople: 1, Constantinople: 2, 'Port Arthur': 3, Crimea: 1, 'St. Petersburg': 1, Vladivostok: 1,
  Belgrade: 1, Bucharest: 1, Sarajevo: 1, Tsingtao: 1, Paris: 1, Verdun: 2,
};

const RELATIONS: [Tag, Tag, number][] = [
  ['FRA', 'GER', -60], ['FRA', 'RUS', 60], ['GER', 'AUH', 70], ['GER', 'ITA', 30], ['AUH', 'ITA', -10],
  ['AUH', 'SER', 10], ['RUS', 'SER', 30], ['RUS', 'AUH', -25], ['RUS', 'JAP', -40], ['GBR', 'GER', 0],
  ['GBR', 'FRA', -15], ['GBR', 'RUS', -30], ['GBR', 'JAP', 25], ['GBR', 'USA', 30], ['USA', 'SPA', -40],
  ['OTT', 'RUS', -50], ['OTT', 'GRE', -40], ['OTT', 'ITA', -15], ['OTT', 'BUL', -30], ['OTT', 'SER', -30],
  ['BUL', 'SER', -30], ['GRE', 'BUL', -30], ['ROM', 'AUH', -20], ['ROM', 'BUL', -15], ['CHI', 'JAP', -50],
  ['CHI', 'RUS', -30], ['GBR', 'TRA', -90], ['GBR', 'ORA', -90], ['TRA', 'ORA', 100], ['BOL', 'CHL', -40],
  ['PRU', 'CHL', -40], ['PAR', 'BOL', -30], ['COL', 'USA', -10], ['MEX', 'USA', -10], ['GER', 'OTT', 30],
  ['GBR', 'POR', 50], ['GBR', 'BEL', 40], ['GER', 'RUS', 10], ['FRA', 'ITA', -10], ['GBR', 'OTT', 20],
  ['KOR', 'JAP', -30], ['KOR', 'CHI', 20], ['GBR', 'HOL', 20], ['USA', 'JAP', 10], ['FRA', 'SPA', 20],
  ['ARG', 'CHL', -20], ['BRA', 'ARG', -10], ['PER', 'RUS', -10], ['PER', 'GBR', -10], ['AFG', 'GBR', -20],
  ['ETH', 'ITA', -50], ['MOR', 'FRA', -20], ['SIA', 'FRA', -20], ['GRE', 'GBR', 20], ['ROM', 'GER', 20],
];

const COMPAT_GOV: Record<string, string> = {
  absolute_monarchy: 'monarchy', constitutional_monarchy: 'monarchy', republic: 'republic', communist: 'communist', fascist: 'fascist',
};

const LAW_DEFAULTS: Record<Tag, Partial<Nation['laws']>> = {
  GBR: { conscription: 'volunteer', economy: 'laissez_faire', trade: 'free_trade', society: 'liberal' },
  USA: { conscription: 'volunteer', economy: 'laissez_faire', trade: 'protectionism', society: 'liberal' },
  FRA: { conscription: 'extensive', trade: 'protectionism', society: 'liberal' },
  GER: { conscription: 'extensive', trade: 'protectionism' },
  AUH: { conscription: 'extensive', trade: 'protectionism' },
  RUS: { conscription: 'extensive', trade: 'protectionism', society: 'repression' },
  ITA: { conscription: 'extensive', trade: 'protectionism' },
  JAP: { conscription: 'extensive', trade: 'protectionism', society: 'propaganda' },
  OTT: { conscription: 'extensive', society: 'repression' },
  HOL: { trade: 'free_trade', society: 'liberal', conscription: 'volunteer' },
  BEL: { trade: 'free_trade', society: 'liberal' },
  DEN: { trade: 'free_trade', society: 'liberal' },
  SWI: { society: 'liberal' },
  SWE: { society: 'liberal' },
  CHI: { society: 'repression' },
};

// Garrisons placed before the automatic distribution (province name → divisions).
const GARRISONS: Record<Tag, [string, UnitType, number][]> = {
  GBR: [
    ['Cape Town', 'inf', 2], ['Natal', 'inf', 2], ['Kimberley', 'inf', 1], ['Natal', 'art', 1], ['Mafeking', 'cav', 1],
    ['Delhi', 'inf', 1], ['Lahore', 'inf', 1], ['Peshawar', 'inf', 1], ['Calcutta', 'inf', 1], ['Cairo', 'inf', 1],
    ['London', 'inf', 1], ['Birmingham', 'inf', 1], ['Dublin', 'inf', 1], ['Montreal', 'inf', 1],
  ],
  TRA: [['Pretoria', 'inf', 2], ['Pretoria', 'cav', 1], ['Lydenburg', 'inf', 1]],
  ORA: [['Bloemfontein', 'inf', 1], ['Kroonstad', 'cav', 1]],
  USA: [['Washington', 'inf', 1], ['Luzon', 'inf', 2], ['San Antonio', 'cav', 1], ['San Francisco', 'inf', 1]],
  JAP: [['Tokyo', 'inf', 2], ['Osaka', 'inf', 1], ['Fukuoka', 'inf', 1], ['Hiroshima', 'inf', 1], ['Taiwan', 'inf', 1], ['Sendai', 'inf', 1], ['Nagoya', 'art', 1]],
  RUS: [['Port Arthur', 'inf', 2], ['Vladivostok', 'inf', 1], ['Harbin', 'inf', 0], ['Tashkent', 'inf', 1], ['Tiflis', 'inf', 1]],
  FRA: [['Algiers', 'inf', 1], ['Tonkin', 'inf', 1]],
  ITA: [['Eritrea', 'inf', 1]],
  OTT: [['Baghdad', 'inf', 1], ['Damascus', 'inf', 1], ['Tripoli', 'inf', 1]],
};

export function createGame(map: MapData, player: Tag, seed = 1900): GameState {
  const provinces: Province[] = [
    {
      id: 0, name: '', owner: '', controller: '', cores: [], claims: [], colony: false, terrain: 'P', pop: 0, dev: 0, ind: 0, infra: 0,
      fort: 0, res: null, resYear: 0, vp: 0, x: 0, y: 0, px: 0, py: 0, area: 0, coastal: false, waterBodies: [], neighbors: [], straits: [],
    },
  ];
  PROVINCES.forEach((d, i) => {
    const gp = map.provinces[i + 1];
    provinces.push({
      id: i + 1,
      name: d.name,
      owner: d.owner,
      controller: d.owner,
      cores: [...d.cores],
      claims: [...d.claims],
      colony: d.colony,
      terrain: d.terrain,
      pop: d.pop,
      dev: d.dev,
      ind: d.ind,
      infra: Math.min(5, 1 + Math.floor(d.dev / 3)),
      fort: FORTS[d.name] ?? 0,
      res: d.res,
      resYear: d.resYear,
      vp: d.vp,
      x: gp.seedX,
      y: gp.seedY,
      px: gp.poleX,
      py: gp.poleY,
      area: gp.area,
      coastal: gp.coastal,
      waterBodies: gp.waterBodies,
      neighbors: gp.neighbors,
      straits: gp.straits,
    });
  });

  const nations: Record<Tag, Nation> = {};
  for (const def of NATIONS) {
    const capital = PROVINCES.findIndex((p) => p.owner === def.tag && p.name && PROVINCES_CAP(p));
    const laws = {
      conscription: 'limited',
      economy: 'mixed',
      trade: 'export_focus',
      society: 'traditional',
      ...(LAW_DEFAULTS[def.tag] || {}),
    };
    const [lib, con, soc, nat] = def.pop ?? [25, 50, 10, 15];
    const navy = def.navy ?? [0, 0];
    nations[def.tag] = {
      tag: def.tag,
      name: def.name,
      adj: def.adj,
      color: def.color,
      flag: def.flag,
      gov: def.gov,
      pop: { lib, con, soc, nat },
      alive: !def.dormant,
      major: !!def.major,
      capital: capital >= 0 ? capital + 1 : 0,
      money: 0,
      industry: 0,
      manpower: 0,
      pp: def.major ? 50 : 25,
      stability: def.gov === 'absolute_monarchy' ? 55 : 62,
      warSupport: 30 + (def.aggression ?? 0.2) * 20,
      warExhaustion: 0,
      laws,
      techs: startingTechs(def.tech ?? 1),
      research: { tech: null, progress: 0 },
      navy: { bb: navy[0], cr: navy[1], sub: 0, cv: 0 },
      air: { ftr: 0, bmb: 0 },
      construction: [],
      production: [],
      faction: null,
      guarantees: [],
      access: [],
      naps: [],
      reparations: [],
      modifiers: [],
      justify: null,
      wargoals: [],
      admin: def.admin ?? 0.6,
      aggression: def.aggression ?? 0.2,
      flags: {},
      cooldowns: {},
      coreVP: 0,
      last: {
        tax: 0, gold: 0, upkeep: 0, construction: 0, reparationsIn: 0, reparationsOut: 0, blockade: 0, moneyDelta: 0,
        industryDelta: 0, manpowerDelta: 0, ppDelta: 0, research: 0, oilProd: 0, oilUse: 0, manpowerMax: 0,
        stabilityTarget: 50, warSupportTarget: 30,
      },
    };
  }

  const g: GameState = {
    version: 1,
    seed,
    rng: seed * 7919,
    turn: 1,
    date: { y: 1900, m: 1 },
    monthsPerTurn: 3,
    player,
    nations,
    provinces,
    units: {},
    nextUnitId: 1,
    wars: [],
    nextWarId: 1,
    factions: [],
    relations: {},
    firedEvents: {},
    flags: {},
    log: [],
    pending: [],
    nextPendingId: 1,
    gameOver: null,
    settings: { historicalAI: true },
  };

  // relations: government similarity baseline + historical table
  const tags = Object.keys(nations);
  for (let i = 0; i < tags.length; i++) {
    for (let j = i + 1; j < tags.length; j++) {
      const a = nations[tags[i]], b = nations[tags[j]];
      g.relations[relKey(a.tag, b.tag)] = COMPAT_GOV[a.gov] === COMPAT_GOV[b.gov] ? 10 : 0;
    }
  }
  for (const [a, b, v] of RELATIONS) g.relations[relKey(a, b)] = v;

  // core VP & starting resources
  for (const n of Object.values(nations)) {
    n.coreVP = provinces.reduce((s, p) => s + (p.cores.includes(n.tag) ? p.vp : 0), 0);
  }

  // factions
  g.factions.push({ id: 'triple_alliance', name: 'Triple Alliance', leader: 'GER', members: ['GER', 'AUH', 'ITA'], color: '#6c7179' });
  g.factions.push({ id: 'dual_alliance', name: 'Franco-Russian Alliance', leader: 'FRA', members: ['FRA', 'RUS'], color: '#3558b0' });
  for (const f of g.factions) for (const m of f.members) nations[m].faction = f.id;
  nations.GBR.guarantees.push('BEL');

  // armies
  const place = (tag: Tag, prov: number, type: UnitType) => {
    const id = g.nextUnitId++;
    g.units[id] = { id, owner: tag, type, prov, str: 100, moves: 0, entrench: 1, exp: 0, path: [] };
  };
  const byName = new Map(provinces.map((p) => [p.name, p.id]));
  for (const def of NATIONS) {
    if (def.dormant) continue;
    const n = nations[def.tag];
    let total = def.army ?? 1;
    for (const [pname, type, count] of GARRISONS[def.tag] ?? []) {
      const pid = byName.get(pname);
      if (!pid || provinces[pid].owner !== def.tag) continue;
      for (let k = 0; k < count; k++) place(def.tag, pid, type);
      total -= count;
    }
    const home = provinces
      .filter((p) => p.owner === def.tag && p.cores.includes(def.tag))
      .sort((a, b) => b.vp + b.dev - (a.vp + a.dev));
    if (!home.length) continue;
    for (let k = 0; k < Math.max(0, total); k++) {
      const p = k === 0 ? provinces[n.capital] ?? home[0] : home[k % Math.min(home.length, Math.max(4, Math.ceil(total * 0.8)))];
      const type: UnitType = k % 5 === 4 ? 'art' : k % 7 === 5 && (def.tech ?? 1) <= 2 ? 'cav' : 'inf';
      place(def.tag, p.id, type);
    }
  }

  // the Second Boer War is already raging
  g.wars.push({
    id: g.nextWarId++, name: 'Second Boer War', attackers: ['TRA', 'ORA'], defenders: ['GBR'], started: -3,
    goal: null, battleScore: 0, casualties: {}, capitulated: [],
  });
  g.flags.boer_war = 1;

  touchMods();
  touchUnits();
  return g;
}

function PROVINCES_CAP(p: (typeof PROVINCES)[number]) {
  return p.capital;
}
