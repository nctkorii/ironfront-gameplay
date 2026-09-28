import type { GameState, Nation, Tag, War, WarGoal } from './types';
import { addRel, clamp, getRel, log, nationName, nowIndex, rand, relKey, touchMods } from './util';
import {
  armyStrength, atWar, enemiesOf, factionOf, isAtWar, sameFaction, sideOf, totalVP, touchUnits, unitsOf, warAllies, warsOf,
} from './query';
import { evictUnits } from './military';
import { validateLaws } from './politics';

// ---- province transfers --------------------------------------------------------------

export function transferProvince(g: GameState, prov: number, to: Tag) {
  const p = g.provinces[prov];
  const from = p.owner;
  if (from === to) {
    p.controller = to;
    return;
  }
  p.owner = to;
  p.controller = to;
  const fn = g.nations[from];
  if (fn && fn.capital === prov) {
    const next = g.provinces.filter((q) => q.id && q.owner === from).sort((a, b) => b.vp - a.vp)[0];
    fn.capital = next ? next.id : 0;
  }
  fn?.construction.splice(0, fn.construction.length, ...fn.construction.filter((c) => c.prov !== prov));
  g.flags.mapDirty = 1;
}

export function releaseNation(g: GameState, tag: Tag, from?: Tag, provs?: number[]): boolean {
  const n = g.nations[tag];
  if (!n) return false;
  const list = provs ?? g.provinces.filter((p) => p.id && p.cores.includes(tag) && (!from || p.owner === from)).map((p) => p.id);
  if (!list.length) return false;
  const wasAlive = n.alive;
  for (const id of list) {
    const old = g.provinces[id].owner;
    transferProvince(g, id, tag);
    // the former ruler loses its core on the released land
    const p = g.provinces[id];
    if (old !== tag) p.cores = p.cores.filter((c) => c !== old);
    if (!p.cores.includes(tag)) p.cores.push(tag);
    p.colony = false;
  }
  if (!wasAlive) {
    n.alive = true;
    const best = list.map((id) => g.provinces[id]).sort((a, b) => b.vp + b.dev - (a.vp + a.dev))[0];
    n.capital = best.id;
    n.money = 30 + list.length * 10;
    n.industry = 20;
    n.manpower = 60;
    n.stability = 55;
    n.warSupport = 35;
    n.coreVP = g.provinces.reduce((s, p) => s + (p.cores.includes(tag) ? p.vp : 0), 0);
    n.faction = null;
    n.wargoals = [];
    n.reparations = [];
    const units = Math.max(1, Math.min(4, Math.round(list.length / 2)));
    for (let i = 0; i < units; i++) {
      const id = g.nextUnitId++;
      g.units[id] = { id, owner: tag, type: 'inf', prov: list[i % list.length], str: 80, moves: 0, entrench: 0, exp: 0, path: [], };
    }
    touchUnits();
    for (const t of Object.keys(g.nations)) if (t !== tag && g.nations[t].alive) addRel(g, tag, t, 0);
  } else if (!n.capital || g.provinces[n.capital].owner !== tag) {
    n.capital = list[0];
  }
  if (from) addRel(g, tag, from, -30);
  log(g, `${n.name} ${wasAlive ? 'gains new territory' : 'declares its independence'}${from ? ` from ${nationName(g, from)}` : ''}.`, 'event', { tags: [tag], prov: n.capital });
  touchMods();
  return true;
}

export function annexNation(g: GameState, tag: Tag, by: Tag) {
  for (const p of g.provinces) if (p.id && p.owner === tag) transferProvince(g, p.id, by);
  killNation(g, tag, `${nationName(g, tag)} has been annexed by ${nationName(g, by)}.`);
}

export function killNation(g: GameState, tag: Tag, msg?: string) {
  const n = g.nations[tag];
  if (!n?.alive) return;
  n.alive = false;
  for (const u of unitsOf(g, tag)) delete g.units[u.id];
  touchUnits();
  for (const w of g.wars) {
    w.attackers = w.attackers.filter((t) => t !== tag);
    w.defenders = w.defenders.filter((t) => t !== tag);
  }
  for (const f of g.factions) f.members = f.members.filter((m) => m !== tag);
  g.factions = g.factions.filter((f) => f.members.length > 0);
  for (const f of g.factions) if (!f.members.includes(f.leader)) f.leader = f.members[0];
  n.faction = null;
  for (const other of Object.values(g.nations)) {
    other.guarantees = other.guarantees.filter((t) => t !== tag);
    other.access = other.access.filter((t) => t !== tag);
    other.reparations = other.reparations.filter((r) => r.to !== tag);
  }
  // wars with nobody left on one side end
  for (const w of [...g.wars]) if (!w.attackers.length || !w.defenders.length) endWar(g, w, { cede: [], reparations: [], release: [] }, 'collapse');
  log(g, msg ?? `${n.name} has ceased to exist.`, 'event', { tags: [tag] });
  if (tag === g.player) g.gameOver = { reason: `${n.name} has been wiped off the map.`, victory: false };
}

export function checkDeaths(g: GameState) {
  for (const n of Object.values(g.nations)) {
    if (!n.alive) continue;
    const owns = g.provinces.some((p) => p.id && p.owner === n.tag);
    if (!owns) killNation(g, n.tag);
    else if (!n.capital || g.provinces[n.capital].owner !== n.tag) {
      const next = g.provinces.filter((q) => q.id && q.owner === n.tag).sort((a, b) => b.vp - a.vp)[0];
      if (next) n.capital = next.id;
    }
  }
}

// ---- wars ---------------------------------------------------------------------------------

export function hasClaimOn(g: GameState, a: Tag, b: Tag) {
  return g.provinces.some((p) => p.id && p.owner === b && (p.cores.includes(a) || p.claims.includes(a)));
}

export function isJustified(g: GameState, a: Tag, b: Tag) {
  return g.nations[a].wargoals.includes(b) || hasClaimOn(g, a, b);
}

export function canDeclareWar(g: GameState, a: Tag, b: Tag): string | null {
  const na = g.nations[a], nb = g.nations[b];
  if (!nb?.alive || a === b) return 'Invalid target';
  if (atWar(g, a, b)) return 'Already at war';
  if (sameFaction(g, a, b)) return 'You are allies';
  if (na.naps.some((x) => x.tag === b && x.until > nowIndex(g))) return 'Non-aggression pact in force';
  if ((g.flags[`truce:${relKey(a, b)}`] ?? 0) > nowIndex(g)) return 'Truce after the last war';
  if (na.gov === 'republic' && na.warSupport < 45 && !g.flags.ignoreWS) return 'Democracies need 45% war support to declare war';
  return null;
}

export function declareWar(
  g: GameState, attacker: Tag, target: Tag,
  opts: { name?: string; goal?: WarGoal; noPenalty?: boolean; callAllies?: boolean; isolated?: boolean; total?: boolean } = {},
): War | null {
  if (atWar(g, attacker, target)) return null;
  const na = g.nations[attacker], nt = g.nations[target];
  if (!na?.alive || !nt?.alive) return null;
  const justified = opts.noPenalty || isJustified(g, attacker, target);
  if (!justified) {
    na.stability -= 10;
    na.warSupport -= 5;
    for (const o of Object.values(g.nations)) if (o.alive && o.tag !== attacker && o.tag !== target) addRel(g, attacker, o.tag, -8);
  }
  na.naps = na.naps.filter((x) => x.tag !== target);
  nt.naps = nt.naps.filter((x) => x.tag !== attacker);
  na.wargoals = na.wargoals.filter((t) => t !== target);
  const war: War = {
    id: g.nextWarId++,
    name: opts.name ?? `${na.adj}–${nt.adj} War`,
    attackers: [attacker],
    defenders: [target],
    started: nowIndex(g),
    goal: opts.goal ?? null,
    battleScore: 0,
    casualties: {},
    capitulated: [],
    total: opts.total,
  };
  g.wars.push(war);
  addRel(g, attacker, target, -60);
  log(g, `${na.name} declares war on ${nt.name}!`, 'war', { tags: [attacker, target], prov: nt.capital });

  if (opts.isolated) {
    touchMods();
    return war;
  }
  // defenders: faction mates and guarantors join automatically
  const defFaction = factionOf(g, target);
  const joiners = new Set<Tag>();
  if (defFaction) for (const m of defFaction.members) joiners.add(m);
  for (const o of Object.values(g.nations)) if (o.alive && o.guarantees.includes(target)) joiners.add(o.tag);
  for (const t of joiners) {
    if (t === target || t === attacker) continue;
    if (sameFaction(g, t, attacker)) continue;
    joinWar(g, war, t, 'D');
  }
  // attackers: faction mates are asked
  if (opts.callAllies !== false) {
    const atkFaction = factionOf(g, attacker);
    if (atkFaction) {
      for (const m of atkFaction.members) {
        if (m === attacker || sideOf(war, m)) continue;
        if (m === g.player) {
          g.pending.push({
            id: g.nextPendingId++, kind: 'call_to_arms', title: 'Call to Arms',
            desc: `Our ally ${na.name} has gone to war against ${nt.name} and asks us to join the ${war.name}. Refusing will anger them and may break the ${atkFaction.name}.`,
            options: [{ label: 'Honour the alliance', tooltip: 'Join the war on their side' }, { label: 'Stay out of it', tooltip: '−40 relations, leave the faction' }],
            data: { war: war.id, side: 'A', ally: attacker },
          });
        } else if (evaluateCallToArms(g, m, war, 'A')) joinWar(g, war, m, 'A');
        else addRel(g, m, attacker, -15);
      }
    }
  }
  touchMods();
  return war;
}

export function evaluateCallToArms(g: GameState, tag: Tag, war: War, side: 'A' | 'D'): boolean {
  const n = g.nations[tag];
  const enemies = side === 'A' ? war.defenders : war.attackers;
  const friends = side === 'A' ? war.attackers : war.defenders;
  let score = 30 + n.aggression * 30 + (n.warSupport - 40) * 0.5;
  for (const e of enemies) {
    score -= getRel(g, tag, e) * 0.3;
    if (hasClaimOn(g, tag, e)) score += 15;
  }
  for (const f of friends) score += getRel(g, tag, f) * 0.2;
  if (n.flags.neutral) score -= 100;
  return score > 45;
}

export function joinWar(g: GameState, war: War, tag: Tag, side: 'A' | 'D') {
  if (sideOf(war, tag) || war.capitulated.includes(tag)) return;
  const n = g.nations[tag];
  if (!n?.alive) return;
  const mySide = side === 'A' ? war.attackers : war.defenders;
  const other = side === 'A' ? war.defenders : war.attackers;
  // do not join against an existing war ally
  if (other.some((t) => warAllies(g, tag).has(t))) return;
  mySide.push(tag);
  for (const e of other) addRel(g, tag, e, -40);
  const lead = sideLeader(g, war, side);
  log(g, lead === tag ? `${n.name} joins the ${war.name}.` : `${n.name} joins the ${war.name} alongside ${nationName(g, lead)}.`, 'war', { tags: [tag] });
}

/** The strongest nation on a side leads it (negotiates peace, receives reparations). */
export function sideLeader(g: GameState, war: War, side: 'A' | 'D'): Tag {
  const list = side === 'A' ? war.attackers : war.defenders;
  let best = list[0], bestV = -1;
  for (const t of list) {
    const n = g.nations[t];
    if (!n?.alive) continue;
    const v = totalVP(g, t) + n.last.industryDelta * 2 + (n.major ? 50 : 0);
    if (v > bestV) {
      bestV = v;
      best = t;
    }
  }
  return best;
}

export function warScore(g: GameState, war: War): number {
  // positive favours the attackers
  const occ = (occupiers: Tag[], owners: Tag[]) => {
    let taken = 0, total = 0;
    for (let i = 1; i < g.provinces.length; i++) {
      const p = g.provinces[i];
      if (!owners.includes(p.owner)) continue;
      const w = p.vp + 0.5;
      total += w;
      if (occupiers.includes(p.controller)) taken += w;
    }
    return total ? taken / total : 0;
  };
  const a = occ(war.attackers, war.defenders);
  const d = occ(war.defenders, war.attackers);
  return clamp(Math.round((a - d) * 150 + war.battleScore), -100, 100);
}

export interface PeaceTerms {
  cede: { prov: number; to: Tag }[];
  reparations: { from: Tag; to: Tag; share: number; months: number }[];
  release: { tag: Tag; from: Tag; provs: number[] }[];
}

export function applyTerms(g: GameState, terms: PeaceTerms) {
  for (const c of terms.cede) {
    transferProvince(g, c.prov, c.to);
    const p = g.provinces[c.prov];
    if (!p.cores.includes(c.to) && !p.claims.includes(c.to) && !p.colony) p.claims = p.claims.filter((x) => x !== c.to);
  }
  for (const r of terms.release) releaseNation(g, r.tag, r.from, r.provs);
  for (const r of terms.reparations) {
    const n = g.nations[r.from];
    if (!n?.alive || r.from === r.to) continue;
    n.reparations.push({ to: r.to, share: r.share, months: r.months });
    log(g, `${n.name} must pay ${Math.round(r.share * 100)}% of its income in reparations to ${nationName(g, r.to)} for ${Math.round(r.months / 12)} years.`, 'econ', { tags: [r.from, r.to] });
  }
}

export function restoreControl(g: GameState) {
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.controller !== p.owner && !atWar(g, p.controller, p.owner)) {
      p.controller = p.owner;
      g.flags.mapDirty = 1;
    }
  }
}

export function endWar(g: GameState, war: War, terms: PeaceTerms, reason: 'peace' | 'white' | 'capitulation' | 'collapse' = 'peace') {
  const idx = g.wars.indexOf(war);
  if (idx < 0) return;
  g.wars.splice(idx, 1);
  for (const a of war.attackers) for (const d of war.defenders) g.flags[`truce:${relKey(a, d)}`] = nowIndex(g) + 60;
  applyTerms(g, terms);
  restoreControl(g);
  evictUnits(g);
  for (const t of [...war.attackers, ...war.defenders]) {
    const n = g.nations[t];
    if (!n?.alive) continue;
    if (!isAtWar(g, t)) validateLaws(g, t);
  }
  const text =
    reason === 'white' ? `The ${war.name} ends in a white peace.` :
    reason === 'collapse' ? `The ${war.name} is over.` :
    `Peace is signed, ending the ${war.name}.`;
  log(g, text, 'diplo', { tags: [...war.attackers, ...war.defenders] });
  g.flags[`war_over:${war.id}`] = 1;
  g.flags.mapDirty = 1;
  checkDeaths(g);
}

/** Remove one participant from a war (separate peace). */
export function leaveWar(g: GameState, war: War, tag: Tag) {
  const opp = war.attackers.includes(tag) ? war.defenders : war.attackers;
  for (const o of opp) g.flags[`truce:${relKey(tag, o)}`] = nowIndex(g) + 60;
  war.attackers = war.attackers.filter((t) => t !== tag);
  war.defenders = war.defenders.filter((t) => t !== tag);
  if (!war.attackers.length || !war.defenders.length) {
    endWar(g, war, { cede: [], reparations: [], release: [] }, 'peace');
    return;
  }
  restoreControl(g);
  evictUnits(g);
  if (!isAtWar(g, tag)) validateLaws(g, tag);
}

/** Terms imposed on a defeated nation: lost cores and colonies go to the victors; subject peoples are freed. */
export function defaultCapitulationTerms(g: GameState, war: War, loser: Tag): PeaceTerms {
  const side = sideOf(war, loser)!;
  const winners = side === 'A' ? war.defenders : war.attackers;
  const leader = sideLeader(g, war, side === 'A' ? 'D' : 'A');
  const terms: PeaceTerms = { cede: [], reparations: [], release: [] };
  const releases = new Map<Tag, number[]>();
  for (let i = 1; i < g.provinces.length; i++) {
    const p = g.provinces[i];
    if (p.owner !== loser) continue;
    if (!winners.includes(p.controller)) continue;
    const coreWinner = winners.find((w) => p.cores.includes(w) && g.nations[w]?.alive);
    const claimWinner = winners.find((w) => p.claims.includes(w) && g.nations[w]?.alive);
    const dormant = p.cores.find((c) => c !== loser && g.nations[c] && !g.nations[c].alive && !g.nations[c].major);
    if (coreWinner) terms.cede.push({ prov: p.id, to: coreWinner });
    else if (claimWinner && claimWinner === p.controller) terms.cede.push({ prov: p.id, to: claimWinner });
    else if (dormant) {
      let l = releases.get(dormant);
      if (!l) releases.set(dormant, (l = []));
      l.push(p.id);
    } else if (!p.cores.includes(loser)) terms.cede.push({ prov: p.id, to: p.controller });
  }
  for (const [tag, provs] of releases) terms.release.push({ tag, from: loser, provs });
  if (leader && leader !== loser) terms.reparations.push({ from: loser, to: leader, share: 0.15, months: 60 });
  return terms;
}

export type CapitulationHook = (g: GameState, war: War, loser: Tag) => boolean;
export const capitulationHooks: CapitulationHook[] = [];

export function capitulate(g: GameState, war: War, loser: Tag) {
  const n = g.nations[loser];
  if (!sideOf(war, loser)) return;
  war.capitulated.push(loser);
  g.flags[`capitulated:${loser}`] = nowIndex(g) + 1;
  log(g, `${n.name} capitulates!`, 'war', { tags: [loser], prov: n.capital });
  for (const h of capitulationHooks) if (h(g, war, loser)) return;
  const side = sideOf(war, loser)!;
  const mySide = side === 'A' ? war.attackers : war.defenders;
  const terms = defaultCapitulationTerms(g, war, loser);
  n.stability = Math.max(n.stability, 30);
  n.warExhaustion *= 0.5;
  if (mySide.length <= 1) {
    endWar(g, war, terms, 'capitulation');
  } else {
    applyTerms(g, terms);
    leaveWar(g, war, loser);
  }
  notifyPlayerOfTerms(g, loser, terms, war);
}

function notifyPlayerOfTerms(g: GameState, loser: Tag, terms: PeaceTerms, war: War) {
  const involved = war.attackers.includes(g.player) || war.defenders.includes(g.player) || loser === g.player;
  if (!involved) return;
  const lines: string[] = [];
  const byTo = new Map<Tag, string[]>();
  for (const c of terms.cede) {
    let l = byTo.get(c.to);
    if (!l) byTo.set(c.to, (l = []));
    l.push(g.provinces[c.prov].name);
  }
  for (const [to, names] of byTo) lines.push(`${nationName(g, to)} annexes ${names.slice(0, 6).join(', ')}${names.length > 6 ? ` and ${names.length - 6} more` : ''}.`);
  for (const r of terms.release) lines.push(`${nationName(g, r.tag)} is freed.`);
  for (const r of terms.reparations) lines.push(`${nationName(g, r.from)} pays ${Math.round(r.share * 100)}% of its income to ${nationName(g, r.to)} for ${r.months / 12} years.`);
  g.pending.push({
    id: g.nextPendingId++, kind: 'notice',
    title: loser === g.player ? 'We Have Capitulated' : `${nationName(g, loser)} Capitulates`,
    desc: (loser === g.player ? 'Our armies are broken and the government has sued for peace. The victors dictate their terms:\n\n' : 'The enemy has laid down its arms. The terms of surrender:\n\n') + (lines.join('\n') || 'Occupied territory is returned.'),
    options: [{ label: loser === g.player ? 'A bitter day' : 'Victory!' }],
  });
}

export function checkCapitulations(g: GameState) {
  for (const war of [...g.wars]) {
    if (!g.wars.includes(war)) continue;
    for (const t of [...war.attackers, ...war.defenders]) {
      if (!g.wars.includes(war)) break;
      const n = g.nations[t];
      if (!n?.alive) continue;
      let total = 0, lost = 0;
      for (let i = 1; i < g.provinces.length; i++) {
        const p = g.provinces[i];
        if (p.owner !== t) continue;
        const w = p.vp + 0.5;
        total += w;
        if (p.controller !== t) lost += w;
      }
      const occ = total ? lost / total : 1;
      const capLost = !n.capital || g.provinces[n.capital].controller !== t;
      const broken = n.stability < 12 && n.warSupport < 15 && n.warExhaustion > 55;
      if (occ >= 0.75 || (occ >= 0.5 && capLost) || broken || total === 0) capitulate(g, war, t);
    }
  }
}

// ---- peace negotiations ---------------------------------------------------------------------

export function peaceCost(g: GameState, loser: Tag[], terms: PeaceTerms): number {
  let vp = 0;
  for (const t of loser) vp += totalVP(g, t) + 1;
  let cost = 0;
  for (const c of terms.cede) cost += ((g.provinces[c.prov].vp + 0.5) / vp) * 140;
  for (const r of terms.reparations) cost += r.share * 150 * (r.months / 60);
  for (const r of terms.release) for (const p of r.provs) cost += ((g.provinces[p].vp + 0.5) / vp) * 100;
  return Math.round(cost);
}

/** Would the side receiving `terms` accept? `forAttackers` = terms favour the attackers. */
export function aiAcceptsPeace(g: GameState, war: War, terms: PeaceTerms, forAttackers: boolean): boolean {
  const score = warScore(g, war) * (forAttackers ? 1 : -1);
  const losers = forAttackers ? war.defenders : war.attackers;
  const cost = peaceCost(g, losers, terms);
  const leader = g.nations[losers[0]];
  const tired = leader.warExhaustion * 0.3 + (50 - leader.warSupport) * 0.2;
  if (cost === 0) return score + tired >= -5;
  return score + tired >= cost + 5;
}

export function whitePeace(g: GameState, war: War) {
  endWar(g, war, { cede: [], reparations: [], release: [] }, 'white');
}

// ---- factions & treaties ---------------------------------------------------------------

export function createFaction(g: GameState, leader: Tag, name: string, color?: string) {
  const id = `f${g.factions.length + 1}_${leader}_${nowIndex(g)}`;
  const n = g.nations[leader];
  g.factions.push({ id, name, leader, members: [leader], color: color ?? n.color });
  n.faction = id;
  return id;
}

export function joinFaction(g: GameState, factionId: string, tag: Tag) {
  const f = g.factions.find((x) => x.id === factionId);
  const n = g.nations[tag];
  if (!f || !n?.alive) return;
  if (n.faction && n.faction !== factionId) leaveFaction(g, tag);
  if (!f.members.includes(tag)) f.members.push(tag);
  n.faction = factionId;
  for (const m of f.members) if (m !== tag) addRel(g, tag, m, 20);
  log(g, `${n.name} joins the ${f.name}.`, 'diplo', { tags: [tag, f.leader] });
}

export function leaveFaction(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  const f = factionOf(g, tag);
  if (!f) return;
  f.members = f.members.filter((m) => m !== tag);
  n.faction = null;
  if (!f.members.length) g.factions = g.factions.filter((x) => x !== f);
  else if (f.leader === tag) f.leader = f.members[0];
  log(g, `${n.name} leaves the ${f.name}.`, 'diplo', { tags: [tag] });
}

export type DiploAction = 'improve' | 'denounce' | 'alliance' | 'guarantee' | 'access' | 'nap' | 'justify' | 'war' | 'leave_faction' | 'revoke_guarantee';

export const DIPLO_COST: Record<DiploAction, number> = {
  improve: 15, denounce: 5, alliance: 40, guarantee: 25, access: 20, nap: 25, justify: 30, war: 0, leave_faction: 0, revoke_guarantee: 0,
};

export function diploCheck(g: GameState, from: Tag, to: Tag, action: DiploAction): string | null {
  const a = g.nations[from], b = g.nations[to];
  if (!b?.alive || from === to) return 'Invalid';
  const cost = DIPLO_COST[action];
  if (a.pp < cost) return `Needs ${cost} political power`;
  const cd = a.cooldowns[`${action}:${to}`];
  if (cd && cd > nowIndex(g)) return 'Recently attempted';
  const hostile = atWar(g, from, to);
  switch (action) {
    case 'improve':
      if (hostile) return 'At war';
      if (getRel(g, from, to) >= 100) return 'Already at maximum';
      return null;
    case 'denounce':
      return hostile ? 'At war' : null;
    case 'alliance':
      if (hostile) return 'At war';
      if (sameFaction(g, from, to)) return 'Already allied';
      return null;
    case 'guarantee':
      if (hostile) return 'At war';
      if (a.guarantees.includes(to)) return 'Already guaranteed';
      return null;
    case 'revoke_guarantee':
      return a.guarantees.includes(to) ? null : 'No guarantee';
    case 'access':
      if (hostile) return 'At war';
      if (a.access.includes(to)) return 'Already granted';
      return null;
    case 'nap':
      if (hostile) return 'At war';
      if (a.naps.some((x) => x.tag === to && x.until > nowIndex(g))) return 'Already signed';
      return null;
    case 'justify':
      if (hostile) return 'At war';
      if (a.justify) return 'Already justifying a war goal';
      if (isJustified(g, from, to)) return 'Already have a war goal';
      if (sameFaction(g, from, to)) return 'They are allies';
      return null;
    case 'war':
      return canDeclareWar(g, from, to);
    case 'leave_faction':
      return a.faction ? null : 'Not in a faction';
  }
}

/** AI evaluation of a diplomatic proposal from `from` to `to`. */
export function aiAccepts(g: GameState, from: Tag, to: Tag, action: DiploAction): boolean {
  const a = g.nations[from], b = g.nations[to];
  const rel = getRel(g, from, to);
  const strA = armyStrength(g, from), strB = armyStrength(g, to);
  switch (action) {
    case 'alliance': {
      if (b.flags.neutral) return false;
      let s = rel * 0.8;
      const common = [...enemiesOf(g, to)].filter((e) => enemiesOf(g, from).has(e)).length;
      s += common * 25;
      if ((a.gov === 'communist') !== (b.gov === 'communist')) s -= 40;
      if ((a.gov === 'fascist') !== (b.gov === 'fascist')) s -= 20;
      if (a.major && !b.major) s += 15;
      if (strA > strB * 2) s += 10;
      if (b.faction && b.faction !== a.faction) s -= 30;
      return s >= 50;
    }
    case 'access':
      return rel >= 35 && ![...enemiesOf(g, from)].some((e) => getRel(g, to, e) > 40);
    case 'nap':
      return rel >= -10 && !hasClaimOn(g, from, to);
    default:
      return true;
  }
}

export interface DiploResult {
  ok: boolean;
  msg: string;
}

export function doDiplomacy(g: GameState, from: Tag, to: Tag, action: DiploAction): DiploResult {
  const err = diploCheck(g, from, to, action);
  if (err) return { ok: false, msg: err };
  const a = g.nations[from], b = g.nations[to];
  a.pp -= DIPLO_COST[action];
  const cool = (months: number) => (a.cooldowns[`${action}:${to}`] = nowIndex(g) + months);
  switch (action) {
    case 'improve':
      addRel(g, from, to, 15);
      cool(6);
      return { ok: true, msg: `Relations with ${b.name} improve.` };
    case 'denounce':
      addRel(g, from, to, -25);
      a.warSupport = Math.min(100, a.warSupport + 3);
      cool(6);
      return { ok: true, msg: `We publicly denounce ${b.name}.` };
    case 'guarantee':
      a.guarantees.push(to);
      addRel(g, from, to, 20);
      log(g, `${a.name} guarantees the independence of ${b.name}.`, 'diplo', { tags: [from, to] });
      return { ok: true, msg: `We guarantee ${b.name}'s independence.` };
    case 'revoke_guarantee':
      a.guarantees = a.guarantees.filter((t) => t !== to);
      addRel(g, from, to, -20);
      return { ok: true, msg: `Guarantee of ${b.name} withdrawn.` };
    case 'access':
      cool(12);
      if (to !== g.player && !aiAccepts(g, from, to, 'access')) return { ok: false, msg: `${b.name} refuses military access.` };
      a.access.push(to);
      return { ok: true, msg: `${b.name} grants us military access.` };
    case 'nap':
      cool(12);
      if (to !== g.player && !aiAccepts(g, from, to, 'nap')) return { ok: false, msg: `${b.name} rejects a non-aggression pact.` };
      a.naps.push({ tag: to, until: nowIndex(g) + 60 });
      b.naps.push({ tag: from, until: nowIndex(g) + 60 });
      addRel(g, from, to, 10);
      log(g, `${a.name} and ${b.name} sign a non-aggression pact.`, 'diplo', { tags: [from, to] });
      return { ok: true, msg: `Non-aggression pact signed with ${b.name}.` };
    case 'alliance': {
      cool(12);
      if (to !== g.player && !aiAccepts(g, from, to, 'alliance')) return { ok: false, msg: `${b.name} declines an alliance.` };
      if (a.faction) joinFaction(g, a.faction, to);
      else if (b.faction) joinFaction(g, b.faction, from);
      else {
        const id = createFaction(g, from, `${a.adj}–${b.adj} Alliance`);
        joinFaction(g, id, to);
      }
      return { ok: true, msg: `Alliance formed with ${b.name}.` };
    }
    case 'justify':
      a.justify = { target: to, months: 6 };
      log(g, `${a.name} is fabricating a claim against ${b.name}.`, 'diplo', { tags: [from, to] });
      addRel(g, from, to, -15);
      return { ok: true, msg: `Justifying a war goal against ${b.name} (6 months).` };
    case 'war': {
      const w = declareWar(g, from, to);
      return w ? { ok: true, msg: `War declared on ${b.name}!` } : { ok: false, msg: 'Could not declare war' };
    }
    case 'leave_faction':
      leaveFaction(g, from);
      return { ok: true, msg: 'We have left our alliance.' };
  }
}

export function monthlyDiplomacy(g: GameState, n: Nation) {
  if (n.justify) {
    n.justify.months--;
    if (n.justify.months <= 0) {
      if (!n.wargoals.includes(n.justify.target)) n.wargoals.push(n.justify.target);
      if (n.tag === g.player) log(g, `We now have a war goal against ${nationName(g, n.justify.target)}.`, 'diplo', { tags: [n.tag] });
      n.justify = null;
    }
  }
  n.naps = n.naps.filter((x) => x.until > nowIndex(g));
}

export function relationsDrift(g: GameState) {
  // slow decay toward neutrality, keeps diplomacy meaningful
  for (const k of Object.keys(g.relations)) {
    const v = g.relations[k];
    if (Math.abs(v) < 2) continue;
    const [a, b] = k.split('|');
    if (atWar(g, a, b)) continue;
    if (sameFaction(g, a, b)) {
      if (v < 60) g.relations[k] = v + 1;
      continue;
    }
    if (rand(g) < 0.15) g.relations[k] = v - Math.sign(v);
  }
}


export function warsWith(g: GameState, a: Tag, b: Tag) {
  return warsOf(g, a).filter((w) => {
    const sa = sideOf(w, a), sb = sideOf(w, b);
    return sa && sb && sa !== sb;
  });
}
