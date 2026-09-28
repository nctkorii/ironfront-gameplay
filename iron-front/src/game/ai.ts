import type { GameState, Nation, Tag, Unit, UnitType, War } from './types';
import { NATION_BY_TAG } from '../data/nations';
import type { TechCategory } from '../data/techs';
import { LAND_UNITS } from '../data/units';
import { getRel, hasTech, nowIndex, rand, shuffle } from './util';
import {
  armyStrength, atWar, enemiesOf, factionOf, friendly, hostileUnitsIn, isAtWar, navalPower, sideNavalPower, sideOf,
  touchUnits, unitsIn, unitsOf,
} from './query';
import {
  availableTechs, canConstruct, computeEconomy, queueBuild, queueConstruction, setResearch, techCost,
} from './economy';
import { canChangeLaw, changeLaw } from './politics';
import {
  aiAcceptsPeace, declareWar, defaultCapitulationTerms, doDiplomacy, diploCheck, endWar, hasClaimOn, isJustified,
  sideLeader, whitePeace, warScore, type PeaceTerms,
} from './diplomacy';
import { advance, canTransport, distanceField, findPath, landLinks, orderTransport, previewCombat, resolveBattle, stackLimit } from './military';

// ---- economy -------------------------------------------------------------------

const CAT_WEIGHT: Record<TechCategory, number> = { industry: 1.3, infantry: 1.1, artillery: 0.9, armor: 0.8, air: 0.7, naval: 0.6, doctrine: 0.9 };

function aiResearch(g: GameState, n: Nation) {
  if (n.research.tech) return;
  const opts = availableTechs(n);
  if (!opts.length) return;
  let best = opts[0], bestScore = -Infinity;
  for (const t of opts) {
    let w = CAT_WEIGHT[t.cat];
    if (t.cat === 'naval' && !n.major) w *= 0.3;
    if (t.cat === 'armor' && g.date.y >= 1914) w *= 1.4;
    if (t.cat === 'air' && g.date.y >= 1914) w *= 1.3;
    const score = w * 100 - techCost(g, n, t.id) + rand(g) * 10;
    if (score > bestScore) {
      bestScore = score;
      best = t;
    }
  }
  setResearch(g, n.tag, best.id);
}

function aiLaws(g: GameState, n: Nation) {
  const war = isAtWar(g, n.tag);
  const tryLaw = (id: string) => !canChangeLaw(g, n.tag, id) && changeLaw(g, n.tag, id);
  if (war) {
    if (n.laws.economy === 'laissez_faire' || n.laws.economy === 'mixed') tryLaw('war_economy') || tryLaw('partial_mob');
    else if (n.laws.economy === 'partial_mob') tryLaw('war_economy');
    if (n.manpower < 60 && (n.laws.conscription === 'volunteer' || n.laws.conscription === 'limited')) tryLaw('extensive');
    else if (n.manpower < 40 && n.laws.conscription === 'extensive') tryLaw('service');
  } else if (n.pp > 150) {
    if (n.laws.economy === 'war_economy' || n.laws.economy === 'total_war') tryLaw('mixed');
    if (n.laws.trade === 'autarky' && n.gov !== 'communist') tryLaw('export_focus');
  }
}

function aiConstruction(g: GameState, n: Nation, reserve: number) {
  const owned = g.provinces.filter((p) => p.id && p.owner === n.tag && p.controller === n.tag);
  let guard = 0;
  const maxOrders = n.money > reserve * 4 ? 8 : 4;
  while (n.money > reserve && guard++ < maxOrders) {
    const r = rand(g);
    const industryRich = n.industry > 150;
    const kind = industryRich ? (r < 0.65 ? 'factory' : r < 0.85 ? 'develop' : 'infra') : r < 0.8 ? 'develop' : 'factory';
    const candidates = owned
      .filter((p) => !canConstruct(g, n.tag, p.id, kind))
      .sort((a, b) => (kind === 'develop' ? a.dev - b.dev : b.dev - a.dev) + (rand(g) - 0.5) * 2);
    const p = candidates.find((q) => q.cores.includes(n.tag)) ?? candidates[0];
    if (!p) break;
    if (!queueConstruction(g, n.tag, p.id, kind)) break;
  }
}

function pickUnitType(g: GameState, n: Nation, units: Unit[]): UnitType {
  const count = (t: UnitType) => units.filter((u) => u.type === t).length + n.production.filter((p) => p.kind === t).length;
  const total = units.length + n.production.length + 1;
  if (hasTech(n, 'tanks') && !n.flags.oilShortage && count('tank') < total / 5 && n.industry > 60) return 'tank';
  if (hasTech(n, 'motorization') && !n.flags.oilShortage && count('mot') < total / 6) return 'mot';
  if (count('art') < total / 4) return 'art';
  if (g.date.y < 1915 && count('cav') < total / 9) return 'cav';
  return 'inf';
}

function frontProvince(g: GameState, n: Nation): number {
  const enemies = enemiesOf(g, n.tag);
  if (enemies.size) {
    for (const p of g.provinces) {
      if (!p.id || p.controller !== n.tag) continue;
      if (landLinks(p).some((x) => enemies.has(g.provinces[x].controller))) return p.id;
    }
  }
  return n.capital;
}

function aiProduction(g: GameState, n: Nation, econ: ReturnType<typeof computeEconomy>) {
  const def = NATION_BY_TAG[n.tag];
  const war = isAtWar(g, n.tag);
  const units = unitsOf(g, n.tag);
  const threat = [...new Set(g.provinces.filter((p) => p.id && p.owner === n.tag).flatMap((p) => p.neighbors.map((x) => g.provinces[x].owner)))]
    .filter((t) => t !== n.tag && getRel(g, n.tag, t) < -30).length;
  const base = def?.army ?? 2;
  const affordable = (econ.income * 0.3) / 0.55;
  const capF = n.gov === 'fascist' || n.gov === 'communist' ? 2.6 : n.gov === 'republic' ? 1.8 : 2.1;
  let target = Math.max(1, Math.min(base * capF, Math.max(base * 0.8, affordable)) * (war ? 1.6 : 1) * (1 + Math.min(3, threat) * 0.08));
  // do not let upkeep run away in peacetime
  const maxUpkeep = econ.income * (war ? 1.15 : 0.7);
  if (econ.upkeep > maxUpkeep) target = Math.min(target, units.length);
  let guard = 0;
  while (units.length + n.production.filter((p) => p.kind in LAND_UNITS).length < target && guard++ < 6) {
    const type = pickUnitType(g, n, units);
    if (!queueBuild(g, n.tag, type, frontProvince(g, n))) {
      if (type !== 'inf' && queueBuild(g, n.tag, 'inf', frontProvince(g, n))) continue;
      break;
    }
  }

  // navy
  if (n.major && g.provinces.some((p) => p.owner === n.tag && p.coastal)) {
    const bbQueued = n.production.filter((p) => p.kind === 'bb').length;
    const maxOther = Math.max(0, ...Object.values(g.nations).filter((o) => o.alive && o.tag !== n.tag).map((o) => o.navy.bb));
    let bbTarget = (def?.navy?.[0] ?? 0) * (1 + (g.date.y - 1900) * 0.02);
    if (n.tag === 'GBR') bbTarget = Math.max(bbTarget, maxOther * 1.6);
    if (n.tag === 'GER' && g.date.y >= 1900) bbTarget = Math.max(bbTarget, g.nations.GBR.navy.bb * 0.6);
    if (n.navy.bb + bbQueued < bbTarget && n.money > 150 && n.industry > 150 && bbQueued < 2) queueBuild(g, n.tag, 'bb');
    if (n.navy.cr < n.navy.bb * 1.2 && n.money > 60 && n.industry > 60 && !n.production.some((p) => p.kind === 'cr')) queueBuild(g, n.tag, 'cr');
    if (war && hasTech(n, 'submarines') && sideNavalPower(g, enemiesOf(g, n.tag)) > navalPower(g, n.tag) && n.navy.sub < 30) queueBuild(g, n.tag, 'sub');
  }
  // air
  if (hasTech(n, 'fighters')) {
    const div = units.length;
    if (n.air.ftr + n.production.filter((p) => p.kind === 'ftr').length < div * 0.3) queueBuild(g, n.tag, 'ftr');
    if (hasTech(n, 'bombers') && n.air.bmb + n.production.filter((p) => p.kind === 'bmb').length < div * 0.1) queueBuild(g, n.tag, 'bmb');
  }
}

// ---- diplomacy --------------------------------------------------------------------

function strengthOfSide(g: GameState, tags: Iterable<Tag>) {
  let s = 0;
  for (const t of tags) s += armyStrength(g, t) + g.nations[t].last.industryDelta * 0.5;
  return s;
}

function defendersOf(g: GameState, target: Tag): Set<Tag> {
  const s = new Set<Tag>([target]);
  const f = factionOf(g, target);
  if (f) for (const m of f.members) s.add(m);
  for (const o of Object.values(g.nations)) if (o.alive && o.guarantees.includes(target)) s.add(o.tag);
  return s;
}

function neighboursOf(g: GameState, tag: Tag): Set<Tag> {
  const s = new Set<Tag>();
  for (const p of g.provinces) {
    if (!p.id || p.owner !== tag) continue;
    for (const nb of landLinks(p)) {
      const o = g.provinces[nb].owner;
      if (o !== tag) s.add(o);
    }
  }
  return s;
}

function aiDiplomacy(g: GameState, n: Nation) {
  const war = isAtWar(g, n.tag);
  // relations upkeep with friends
  if (n.pp > 90 && rand(g) < 0.3) {
    const friends = Object.values(g.nations).filter((o) => o.alive && o.tag !== n.tag && getRel(g, n.tag, o.tag) > 10 && getRel(g, n.tag, o.tag) < 70);
    if (friends.length) {
      const f = friends[Math.floor(rand(g) * friends.length)];
      if (!diploCheck(g, n.tag, f.tag, 'improve')) doDiplomacy(g, n.tag, f.tag, 'improve');
    }
  }
  if (war) return;

  // opportunistic wars (limited when historical AI is on)
  const y = g.date.y;
  const radical = n.gov === 'fascist' || n.gov === 'communist';
  if (y < 1901 || n.warSupport < 40) return;
  if (g.settings.historicalAI && (y < 1920 && !radical)) return;
  // the great powers follow the historical script
  if (g.settings.historicalAI && n.major) return;
  if (n.justify) return;
  const targets = [...neighboursOf(g, n.tag)].filter((t) => g.nations[t]?.alive && t !== g.player);
  for (const t of shuffle(g, targets)) {
    const tn = g.nations[t];
    if (atWar(g, n.tag, t) || isAtWar(g, t)) continue;
    if (n.faction && n.faction === tn.faction) continue;
    const defs = defendersOf(g, t);
    if (defs.has(n.tag)) continue;
    const mine = new Set<Tag>([n.tag]);
    const ratio = strengthOfSide(g, mine) / Math.max(1, strengthOfSide(g, defs));
    const historicalLock = g.settings.historicalAI && (tn.major || [...defs].some((d) => g.nations[d].major)) && n.gov !== 'fascist' && n.gov !== 'communist';
    if (historicalLock) continue;
    const claims = hasClaimOn(g, n.tag, t);
    if (diploCheck(g, n.tag, t, 'war')) continue;
    if (g.settings.historicalAI && !claims && !radical && !n.wargoals.includes(t)) continue;
    const appetite = n.aggression * (n.gov === 'fascist' ? 1.6 : 1) * (claims ? 1.5 : 0.6);
    if (ratio > 2.2 && rand(g) < appetite * 0.05) {
      if (isJustified(g, n.tag, t)) {
        if (!diploCheck(g, n.tag, t, 'war')) declareWar(g, n.tag, t);
      } else if (!diploCheck(g, n.tag, t, 'justify')) doDiplomacy(g, n.tag, t, 'justify');
      break;
    }
  }
}

// ---- peace ---------------------------------------------------------------------------

export function aiPeace(g: GameState) {
  const now = nowIndex(g);
  for (const war of [...g.wars]) {
    if (!g.wars.includes(war)) continue;
    const months = now - war.started;
    const score = warScore(g, war);
    const aLead = sideLeader(g, war, 'A'), dLead = sideLeader(g, war, 'D');
    const playerSide = sideOf(war, g.player);
    if (playerSide) {
      const playerIsLeader = (playerSide === 'A' ? aLead : dLead) === g.player;
      if (!playerIsLeader) continue; // the AI leader decides for the alliance
      const key = `peace_offer:${war.id}`;
      if (war.total || (g.flags[key] ?? -99) > now - 12 || months < 6) continue;
      const pScore = playerSide === 'A' ? score : -score;
      if (pScore >= 45) {
        // AI begs for peace: hand over what the player holds
        const loser = playerSide === 'A' ? dLead : aLead;
        const terms = defaultCapitulationTerms(g, war, loser);
        terms.reparations = terms.reparations.map((r) => ({ ...r, share: 0.1, months: 36 }));
        g.flags[key] = now;
        g.pending.push({
          id: g.nextPendingId++, kind: 'peace_offer', title: 'Peace Offer',
          desc: `${g.nations[loser].name} sues for peace in the ${war.name}. They offer to cede the territory we hold that we claim, free subject peoples, and pay reparations.`,
          options: [{ label: 'Accept their surrender' }, { label: 'Fight on to total victory' }],
          data: { war: war.id, terms },
        });
      } else if (pScore <= -55 && months >= 12) {
        const winner = playerSide === 'A' ? dLead : aLead;
        const terms = defaultCapitulationTerms(g, war, g.player);
        g.flags[key] = now;
        g.pending.push({
          id: g.nextPendingId++, kind: 'peace_offer', title: 'Terms Demanded',
          desc: `${g.nations[winner].name} demands our surrender in the ${war.name}: we must cede the territory they occupy that they claim, free subject peoples and pay reparations. Refusing means the war goes on.`,
          options: [{ label: 'Accept their terms' }, { label: 'Never!' }],
          data: { war: war.id, terms },
        });
      } else if (months >= 36 && Math.abs(pScore) < 15 && g.nations[playerSide === 'A' ? dLead : aLead].warExhaustion > 30) {
        g.flags[key] = now;
        g.pending.push({
          id: g.nextPendingId++, kind: 'peace_offer', title: 'White Peace Offered',
          desc: `Exhausted by the ${war.name}, the enemy proposes a return to the status quo.`,
          options: [{ label: 'Accept white peace' }, { label: 'Continue the war' }],
          data: { war: war.id, terms: { cede: [], reparations: [], release: [] } },
        });
      }
      continue;
    }
    if (war.total) continue;
    if (war.goal?.type === 'capture' && war.goal.provinces.every((p) => war.attackers.includes(g.provinces[p].controller))) continue;
    if (months < 10) continue;
    if (Math.abs(score) >= 45) {
      const loser = score > 0 ? dLead : aLead;
      const terms = defaultCapitulationTerms(g, war, loser);
      terms.reparations = terms.reparations.map((r) => ({ ...r, share: 0.1, months: 36 }));
      if (aiAcceptsPeace(g, war, terms, score > 0) || months > 48) endWar(g, war, terms, 'peace');
    } else if ((months >= 30 && Math.abs(score) < 20) || months >= 72) whitePeace(g, war);
  }
}

export function aiRespondToPlayerPeace(g: GameState, war: War, terms: PeaceTerms, playerIsAttacker: boolean) {
  return aiAcceptsPeace(g, war, terms, playerIsAttacker);
}

// ---- military --------------------------------------------------------------------------

function stacksByProvince(units: Unit[]) {
  const m = new Map<number, Unit[]>();
  for (const u of units) {
    if (u.transit) continue;
    let l = m.get(u.prov);
    if (!l) m.set(u.prov, (l = []));
    l.push(u);
  }
  return m;
}

function aiMilitary(g: GameState, n: Nation) {
  const tag = n.tag;
  const enemies = enemiesOf(g, tag);
  let units = unitsOf(g, tag).filter((u) => !u.transit);
  for (const u of units) u.path = [];
  if (!units.length) return;

  if (enemies.size) {
    const threshold = 1.05 + (1 - n.aggression) * 0.35;
    // 1. attacks
    const stacks = stacksByProvince(units);
    const targets = new Map<number, number[]>(); // enemy prov -> my provinces adjacent
    for (const [prov] of stacks) {
      for (const nb of landLinks(g.provinces[prov])) {
        const q = g.provinces[nb];
        if (!enemies.has(q.controller) && !hostileUnitsIn(g, tag, nb).length) continue;
        if (!atWar(g, tag, q.controller) && !hostileUnitsIn(g, tag, nb).length) continue;
        let l = targets.get(nb);
        if (!l) targets.set(nb, (l = []));
        l.push(prov);
      }
    }
    const order = [...targets.keys()].sort((a, b) => g.provinces[b].vp - g.provinces[a].vp + (rand(g) - 0.5) * 3);
    for (const tgt of order) {
      const froms = targets.get(tgt)!;
      const defenders = hostileUnitsIn(g, tag, tgt);
      const avail: Unit[] = [];
      for (const f of froms) {
        const here = (stacks.get(f) ?? []).filter((u) => g.units[u.id] && u.moves > 0 && u.prov === f);
        // keep one defender back if the province borders other enemy ground
        const exposed = landLinks(g.provinces[f]).some((x) => x !== tgt && hostileUnitsIn(g, tag, x).length);
        avail.push(...(exposed && here.length > 1 ? here.slice(1) : exposed ? [] : here));
      }
      if (!avail.length) continue;
      if (!defenders.length) {
        const q = g.provinces[tgt];
        if (!atWar(g, tag, q.controller)) continue;
        const u = avail.sort((a, b) => a.str - b.str)[0];
        u.path = [tgt];
        advance(g, [u]);
        continue;
      }
      // commit the strongest units, but do not pile everything into one battle
      avail.sort((a, b) => b.str * LAND_UNITS[b.type].atk - a.str * LAND_UNITS[a.type].atk);
      const cap = Math.min(stackLimit(g.provinces[tgt]), Math.max(6, defenders.length * 2 + 2));
      avail.length = Math.min(avail.length, cap);
      const prev = previewCombat(g, avail, tgt);
      if (prev.ratio >= threshold) {
        // units from different provinces fight together
        const rep = resolveBattle(g, avail, tgt);
        if (!rep.won) continue;
      }
    }

    // 2. reinforce the front: every front province gets troops in proportion to the threat it faces
    units = unitsOf(g, tag).filter((u) => !u.transit && u.moves > 0);
    const front: number[] = [];
    const desired = new Map<number, number>();
    for (const p of g.provinces) {
      if (!p.id || !friendly(g, tag, p.controller) || enemies.has(p.controller)) continue;
      if (p.controller !== tag && p.owner !== tag) continue;
      let threat = 0;
      for (const nb of landLinks(p)) {
        const q = g.provinces[nb];
        if (enemies.has(q.controller)) threat += 1 + 0.7 * hostileUnitsIn(g, tag, nb).length;
      }
      if (threat > 0) {
        front.push(p.id);
        desired.set(p.id, Math.max(1, Math.min(stackLimit(p), Math.round(1 + threat * 0.6))));
      }
    }
    if (front.length) {
      const mineIn = (prov: number) => unitsIn(g, prov).filter((x) => x.owner === tag).length;
      const deficit = new Map<number, number>();
      for (const f of front) deficit.set(f, (desired.get(f) ?? 1) - mineIn(f));
      const capitalGuard = Math.min(3, Math.ceil(units.length * 0.08));
      // who may move: surplus on the front line and everyone in the rear (minus the capital guard)
      const movable: Unit[] = [];
      const kept = new Map<number, number>();
      for (const u of units) {
        const k = kept.get(u.prov) ?? 0;
        const keep = desired.has(u.prov) ? desired.get(u.prov)! : u.prov === n.capital ? capitalGuard : 0;
        if (k < keep) kept.set(u.prov, k + 1);
        else movable.push(u);
      }
      const distCache = new Map<number, Map<number, number>>();
      const distTo = (f: number) => {
        let d = distCache.get(f);
        if (!d) distCache.set(f, (d = distanceField(g, tag, [f], 25)));
        return d;
      };
      for (const u of movable) {
        let best = -1, bestScore = -Infinity;
        for (const f of front) {
          const def = deficit.get(f)!;
          if (def <= 0 && f !== u.prov) continue;
          const d = distTo(f).get(u.prov);
          if (d == null) continue;
          const score = def * 2 - d + rand(g) * 0.5;
          if (score > bestScore) {
            bestScore = score;
            best = f;
          }
        }
        if (best < 0 || best === u.prov) continue;
        const path = findPath(g, tag, u.prov, best, 40);
        if (!path || !path.length) continue;
        u.path = path;
        advance(g, [u]);
        deficit.set(best, (deficit.get(best) ?? 0) - 1);
      }
    } else if (rand(g) < 0.2 && navalPower(g, tag) >= sideNavalPower(g, enemies) * 1.2) {
      // no land front: consider a naval landing
      const enemyList = [...enemies];
      const coastalStacks = [...stacksByProvince(unitsOf(g, tag).filter((u) => !u.transit && u.moves > 0))].filter(([p]) => g.provinces[p].coastal);
      if (coastalStacks.length) {
        const [from, stack] = coastalStacks.sort((a, b) => b[1].length - a[1].length)[0];
        const cands = g.provinces.filter((p) => p.id && p.coastal && enemyList.includes(p.controller) && !hostileUnitsIn(g, tag, p.id).length && !canTransport(g, tag, from, p.id));
        if (cands.length) {
          cands.sort((a, b) => hostileUnitsIn(g, tag, a.id).length - hostileUnitsIn(g, tag, b.id).length + (b.vp - a.vp) * 0.1);
          const send = stack.slice(0, Math.min(6, Math.max(1, stack.length - 1)));
          if (stack.length > 1 || from !== n.capital) orderTransport(g, send, cands[0].id);
        }
      }
    }
    return;
  }

  // peacetime deployment: every few turns, spread along threatened borders
  if (g.turn % 3 !== n.tag.charCodeAt(0) % 3) return;
  const weights = new Map<number, number>();
  for (const p of g.provinces) {
    if (!p.id || p.owner !== n.tag || p.controller !== n.tag) continue;
    let w = p.id === n.capital ? 1.5 : 0;
    for (const nb of landLinks(p)) {
      const o = g.provinces[nb].owner;
      if (o === n.tag) continue;
      const rel = getRel(g, n.tag, o);
      const on = g.nations[o];
      w += (rel < -20 ? 1.5 : rel < 20 ? 0.5 : 0.1) * (on?.major ? 1.5 : 0.7);
    }
    if (w > 0) weights.set(p.id, w);
  }
  if (!weights.size) return;
  const total = [...weights.values()].reduce((a, b) => a + b, 0);
  const all = unitsOf(g, tag).filter((u) => !u.transit);
  const want = new Map<number, number>();
  for (const [p, w] of weights) want.set(p, Math.floor((w / total) * all.length));
  const have = stacksByProvince(all);
  const surplus: Unit[] = [];
  for (const [p, l] of have) {
    const w = want.get(p) ?? 0;
    if (l.length > w + 1) surplus.push(...l.slice(w));
  }
  const deficits = [...want].filter(([p, w]) => (have.get(p)?.length ?? 0) < w).map(([p]) => p);
  for (const u of shuffle(g, surplus).slice(0, 6)) {
    const target = deficits.find((p) => (have.get(p)?.length ?? 0) < (want.get(p) ?? 0));
    if (!target) break;
    const path = findPath(g, tag, u.prov, target, 40);
    if (!path) continue;
    u.path = path;
    advance(g, [u]);
    const l = have.get(target) ?? [];
    l.push(u);
    have.set(target, l);
  }
}

/** Keep the books balanced in peacetime: demobilise and scrap when running a deficit. */
function aiBudget(g: GameState, n: Nation, econ: ReturnType<typeof computeEconomy>) {
  if (isAtWar(g, n.tag)) return;
  if (econ.net >= 0 || n.money > econ.upkeep * 12) return;
  const tryLaw = (id: string) => !canChangeLaw(g, n.tag, id) && changeLaw(g, n.tag, id);
  if (n.laws.economy !== 'laissez_faire' && n.laws.economy !== 'mixed') tryLaw('mixed');
  let deficit = -econ.net;
  const units = unitsOf(g, n.tag).sort((a, b) => a.str - b.str);
  const minUnits = Math.max(1, Math.round((NATION_BY_TAG[n.tag]?.army ?? 2) * 0.6));
  while (deficit > 0 && units.length > minUnits) {
    const u = units.shift()!;
    delete g.units[u.id];
    deficit -= LAND_UNITS[u.type].upkeep;
  }
  touchUnits();
  while (deficit > 0 && n.navy.cr > 2) {
    n.navy.cr--;
    deficit -= 0.15;
  }
  while (deficit > 0 && n.navy.bb > 2 && !n.major) {
    n.navy.bb--;
    deficit -= 0.5;
  }
  n.production = n.production.filter((p) => !(p.kind === 'bb' && p.months > 6 && deficit > 0));
}

// ---- entry point -----------------------------------------------------------------------

export function aiTurn(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  if (!n?.alive || tag === g.player) return;
  const econ = computeEconomy(g, tag);
  aiResearch(g, n);
  aiLaws(g, n);
  const reserve = Math.max(30, econ.upkeep * 4);
  aiBudget(g, n, econ);
  if (econ.net > -2 || isAtWar(g, tag)) aiProduction(g, n, econ);
  if (econ.net > 0) aiConstruction(g, n, reserve + 20);
  aiDiplomacy(g, n);
  aiMilitary(g, n);
}
