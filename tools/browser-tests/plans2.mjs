// Battle plans, milestone 2, in the browser at 1280×720 through the player's own input: the whole-border front, a chain
// of objectives (shift+right-click), a fallback line, the plan panel's dangers, odds, supply forecast and battle reports,
// the odds tag on the map, the supply map mode (Shift+7), falling back and going back to the front, a landing drawn on the
// coast; then the same panel in Chinese (any English left in it is listed). The engine-level checks are in
// `IronFront.Sim.dll plantest` (PlanTest2.cs).
//
//   cd iron-front && npx vite --port 5173 --host 127.0.0.1 &
//   cd tools/browser-tests && node plans2.mjs
import { chromium } from 'playwright';
import { existsSync, mkdirSync } from 'node:fs';
import { dismissEvents } from './start.mjs';

const OUT = process.env.PW_OUT ?? '/tmp/pw-plans2';
mkdirSync(OUT, { recursive: true });
const CLOUD = '/opt/pw-browsers/chromium-1194/chrome-linux/chrome';
const BASE = process.env.PW_BASE ?? 'http://127.0.0.1:5173';
const browser = await chromium.launch({
  executablePath: process.env.PW_CHROMIUM ?? (existsSync(CLOUD) ? CLOUD : undefined),
  args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'],
});
const ctx = await browser.newContext({ viewport: { width: 1280, height: 720 } });
let page = await ctx.newPage();
const errors = [];
const watch = (pg) => {
  pg.on('pageerror', (e) => errors.push('pageerror: ' + e.message));
  pg.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); });
};
watch(page);
let pass = 0, fail = 0, n = 0;
const check = (what, ok, d = '') => { ok ? pass++ : fail++; console.log(`${ok ? 'PASS' : 'FAIL'}  ${what}${d ? '  — ' + d : ''}`); };
const shot = (name) => page.screenshot({ path: `${OUT}/${String(++n).padStart(2, '0')}-${name}.png`, timeout: 60000 }).catch((e) => console.log(`      (screenshot ${name} skipped: ${e.message.split('\n')[0]})`));
const S = (f, a) => page.evaluate(f, a);
const plan = () => S(() => window.__store.v.plans?.[0] ?? null);
const draft = () => S(() => window.__store.ui.planDraft);
const pid = (name) => S((nm) => window.__prov(nm), name);
const clickProv = async (name, button = 'left', modifiers = []) => {
  const p = await S((nm) => window.__provScreen(window.__prov(nm)), name);
  if (!p?.visible) throw new Error(`${name} is not on screen`);
  await page.mouse.move(p.x, p.y);
  for (const m of modifiers) await page.keyboard.down(m);
  await page.mouse.click(p.x, p.y, { button });
  for (const m of modifiers) await page.keyboard.up(m);
  await page.waitForTimeout(500);
};
const waitFor = async (f, ms = 30000) => { const t = Date.now(); while (Date.now() - t < ms) { if (await S(f)) return true; await page.waitForTimeout(250); } return false; };
const blocking = () => S(() => (window.__store.v?.pending ?? []).filter((p) => !p.news || p.options.length > 1).map((p) => ({ id: p.id, kind: p.kind, title: p.title })));
const answerDecisions = async () => {
  for (const p of await blocking()) await S((id) => window.__act('resolve', { id, option: 0 }), p.id);
};
const skip = async () => {
  await answerDecisions();
  await page.keyboard.press('Enter');
  await waitFor(() => !window.__store.ui.processing, 60000);
  await page.waitForTimeout(1200);
  await answerDecisions();
};
const open = async (fixture) => {
  await page.goto(`${BASE}/?fixture=${fixture}&cam=119.2,36.5,12`, { waitUntil: 'domcontentloaded' });
  const ok = await waitFor(() => window.__store?.ui.screen === 'game' && (window.__store.v?.units?.length ?? 0) > 0, 180000);
  await page.waitForTimeout(2500);
  await dismissEvents(page);
  return ok;
};

// ---- the drawing bar: whole border, chain, fallback line ---------------------------------------------------------------
check('the fixture loads', await open('planwar'));
await page.locator('.counter', { hasText: 'Shantung Corps' }).first().click();
await page.waitForTimeout(400);
await page.keyboard.press('k');
await page.waitForTimeout(500);
const enemies = (await draft())?.enemies ?? [];
check('the drawing bar offers a front along the whole border with Japan', enemies.some((e) => e.tag === 'JAP') && (await page.locator('.plan-bar .pb-kinds .chip', { hasText: 'Whole border' }).count()) === 1, JSON.stringify(enemies));
await page.locator('.plan-bar .pb-kinds .chip', { hasText: 'Whole border' }).click();
await waitFor(() => (window.__store.ui.planDraft?.shown?.length ?? 0) > 0);
let d = await draft();
check('whole border: the engine gives the front along all of it', d.enemy === 'JAP' && d.shown.length === enemies.find((e) => e.tag === 'JAP').count && !d.error, `${d.shown.length} provinces`);
await shot('whole-border');
await page.locator('.plan-bar .pb-kinds .chip', { hasText: 'Drawn front' }).click();
await page.waitForTimeout(300);
await clickProv('Tsingchow');
await clickProv('Kiaochow');
await clickProv('Kiaochow', 'right');
await clickProv('Chefoo', 'right', ['Shift']);
await waitFor(() => (window.__store.ui.planDraft?.legs?.length ?? 0) > 0);
d = await draft();
check('a chain of objectives: right-click Kiaochow, shift+right-click Chefoo', d.objectives.length === 2 && d.objectives[1] === (await pid('Chefoo')) && d.legs.length === 1 && !d.error, JSON.stringify({ o: d.objectives, legs: d.legs, e: d.error }));
check('the bar shows the chain', (await page.locator('.plan-bar').innerText()).includes('Kiaochow → Chefoo'));
await shot('chain');
await page.locator('.plan-bar li', { hasText: 'Fallback line' }).getByRole('button', { name: 'Draw' }).click();
const line = await S(() => {
  const s = window.__store, ts = s.cat.provinces.findIndex((p) => p?.name === 'Tsinan');
  return s.map.provinces[ts].neighbors.filter((x) => s.v.prov[x]?.[1] === 'CHI' && !s.map.provinces[x].neighbors.some((y) => s.v.prov[y]?.[1] === 'JAP')).sort((a, b) => a - b).slice(0, 2).map((x) => s.cat.provinces[x].name);
});
for (const nm of line) await clickProv(nm);
d = await draft();
check(`a fallback line drawn on our side (${line.join(', ')})`, d.mode === 'fallback' && d.fallback.length === line.length && !d.error, JSON.stringify(d.fallback));
await shot('fallback-line');
await page.locator('.plan-bar li', { hasText: 'Fallback line' }).getByRole('button', { name: 'Done' }).click();
await page.keyboard.press('Enter');
await page.waitForTimeout(800);
let p = await plan();
check('Enter makes the plan: two objectives, the fallback line', p?.objective === (await pid('Kiaochow')) && p.next?.[0] === (await pid('Chefoo')) && p.fallback.length === line.length);

// ---- the plan panel: dangers, odds, forecast, planning ----------------------------------------------------------------------
await page.locator('.counter', { hasText: '33rd' }).first().click();
await page.locator('.plan-panel').getByRole('button', { name: 'Assign selected', exact: true }).click();
await page.waitForTimeout(600);
p = await plan();
// (the text as written: the panel's labels are set in capitals by CSS)
const panel = async () => (await page.locator('.plan-panel').textContent()) ?? '';
check('the cut-off Laichow division shows as a danger, in the panel and on the map', p.warnings.some((w) => w.startsWith('Laichow is cut off')) && (await panel()).includes('Laichow is cut off') && p.danger.includes(await pid('Laichow')));
check('the panel shows the chain and the fallback line', (await panel()).includes('Kiaochow → Chefoo') && (await page.locator('.plan-panel .pp-k', { hasText: 'Fallback' }).count()) === 1);
check('the supply to expect along the axis', p.forecast.length === p.axis.length && (await page.locator('.plan-panel .pp-k', { hasText: 'Supply ahead' }).count()) === 1, JSON.stringify(p.forecast));
check('the spearhead and its odds (Kiaochow is undefended: open)', p.oddsAt === (await pid('Kiaochow')) && (await panel()).includes('Spearhead'));
const tag = page.locator('.plan-odds:visible');
check('the odds tag stands on the map', (await tag.count()) === 1 && ['open'].includes((await tag.first().innerText()).trim()), await tag.first().innerText().catch(() => ''));
const tip = await page.locator('.plan-panel .pp-ready').getAttribute('data-tip');
check('the readiness tooltip gives the bonus cap and what makes it', /up to \+10%/.test(tip) && tip.includes('Base: +10%'), tip.split('\n').slice(0, 3).join(' | '));
await shot('panel-dangers-odds');

// ---- the supply map mode -----------------------------------------------------------------------------------------------------
await page.keyboard.press('Shift+Digit7');
await waitFor(() => window.__store.ui.mapMode === 'supply');
await page.waitForTimeout(1500);
check('Shift+7: the supply map mode, with its legend', (await S(() => window.__store.ui.mapMode)) === 'supply' && (await page.locator('.supply-legend').count()) === 1);
await shot('supply-mode');
await page.keyboard.press('Shift+Digit1');
await page.waitForTimeout(500);

// ---- execute, battle reports ----------------------------------------------------------------------------------------------
await page.locator('.plan-panel').getByRole('button', { name: 'Execute', exact: true }).click();
await page.waitForTimeout(600);
const chefoo = await pid('Chefoo');
for (let i = 0; i < 4 && !((await plan()).units.some((u) => u.last) && ((await plan()).objective === chefoo || (await plan()).status === 'Completed')); i++) await skip();
p = await plan();
const rep = p.units.find((u) => u.last);
check('a division reports how its last battle ended', !!rep && /^(Took|The attack on|Left the battle)/.test(rep.last) && (await page.locator('.pp-row .pp-last').count()) > 0, rep?.last);
check('Kiaochow taken: the plan goes on to Chefoo, and says so', p.objective === chefoo && (p.note ?? '').includes('on to Chefoo') && (await panel()).includes('Kiaochow taken: on to Chefoo') || p.status === 'Completed', `${p.note} / ${p.status}`);
await shot('battle-report');

// ---- fall back, dig in, back to the front ----------------------------------------------------------------------------------
if (p.status !== 'Completed') {
  await page.locator('.plan-panel').getByRole('button', { name: 'Fall back', exact: true }).click();
  await page.waitForTimeout(600);
  check('Fall back: the plan falls back', (await plan()).status === 'FallingBack');
  await skip();
  p = await plan();
  check('a month on, the divisions are dug in on the fallback line', p.units.filter((u) => !u.manual).every((u) => u.task === 'DugIn' || u.task === 'Retreating' || u.task === 'NoTarget'), p.units.map((u) => u.task).join(','));
  check('the panel shows them dug in', (await panel()).includes('Dug in on the fallback line'));
  await shot('dug-in');
  await page.locator('.plan-panel').getByRole('button', { name: 'Back to the front', exact: true }).click();
  await page.waitForTimeout(600);
  check('Back to the front: the plan is prepared again', (await plan()).status === 'Preparing');
}

// ---- a landing, drawn on the coast ------------------------------------------------------------------------------------------
check('a fresh fixture', await open('planwar'));
await page.locator('.counter', { hasText: 'Shantung Corps' }).first().click();
await page.keyboard.press('k');
await page.waitForTimeout(500);
await page.locator('.plan-bar .pb-kinds .chip', { hasText: 'Landing' }).click();
await page.waitForTimeout(300);
await clickProv('Kiaochow');
await waitFor(() => window.__store.ui.planDraft?.port > 0);
d = await draft();
check('a landing: the shore drawn, the harbour found', d.landing && d.front.length === 1 && d.port > 0 && !d.error && (await page.locator('.plan-bar').innerText()).includes('embarking at'), JSON.stringify({ port: d.port, e: d.error }));
await shot('landing');
await page.keyboard.press('Escape');

// ---- in Chinese ----------------------------------------------------------------------------------------------------------------
await S(() => localStorage.setItem('iron-front:lang', 'zh'));
check('the fixture loads in Chinese', await open('planwar'));
const ids = await S(() => window.__store.v.units.filter((u) => u.owner === 'CHI' && (u.prov === window.__prov('Tsinan') || u.prov === window.__prov('Laichow'))).map((u) => u.id));
await S(async (a) => {
  await window.__act('planCreate', { units: a.ids, front: [window.__prov('Tsingchow'), window.__prov('Kiaochow')], objectives: [window.__prov('Kiaochow'), window.__prov('Chefoo')], fallback: [] });
}, { ids });
await page.waitForTimeout(500);
const id0 = (await plan())?.id;
await S((id) => { window.__store.set({ planOpen: id }); }, id0);
await page.waitForTimeout(800);
await S((id) => window.__act('planCmd', { id, cmd: 'execute' }), id0);
await skip();
await page.waitForTimeout(1500);
const english = await S(() => {
  // every piece of text in the panel, and its tooltips, with English words left in it
  const root = document.querySelector('.plan-panel');
  if (!root) return ['(no plan panel)'];
  const out = [];
  const tw = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  for (let n = tw.nextNode(); n; n = tw.nextNode()) if (/[A-Za-z]{3,}/.test(n.data)) out.push(n.data.trim());
  for (const el of root.querySelectorAll('[data-tip]')) for (const l of el.getAttribute('data-tip').split('\n')) if (/[A-Za-z]{3,}/.test(l)) out.push('tip: ' + l);
  return [...new Set(out)].slice(0, 15);
});
check('the plan panel in Chinese has no English left', english.length === 0, english.join(' | '));
await shot('panel-zh');
await S(() => localStorage.setItem('iron-front:lang', 'en'));

check('no errors in the page', errors.length === 0, errors.slice(0, 3).join(' | '));
console.log(`\n${pass} passed, ${fail} failed — screenshots in ${OUT}`);
await browser.close();
process.exit(fail ? 1 : 0);
