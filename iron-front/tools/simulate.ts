// Headless AI-vs-AI run: npm run sim -- [--until 1920] [--player SWI] [--quiet]
import { readFileSync } from 'node:fs';
import { generateMap } from '../src/map/generate';
import { PROVINCES } from '../src/data/provinces';
import { createGame } from '../src/game/setup';
import { initEconomy, computeEconomy } from '../src/game/economy';
import { endTurn } from '../src/game/turn';
import { resolveEventOption } from '../src/game/events';
import { divisionCount, navalPower } from '../src/game/query';
import { fmtDate } from '../src/game/util';

const arg = (k: string, d: string) => {
  const i = process.argv.indexOf(k);
  return i > 0 ? process.argv[i + 1] : d;
};
const until = Number(arg('--until', '1920'));
const player = arg('--player', 'SWI');
const quiet = process.argv.includes('--quiet');

const topo = JSON.parse(readFileSync(new URL('../node_modules/world-atlas/countries-50m.json', import.meta.url), 'utf8'));
const map = generateMap(topo, PROVINCES.map((p) => ({ lon: p.lon, lat: p.lat })));
const g = createGame(map, player, 1900);
initEconomy(g);

const MAJ = ['GBR', 'FRA', 'GER', 'AUH', 'RUS', 'ITA', 'OTT', 'USA', 'JAP', 'CHI'];
function report() {
  console.log(`\n=== ${fmtDate(g.date)} (turn ${g.turn}) wars: ${g.wars.map((w) => `${w.name} [${w.attackers.join(',')} vs ${w.defenders.join(',')}]`).join('; ') || 'none'}`);
  for (const t of MAJ) {
    const n = g.nations[t];
    if (!n?.alive) { console.log(`  ${t} dead`); continue; }
    const e = computeEconomy(g, t);
    console.log(`  ${t.padEnd(4)} ${n.name.slice(0, 18).padEnd(18)} gov=${n.gov.slice(0, 5)} money=${n.money.toFixed(0).padStart(5)} (${e.net >= 0 ? '+' : ''}${e.net.toFixed(1)}) ind=${n.industry.toFixed(0).padStart(5)} (+${e.industry.toFixed(1)}) mp=${n.manpower.toFixed(0).padStart(5)}/${e.manpowerMax.toFixed(0)} div=${String(divisionCount(g, t)).padStart(3)} bb=${n.navy.bb} nav=${navalPower(g, t).toFixed(0)} stab=${n.stability.toFixed(0)} ws=${n.warSupport.toFixed(0)} we=${n.warExhaustion.toFixed(0)} techs=${n.techs.length} res=${n.research.tech ?? '-'}`);
  }
}

const t0 = performance.now();
report();
while (g.date.y < until && !g.gameOver) {
  // auto-resolve player decisions with the first option
  for (const p of g.pending) if (p.kind === 'event' && p.eventId) resolveEventOption(g, p.eventId, g.player, 0);
  g.pending = [];
  const ts = performance.now();
  endTurn(g);
  const dt = performance.now() - ts;
  if (dt > 400) console.log(`slow turn ${g.turn}: ${dt.toFixed(0)}ms`);
  if (!quiet) {
    for (const l of g.log) if ((l.kind === 'war' || l.kind === 'event' || l.kind === 'diplo') && !/Harvest|Strike|Rally|Epidemic|Boom|Scandal|Breakthrough|Reform|Disaster|Outrage|Panic|Emigration|Gold/.test(l.text)) console.log(`${fmtDate(l.date)}  ${l.text}`);
  }
  g.log = [];
  if (g.date.m <= g.monthsPerTurn && g.date.y % 2 === 0) report();
}
report();
console.log(`\nsimulated to ${fmtDate(g.date)} in ${((performance.now() - t0) / 1000).toFixed(1)}s; units=${Object.keys(g.units).length}`);
