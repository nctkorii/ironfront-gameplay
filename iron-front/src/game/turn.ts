import type { GameState, Tag } from './types';
import { alive, log, nowIndex, shuffle, touchMods } from './util';
import { isAtWar, touchUnits } from './query';
import { monthlyEconomy, clampStats } from './economy';
import { monthlyPolitics } from './politics';
import { checkCapitulations, checkDeaths, monthlyDiplomacy, relationsDrift, sideLeader } from './diplomacy';
import { continuePaths, processTransports, turnUnitUpkeep } from './military';
import { runEvents, triggerEvent } from './events';
import '../data/events';
import { aiPeace, aiTurn } from './ai';
import { totalVP } from './query';

export const END_YEAR = 1946;

export function monthTick(g: GameState) {
  for (const n of alive(g)) {
    monthlyEconomy(g, n.tag);
    monthlyPolitics(g, n.tag);
    monthlyDiplomacy(g, n);
    clampStats(n);
  }
  runEvents(g);
  checkWarGoals(g);
  aiPeace(g);
  checkCapitulations(g);
  checkDeaths(g);
  if (g.date.m === 12 || g.date.m === 6) relationsDrift(g);
  g.date.m++;
  if (g.date.m > 12) {
    g.date.m = 1;
    g.date.y++;
  }
}

/** Scripted wars end through an event once the attackers hold their objectives. */
export function checkWarGoals(g: GameState) {
  for (const war of [...g.wars]) {
    const goal = war.goal;
    if (!goal || goal.fired || goal.type !== 'capture' || !goal.eventOnWin) continue;
    const held = goal.provinces.filter((p) => war.attackers.includes(g.provinces[p].controller)).length;
    if (held >= Math.ceil(goal.provinces.length * (goal.threshold ?? 1))) {
      goal.fired = true;
      const tag = goal.eventTag && war.defenders.includes(goal.eventTag) ? goal.eventTag : sideLeader(g, war, 'D');
      triggerEvent(g, goal.eventOnWin, tag);
    }
  }
}

export function aiPhase(g: GameState) {
  const tags = shuffle(g, alive(g).map((n) => n.tag).filter((t) => t !== g.player));
  for (const t of tags) aiTurn(g, t);
}

/** Resolves the rest of the turn after the player pressed End Turn. */
export function endTurn(g: GameState) {
  if (g.gameOver) return;
  g.lastBattles = [];
  aiPhase(g);
  processTransports(g);
  const months = g.monthsPerTurn;
  for (let m = 0; m < months; m++) monthTick(g);
  turnUnitUpkeep(g, months);
  checkCapitulations(g);
  checkDeaths(g);
  continuePaths(g, g.player);
  g.turn++;
  g.monthsPerTurn = monthsPerTurnFor(g);
  touchMods();
  touchUnits();
  checkGameEnd(g);
}

export function monthsPerTurnFor(g: GameState) {
  return isAtWar(g, g.player) || g.flags.world_war ? 1 : 3;
}

export function scoreOf(g: GameState, tag: Tag) {
  const n = g.nations[tag];
  if (!n?.alive) return 0;
  return Math.round(totalVP(g, tag) * 2 + n.last.industryDelta * 3 + n.techs.length * 2 + n.stability * 0.3);
}

function checkGameEnd(g: GameState) {
  if (g.gameOver) return;
  if (!g.nations[g.player]?.alive) {
    g.gameOver = { reason: 'Your nation has been destroyed.', victory: false };
    return;
  }
  if (g.date.y >= END_YEAR) {
    const ranking = alive(g).sort((a, b) => scoreOf(g, b.tag) - scoreOf(g, a.tag));
    const rank = ranking.findIndex((n) => n.tag === g.player) + 1;
    g.gameOver = {
      reason: `The age of total war is over. ${g.nations[g.player].name} finishes #${rank} among the powers of the world.`,
      victory: rank <= 3,
    };
    log(g, 'The campaign has ended.', 'info');
  }
  void nowIndex;
}
