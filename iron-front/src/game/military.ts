import type { BattleReport, GameState, Province, Tag, Unit } from './types';
import { LAND_UNITS, TERRAIN_DEF, TERRAIN_MOVE } from '../data/units';
import { clamp, getMods, hasTech, log, rand, randRange } from './util';
import {
  airPower, atWar, canEnter, enemiesOf, friendly, hostileUnitsIn, isBlockaded, navalPower, sideNavalPower, touchUnits,
  unitsIn, unitsOf, warAllies, warsOf, wrapDist,
} from './query';

export const COMBAT_WIDTH = 6;

/** Divisions a province can support before over-stacking attrition sets in. */
export function stackLimit(p: Province) {
  return 6 + p.infra * 2;
}

export function maxMoves(u: Unit) {
  return LAND_UNITS[u.type].move;
}

export function maxEntrench(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  return 1 + (hasTech(n, 'machine_guns') ? 1 : 0) + (hasTech(n, 'trench_warfare') ? 1 : 0);
}

export function stepCost(u: Unit, to: Province) {
  return LAND_UNITS[u.type].move > 1 ? TERRAIN_MOVE[to.terrain] : 1;
}

export function landLinks(p: Province): number[] {
  return p.straits.length ? p.neighbors.concat(p.straits) : p.neighbors;
}

// ---- pathfinding ---------------------------------------------------------------------

/** Shortest path (province ids, excluding start) through provinces the nation may enter. Hostile provinces may only be the final step. */
export function findPath(g: GameState, tag: Tag, from: number, to: number, maxLen = 60): number[] | null {
  if (from === to) return [];
  const prev = new Map<number, number>();
  prev.set(from, -1);
  let frontier = [from];
  for (let depth = 0; depth < maxLen && frontier.length; depth++) {
    const next: number[] = [];
    for (const id of frontier) {
      const p = g.provinces[id];
      if (id !== from) {
        // cannot path *through* hostile ground
        const mode = canEnter(g, tag, p);
        if (mode !== 'move') continue;
      }
      for (const nb of landLinks(p)) {
        if (prev.has(nb)) continue;
        const q = g.provinces[nb];
        if (!canEnter(g, tag, q)) continue;
        prev.set(nb, id);
        if (nb === to) {
          const path: number[] = [];
          let c = to;
          while (c !== from) {
            path.unshift(c);
            c = prev.get(c)!;
          }
          return path;
        }
        next.push(nb);
      }
    }
    frontier = next;
  }
  return null;
}

/** Distance map (in steps) from a set of sources through friendly-passable provinces. */
export function distanceField(g: GameState, tag: Tag, sources: number[], maxDepth = 40): Map<number, number> {
  const d = new Map<number, number>();
  let frontier = sources.slice();
  for (const s of sources) d.set(s, 0);
  for (let depth = 1; depth <= maxDepth && frontier.length; depth++) {
    const next: number[] = [];
    for (const id of frontier) {
      for (const nb of landLinks(g.provinces[id])) {
        if (d.has(nb)) continue;
        const q = g.provinces[nb];
        if (!friendly(g, tag, q.controller)) continue;
        d.set(nb, depth);
        next.push(nb);
      }
    }
    frontier = next;
  }
  return d;
}

// ---- supply ------------------------------------------------------------------------------

export function computeSupply(g: GameState, tag: Tag): Set<number> {
  const supplied = new Set<number>();
  const queue: number[] = [];
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.owner === tag && p.controller === tag) {
      supplied.add(i);
      queue.push(i);
    }
  }
  const seaOk = !isBlockaded(g, tag);
  if (seaOk) {
    for (let i = 1; i < g.provinces.length; i++) {
      const p = g.provinces[i];
      if (p.coastal && friendly(g, tag, p.controller) && !supplied.has(i)) {
        supplied.add(i);
        queue.push(i);
      }
    }
  }
  while (queue.length) {
    const id = queue.pop()!;
    for (const nb of landLinks(g.provinces[id])) {
      if (supplied.has(nb)) continue;
      if (!friendly(g, tag, g.provinces[nb].controller)) continue;
      supplied.add(nb);
      queue.push(nb);
    }
  }
  return supplied;
}

// ---- combat --------------------------------------------------------------------------------

function airAdvantage(g: GameState, a: Tag[], d: Tag[]) {
  let A = 0, D = 0;
  for (const t of a) A += airPower(g, t);
  for (const t of d) D += airPower(g, t);
  if (A + D < 1) return 0;
  return (A - D) / (A + D + 5);
}

export interface CombatPreview {
  atk: number;
  def: number;
  ratio: number;
  terrain: number;
  fort: number;
  entrench: number;
  notes: string[];
}

function unitAttack(g: GameState, u: Unit, target: Province, amphibious: boolean, strait: boolean, defenderTags: Tag[]): number {
  const d = LAND_UNITS[u.type];
  const m = getMods(g, u.owner);
  let v = d.atk * (u.str / 100) * (1 + m.atk + ((m as any)['atk_' + u.type] ?? 0)) * (1 + 0.25 * u.exp);
  if (u.oos) v *= 0.6;
  if ((u.type === 'tank' || u.type === 'mot') && g.nations[u.owner].flags.oilShortage) v *= 0.5;
  if (u.type === 'cav' && defenderTags.some((t) => hasTech(g.nations[t], 'machine_guns'))) v *= 0.55;
  if (u.type === 'art') v *= 1 + target.fort * 0.1;
  if ((u.type === 'tank' || u.type === 'mot') && (target.terrain === 'M' || target.terrain === 'J' || target.terrain === 'S')) v *= 0.6;
  if (amphibious) v *= 0.5;
  else if (strait) v *= 0.75;
  return v;
}

function unitDefense(g: GameState, u: Unit, p: Province, entrenchLevels: number): number {
  const d = LAND_UNITS[u.type];
  const m = getMods(g, u.owner);
  let v = d.def * (u.str / 100) * (1 + m.def + ((m as any)['def_' + u.type] ?? 0)) * (1 + 0.25 * u.exp);
  if (u.oos) v *= 0.6;
  if ((u.type === 'tank' || u.type === 'mot') && g.nations[u.owner].flags.oilShortage) v *= 0.5;
  v *= TERRAIN_DEF[p.terrain];
  v *= 1 + p.fort * 0.15;
  const ent = Math.max(0, Math.min(u.entrench, entrenchLevels));
  v *= 1 + ent * (0.15 + m.entrench);
  return v;
}

function widthSum(vals: number[]) {
  vals.sort((a, b) => b - a);
  let s = 0;
  vals.forEach((v, i) => (s += i < COMBAT_WIDTH ? v : v * 0.4));
  return s;
}

export function previewCombat(g: GameState, attackers: Unit[], target: number, from?: number): CombatPreview {
  const p = g.provinces[target];
  const tag = attackers[0]?.owner;
  const defenders = hostileUnitsIn(g, tag, target);
  const defTags = [...new Set(defenders.map((u) => u.owner))];
  const atkTags = [...new Set(attackers.map((u) => u.owner))];
  const amphibious = attackers.some((u) => !!u.transit);
  const src = from ?? attackers[0]?.prov;
  const strait = src != null && !g.provinces[src]?.neighbors.includes(target) && !amphibious;
  const mA = getMods(g, tag);
  let breakthrough = mA.breakthrough;
  if (attackers.some((u) => u.type === 'tank')) breakthrough++;
  const entrenchLevels = 3 - breakthrough;
  let atk = widthSum(attackers.map((u) => unitAttack(g, u, p, amphibious, strait, defTags)));
  let def = widthSum(defenders.map((u) => unitDefense(g, u, p, entrenchLevels)));
  const air = airAdvantage(g, atkTags, defTags);
  atk *= 1 + 0.25 * air;
  def *= 1 - 0.25 * air;
  const notes: string[] = [];
  if (air > 0.1) notes.push('Air superiority');
  if (air < -0.1) notes.push('Enemy air superiority');
  if (amphibious) notes.push('Amphibious landing −50%');
  if (strait) notes.push('Strait crossing −25%');
  if (p.fort) notes.push(`Fort level ${p.fort}`);
  const maxEnt = defenders.reduce((m, u) => Math.max(m, u.entrench), 0);
  if (maxEnt) notes.push(`Entrenched ×${Math.min(maxEnt, Math.max(0, entrenchLevels))}`);
  return {
    atk, def, ratio: def > 0 ? atk / def : 99, terrain: TERRAIN_DEF[p.terrain], fort: p.fort,
    entrench: Math.min(maxEnt, Math.max(0, entrenchLevels)), notes,
  };
}

function findRetreat(g: GameState, tag: Tag, from: number, attackerTag: Tag): number | null {
  const p = g.provinces[from];
  let best: number | null = null;
  let bestScore = -Infinity;
  for (const nb of p.neighbors) {
    const q = g.provinces[nb];
    if (!friendly(g, tag, q.controller)) continue;
    if (hostileUnitsIn(g, tag, nb).length) continue;
    let score = (q.owner === tag ? 3 : 0) + q.dev * 0.1 - (unitsIn(g, nb).length > 8 ? 2 : 0);
    if (q.neighbors.some((x) => g.provinces[x].controller === attackerTag)) score -= 1;
    if (score > bestScore) {
      bestScore = score;
      best = nb;
    }
  }
  return best;
}

export function setControl(g: GameState, prov: number, conqueror: Tag) {
  const p = g.provinces[prov];
  const before = p.controller;
  // liberating a friendly province hands it back to its owner
  if (p.owner !== conqueror && friendly(g, conqueror, p.owner) && !atWar(g, conqueror, p.owner)) p.controller = p.owner;
  else p.controller = conqueror;
  if (before !== p.controller) {
    g.flags.mapDirty = 1;
    const n = g.nations[p.owner];
    if (n && p.id === n.capital && p.controller !== p.owner) {
      n.stability -= 8;
      n.warSupport -= 5;
      log(g, `${n.name}'s capital ${p.name} has fallen!`, 'war', { prov, tags: [p.owner, conqueror] });
    }
  }
}

function applyLosses(units: Unit[], each: number) {
  // units beyond the combat width are only partly engaged
  const sorted = [...units].sort((a, b) => b.str - a.str);
  sorted.forEach((u, i) => (u.str -= each * randRangeish() * (i < COMBAT_WIDTH ? 1 : 0.5)));
}
let _r = 0.5;
function randRangeish() {
  _r = (_r * 9301 + 49297) % 233280;
  return 0.8 + (_r / 233280) * 0.4;
}

export function resolveBattle(g: GameState, attackers: Unit[], target: number): BattleReport {
  const p = g.provinces[target];
  const tag = attackers[0].owner;
  const defenders = hostileUnitsIn(g, tag, target);
  const prev = previewCombat(g, attackers, target);
  const roll = randRange(g, 0.85, 1.15);
  const R = clamp(prev.ratio * roll, 0.05, 20);
  const defLossEach = 10 * Math.pow(clamp(R, 0.3, 3.5), 0.9) * randRange(g, 0.85, 1.15);
  const atkLossEach = 10 * Math.pow(clamp(1 / R, 0.3, 3.5), 0.9) * randRange(g, 0.85, 1.15);
  _r = rand(g) * 233280;

  const atkBefore = attackers.reduce((s, u) => s + u.str, 0);
  const defBefore = defenders.reduce((s, u) => s + u.str, 0);
  applyLosses(attackers, atkLossEach);
  applyLosses(defenders, defLossEach);
  // a narrow edge only wins if the defenders are worn down; otherwise the line holds
  const defLeft = defenders.filter((u) => u.str > 0);
  const avgDef = defLeft.length ? defLeft.reduce((s, u) => s + u.str, 0) / defLeft.length : 0;
  const won = R > 1 && (R > 1.4 || avgDef < 50 || !defLeft.length);
  let retreatedTo: number | null = null;
  const atkTags = [...new Set(attackers.map((u) => u.owner))];
  const defTags = [...new Set(defenders.map((u) => u.owner))];

  if (won) {
    // defenders fall back or are captured
    for (const t of defTags) {
      const mine = defenders.filter((u) => u.owner === t && u.str > 0);
      const r = findRetreat(g, t, target, tag);
      for (const u of mine) {
        if (r == null) {
          u.str = 0;
        } else {
          u.str = Math.max(1, u.str - 8);
          u.prov = r;
          u.entrench = 0;
          u.moves = 0;
          u.path = [];
          retreatedTo = r;
        }
      }
    }
  }
  // clean up the dead
  for (const u of [...attackers, ...defenders]) if (u.str <= 0) delete g.units[u.id];
  const survivors = attackers.filter((u) => u.str > 0);
  for (const u of survivors) {
    u.moves = 0;
    u.entrench = 0;
    u.path = [];
    u.exp = Math.min(1, u.exp + 0.05);
    if (u.transit) u.transit = undefined;
  }
  if (won) {
    for (const u of survivors) u.prov = target;
    setControl(g, target, tag);
  }
  for (const u of defenders) if (u.str > 0) u.exp = Math.min(1, u.exp + 0.03);
  touchUnits();

  const atkLoss = atkBefore - survivors.reduce((s, u) => s + u.str, 0);
  const defLoss = defBefore - defenders.filter((u) => g.units[u.id]).reduce((s, u) => s + u.str, 0);
  // war bookkeeping
  for (const w of g.wars) {
    const sa = w.attackers.includes(tag) ? 'A' : w.defenders.includes(tag) ? 'D' : null;
    if (!sa) continue;
    const opp = sa === 'A' ? w.defenders : w.attackers;
    if (!defTags.some((t) => opp.includes(t))) continue;
    const swing = clamp((defLoss - atkLoss) / 40, -3, 3) + (won ? 1 : -0.5);
    w.battleScore = clamp(w.battleScore + (sa === 'A' ? swing : -swing), -30, 30);
    for (const t of atkTags) w.casualties[t] = (w.casualties[t] || 0) + (atkLoss / Math.max(1, atkTags.length)) * 0.2;
    for (const t of defTags) w.casualties[t] = (w.casualties[t] || 0) + (defLoss / Math.max(1, defTags.length)) * 0.2;
  }
  for (const t of atkTags) g.nations[t].warExhaustion += (atkLoss * 0.004) / atkTags.length;
  for (const t of defTags) g.nations[t].warExhaustion += (defLoss * 0.004) / defTags.length;
  const report: BattleReport = {
    prov: target, attackers: atkTags, defenders: defTags, atkPower: prev.atk, defPower: prev.def,
    atkLoss, defLoss, won, destroyed: defenders.filter((u) => !g.units[u.id]).length, retreatedTo,
  };
  const involvesPlayer = atkTags.includes(g.player) || defTags.includes(g.player);
  const aName = g.nations[tag].adj;
  log(
    g,
    `Battle of ${p.name}: ${aName} ${won ? 'victory' : 'attack repulsed'} (losses ${Math.round(atkLoss)} vs ${Math.round(defLoss)}).`,
    involvesPlayer ? (won === atkTags.includes(g.player) ? 'good' : 'bad') : 'battle',
    { prov: target, tags: [...atkTags, ...defTags] },
  );
  g.lastBattles = g.lastBattles || [];
  g.lastBattles.push(report);
  return report;
}

// ---- orders -------------------------------------------------------------------------------

export interface MoveResult {
  moved: boolean;
  battle?: BattleReport;
  steps: number[];
  reason?: string;
}

/** Move a group of units along a path as far as their movement allows; attacks happen only on the first step. */
export function moveUnits(g: GameState, units: Unit[], to: number): MoveResult {
  if (!units.length) return { moved: false, steps: [], reason: 'No units' };
  const tag = units[0].owner;
  const from = units[0].prov;
  const group = units.filter((u) => u.prov === from && !u.transit);
  if (!group.length) return { moved: false, steps: [] };
  const path = findPath(g, tag, from, to);
  if (!path || !path.length) return { moved: false, steps: [], reason: 'No route' };
  for (const u of group) u.path = path.slice();
  return advance(g, group);
}

export function advance(g: GameState, group: Unit[]): MoveResult {
  const steps: number[] = [];
  const tag = group[0].owner;
  let battle: BattleReport | undefined;
  while (group.length && group[0].path.length) {
    const next = group[0].path[0];
    const q = g.provinces[next];
    const cur = group[0].prov;
    const mode = canEnter(g, tag, q);
    if (!mode) {
      for (const u of group) u.path = [];
      break;
    }
    const cost = Math.max(...group.map((u) => stepCost(u, q)));
    const minMoves = Math.min(...group.map((u) => u.moves));
    const full = group.every((u) => u.moves >= maxMoves(u));
    if (minMoves <= 0 || (minMoves < cost && !full)) break;
    if (mode === 'attack') {
      const hostile = hostileUnitsIn(g, tag, next);
      if (hostile.length) {
        if (steps.length) break; // stop in front of the enemy; attack is a deliberate order
        battle = resolveBattle(g, group, next);
        for (const u of group) u.path = [];
        if (battle.won) steps.push(next);
        break;
      }
      // undefended: occupy
      for (const u of group) {
        u.prov = next;
        u.moves = 0;
        u.entrench = 0;
        u.path = [];
      }
      setControl(g, next, tag);
      steps.push(next);
      touchUnits();
      void cur;
      break;
    }
    for (const u of group) {
      u.prov = next;
      u.moves = Math.max(0, u.moves - cost);
      u.entrench = 0;
      u.path.shift();
    }
    steps.push(next);
    touchUnits();
  }
  return { moved: steps.length > 0, battle, steps };
}

// ---- naval transport ----------------------------------------------------------------------

export function transportTurns(g: GameState, from: number, to: number) {
  const a = g.provinces[from], b = g.provinces[to];
  const d = wrapDist(a.x, a.y, b.x, b.y);
  return 1 + Math.floor(d / 700);
}

export function canTransport(g: GameState, tag: Tag, from: number, to: number): string | null {
  const a = g.provinces[from], b = g.provinces[to];
  if (!a.coastal || !b.coastal) return 'Both provinces must be coastal';
  if (!a.waterBodies.some((w) => b.waterBodies.includes(w))) return 'No sea route';
  if (from === to) return 'Same province';
  const n = g.nations[tag];
  if (n.navy.bb + n.navy.cr + n.navy.cv <= 0 && !warAllies(g, tag).size) return 'You need a navy to transport troops';
  const mode = canEnter(g, tag, b);
  if (!mode) return 'Not at war with or allowed into the destination';
  const enemies = enemiesOf(g, tag);
  if (enemies.size && sideNavalPower(g, enemies) > (navalPower(g, tag) + 1) * 3) return 'Enemy fleets control the seas';
  return null;
}

export function orderTransport(g: GameState, units: Unit[], to: number): string | null {
  if (!units.length) return 'No units';
  const tag = units[0].owner;
  const from = units[0].prov;
  const err = canTransport(g, tag, from, to);
  if (err) return err;
  const turns = transportTurns(g, from, to);
  for (const u of units) {
    if (u.prov !== from) continue;
    u.transit = { from, to, turns, total: turns };
    u.moves = 0;
    u.path = [];
    u.entrench = 0;
  }
  touchUnits();
  return null;
}

/** Called once per turn: ships move, transports land (possibly fighting on the beach). */
export function processTransports(g: GameState) {
  const byDest = new Map<string, Unit[]>();
  for (const u of Object.values(g.units)) {
    if (!u.transit) continue;
    u.transit.turns--;
    if (u.transit.turns > 0) continue;
    const key = `${u.owner}:${u.transit.to}`;
    let l = byDest.get(key);
    if (!l) byDest.set(key, (l = []));
    l.push(u);
  }
  for (const group of byDest.values()) {
    const tag = group[0].owner;
    const to = group[0].transit!.to;
    const from = group[0].transit!.from;
    // interception
    const enemies = enemiesOf(g, tag);
    if (enemies.size) {
      const theirs = sideNavalPower(g, enemies);
      const mine = navalPower(g, tag) + 1;
      if (theirs > mine * 1.5 && rand(g) < 0.35) {
        for (const u of group) u.str -= 30;
        log(g, `Enemy warships intercept a ${g.nations[tag].adj} troop convoy!`, tag === g.player ? 'bad' : 'war', { tags: [tag] });
      }
    }
    const alive = group.filter((u) => u.str > 0);
    for (const u of group) if (u.str <= 0) delete g.units[u.id];
    if (!alive.length) continue;
    const q = g.provinces[to];
    const mode = canEnter(g, tag, q);
    if (mode === 'move') {
      for (const u of alive) {
        u.prov = to;
        u.transit = undefined;
      }
    } else if (mode === 'attack') {
      if (hostileUnitsIn(g, tag, to).length) {
        const rep = resolveBattle(g, alive, to);
        if (!rep.won) {
          // survivors fall back to the ships and return
          for (const u of alive) {
            if (!g.units[u.id]) continue;
            u.prov = from;
            u.transit = undefined;
            u.str = Math.max(1, u.str - 10);
          }
        }
      } else {
        for (const u of alive) {
          u.prov = to;
          u.transit = undefined;
          u.moves = 0;
        }
        setControl(g, to, tag);
      }
    } else {
      for (const u of alive) {
        u.prov = from;
        u.transit = undefined;
      }
    }
  }
  touchUnits();
}

// ---- per-turn upkeep --------------------------------------------------------------------------

export function turnUnitUpkeep(g: GameState, months: number) {
  const supplyCache = new Map<Tag, Set<number>>();
  // over-stacking attrition
  const count = new Map<number, number>();
  for (const u of Object.values(g.units)) if (!u.transit) count.set(u.prov, (count.get(u.prov) ?? 0) + 1);
  for (const u of Object.values(g.units)) {
    if (u.transit) continue;
    const c = count.get(u.prov) ?? 0;
    const lim = stackLimit(g.provinces[u.prov]);
    if (c > lim) u.str -= Math.min(15, 4 * (c / lim - 1) * 10) * Math.min(months, 2) * 0.5;
  }
  for (const u of Object.values(g.units)) {
    if (u.transit) continue;
    let s = supplyCache.get(u.owner);
    if (!s) supplyCache.set(u.owner, (s = computeSupply(g, u.owner)));
    u.oos = !s.has(u.prov);
    if (u.oos) {
      u.str -= 6 * months;
      if (u.str <= 0) {
        delete g.units[u.id];
        if (u.owner === g.player) log(g, `A division starved out of supply in ${g.provinces[u.prov].name}.`, 'bad', { prov: u.prov });
        continue;
      }
    }
    // entrenchment grows for units that held position
    if (u.moves >= maxMoves(u)) u.entrench = Math.min(maxEntrench(g, u.owner), u.entrench + 1);
    u.moves = maxMoves(u);
  }
  touchUnits();
}

/** Units standing where they no longer may (e.g. after peace) go home. */
export function evictUnits(g: GameState) {
  for (const u of Object.values(g.units)) {
    if (u.transit) continue;
    const p = g.provinces[u.prov];
    if (friendly(g, u.owner, p.controller) || atWar(g, u.owner, p.controller)) continue;
    const n = g.nations[u.owner];
    let home = n.capital && g.provinces[n.capital].controller === u.owner ? n.capital : 0;
    if (!home) home = g.provinces.find((q) => q.id && q.owner === u.owner && q.controller === u.owner)?.id ?? 0;
    if (!home) delete g.units[u.id];
    else {
      u.prov = home;
      u.path = [];
    }
  }
  touchUnits();
}

export function continuePaths(g: GameState, tag: Tag) {
  const groups = new Map<string, Unit[]>();
  for (const u of unitsOf(g, tag)) {
    if (!u.path.length || u.transit) continue;
    const key = `${u.prov}:${u.path.join(',')}`;
    let l = groups.get(key);
    if (!l) groups.set(key, (l = []));
    l.push(u);
  }
  for (const grp of groups.values()) {
    const next = g.provinces[grp[0].path[0]];
    // do not auto-attack defended provinces
    if (hostileUnitsIn(g, tag, next.id).length) {
      for (const u of grp) u.path = [];
      continue;
    }
    advance(g, grp);
  }
}

export function warsInvolving(g: GameState, tag: Tag) {
  return warsOf(g, tag);
}
