// Battle plans in the browser, at 1280×720, through the player's own input: the "planwar" fixture (a Japanese
// landing in Shantung) → select the corps → K → draw the front → objective (a neutral one refused) → Enter → assign a
// division → prepare → execute → advance and fight → stop one division → save → reload → continue → return it →
// pause / resume → objective taken. The engine-level version of the same sequence is `IronFront.Sim.dll plantest`.
//
//   cd iron-front && npx vite --port 5173 --host 127.0.0.1 &
//   cd tools/browser-tests && npm i playwright && node planui.mjs
//
// PW_CHROMIUM sets the Chromium to use (default: the cloud sessions' build if present, else Playwright's own);
// PW_BASE the game's address (default http://127.0.0.1:5173); PW_OUT where the screenshots go.
import { chromium } from 'playwright';
import { existsSync, mkdirSync } from 'node:fs';
import { dismissEvents } from './start.mjs';

const OUT = process.env.PW_OUT ?? '/tmp/pw-plans';
mkdirSync(OUT, { recursive: true });
const CLOUD = '/opt/pw-browsers/chromium-1194/chrome-linux/chrome';
const BASE = process.env.PW_BASE ?? 'http://127.0.0.1:5173';
const browser = await chromium.launch({
  executablePath: process.env.PW_CHROMIUM ?? (existsSync(CLOUD) ? CLOUD : undefined),
  args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'],
});
const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
const errors = [];
page.on('pageerror', (e) => errors.push('pageerror: ' + e.message));
page.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); });
let pass = 0, fail = 0, n = 0;
const check = (what, ok, d = '') => { ok ? pass++ : fail++; console.log(`${ok ? 'PASS' : 'FAIL'}  ${what}${d ? '  — ' + d : ''}`); };
const shot = (name) => page.screenshot({ path: `${OUT}/${String(++n).padStart(2, '0')}-${name}.png`, timeout: 60000 }).catch((e) => console.log(`      (screenshot ${name} skipped: ${e.message.split('\n')[0]})`));
const S = (f, a) => page.evaluate(f, a);
const plan = () => S(() => window.__store.v.plans?.[0] ?? null);
const draft = () => S(() => window.__store.ui.planDraft);
/** Click (or right-click) a province where it shows on screen, by name. */
const clickProv = async (name, button = 'left') => {
  const p = await S((nm) => window.__provScreen(window.__prov(nm)), name);
  if (!p?.visible) throw new Error(`${name} is not on screen`);
  await page.mouse.click(p.x, p.y, { button });
  await page.waitForTimeout(500);
};
const waitFor = async (f, ms = 30000) => { const t = Date.now(); while (Date.now() - t < ms) { if (await S(f)) return true; await page.waitForTimeout(250); } return false; };
/** Decisions wait as tokens at the top (time stops for them): open each and take its first option, as a player would. */
const blocking = () => S(() => (window.__store.v?.pending ?? []).filter((p) => !p.news || p.options.length > 1).map((p) => ({ id: p.id, kind: p.kind, title: p.title })));
const answerDecisions = async () => {
  for (let i = 0; i < 10 && (await blocking()).length; i++) {
    const tok = page.locator('.note-tok.decide button').first();
    if (await tok.count()) await tok.click().catch(() => {});
    await page.waitForTimeout(400);
    const opt = page.locator('.event-back .ev-opt:visible').first();
    // (the council's first choice opens the council: take the one that answers)
    const kind = (await blocking())[0]?.kind;
    if (await opt.count()) await (kind === 'Council' ? page.locator('.event-back .ev-opt:visible').nth(1) : opt).click({ timeout: 3000 }).catch(() => {});
    await page.waitForTimeout(400);
  }
  // events of the world that have nothing to do with the plan, which the window could not answer: the engine's own call
  for (const p of await blocking()) {
    console.log(`      (answered through the engine: ${p.kind} "${p.title}")`);
    await S((id) => window.__act('resolve', { id, option: 0 }), p.id);
  }
};
const date = () => S(() => { const d = window.__store.v.date; return `${d.y}-${d.m}-${d.d}`; });
const skipMonth = async () => {
  await answerDecisions();
  const d0 = await date();
  await page.keyboard.press('Enter');
  await waitFor(() => !window.__store.ui.processing, 60000);
  await page.waitForTimeout(1500);
  await answerDecisions();
  console.log(`      (a month: ${d0} → ${await date()})`);
};

// ---- the fixture -----------------------------------------------------------------------------------------------------
await page.goto(`${BASE}/?fixture=planwar&cam=119.2,36.5,12`, { waitUntil: 'domcontentloaded' });
check('the fixture loads', await waitFor(() => window.__store?.ui.screen === 'game', 180000));
await page.waitForTimeout(3000);
await dismissEvents(page);
await shot('fixture');

// ---- assign forces → frontline → objective ----------------------------------------------------------------------------
await page.locator('.counter', { hasText: 'Shantung Corps' }).first().click();
await page.waitForTimeout(500);
check('the corps is selected', (await S(() => window.__store.ui.selectedUnits.length)) === 7);
check('the army panel offers a battle plan (target button)', (await page.locator('.army-panel .plan-btn').count()) === 1);
await page.keyboard.press('k');
await waitFor(() => !!window.__store.ui.planDraft, 5000);
check('K opens the drawing mode, with the enemy border lit', !!(await draft())?.candidates?.length);
await shot('drawing');
await clickProv('Tsingchow');
await clickProv('Kiaochow');
check('two provinces of the front drawn', (await draft()).front.length === 2);
await clickProv('Weihaiwei', 'right');
check('neutral Weihaiwei refused as the objective, with the reason in the bar', /British Empire/.test((await draft()).error ?? '') && (await page.locator('.plan-bar .pb-error').innerText()).includes('British'));
await clickProv('Weihaiwei', 'right'); // (again: cleared)
await clickProv('Chefoo', 'right');
const d = await draft();
check('Chefoo is the objective, with an axis of attack', d.objectives.length === 1 && d.objectives[0] > 0 && !d.error && d.axis.length >= 2, JSON.stringify(d.axis));
await shot('front-and-objective');
await page.keyboard.press('Enter');
await page.waitForTimeout(800);
let p = await plan();
check('Enter makes the plan: preparing, 7 divisions', p?.status === 'Preparing' && p.units.length === 7);
check('the plan panel opens in the army panel\'s place', (await page.locator('.plan-panel').count()) === 1 && (await page.locator('.army-panel:not(.plan-panel)').count()) === 0);

// ---- assign the cut-off division ----------------------------------------------------------------------------------------
await page.locator('.counter', { hasText: '33rd' }).first().click();
await page.locator('.plan-panel').getByRole('button', { name: 'Assign selected', exact: true }).click();
await page.waitForTimeout(600);
check('Assign selected adds the Laichow division', (await plan()).units.length === 8);

// ---- prepare ----------------------------------------------------------------------------------------------------------------
await skipMonth();
await skipMonth();
p = await plan();
check('after two months every division is in position', p.units.every((u) => u.task === 'InPosition'), p.units.map((u) => u.task).join(','));
check('readiness has built up', p.readiness > 0.9, String(p.readiness));
await shot('prepared');

// ---- execute ------------------------------------------------------------------------------------------------------------------
await page.locator('.plan-panel').getByRole('button', { name: 'Execute', exact: true }).click();
await page.waitForTimeout(800);
p = await plan();
const cut = p.units.find((u) => u.task === 'NoSupply');
const cutView = cut && (await S((id) => window.__store.v.units.find((u) => u.id === id), cut.id));
check('executing; the out-of-supply division holds back and says why', p.status === 'Executing' && !!cut && cutView?.oos === true && cut.reason.includes(`(${Math.round(cutView.sup * 100)}%)`), cut?.reason);
check('its row in the panel shows the same reason', (await page.locator('.pp-row.t-bad').first().innerText()).includes('Out of supply'));
await shot('executing');

// ---- advance and fight ----------------------------------------------------------------------------------------------------
// (the month at a time: real-time speeds crawl under software rendering)
for (let i = 0; i < 3 && ((await plan())?.taken ?? 0) < 1; i++) await skipMonth();
check('the offensive takes ground', ((await plan())?.taken ?? 0) >= 1, `${(await plan())?.taken} provinces`);
await shot('advance');

// ---- stop one division → save → reload → continue ---------------------------------------------------------------------
p = await plan();
const target = p.units.find((u) => !u.manual && u.task !== 'Fighting');
const row = page.locator('.pp-row').filter({ has: page.locator('.pp-unit', { hasText: await S((id) => window.__store.v.units.find((u) => u.id === id).name, target.id) }) });
await row.getByRole('button', { name: 'Stop' }).click();
await page.waitForTimeout(600);
p = await plan();
check('Stop puts one division under manual orders; the others are unchanged', p.units.find((u) => u.id === target.id).manual && p.units.filter((u) => u.id !== target.id).every((u) => !u.manual));
await shot('manual-stop');
await page.keyboard.press(process.platform === 'darwin' ? 'Meta+s' : 'Control+s');
await page.waitForTimeout(1500);
await page.goto(`${BASE}/?cam=119.2,36.5,12`, { waitUntil: 'domcontentloaded' });
await page.getByRole('button', { name: /Continue/ }).click({ timeout: 120000 });
check('the saved campaign loads', await waitFor(() => window.__store?.ui.screen === 'game', 60000));
p = await plan();
check('the plan is back: same status, front, objective, the division still manual', p?.status === 'Executing' && p.objective > 0 && p.units.length === 8 && p.units.find((u) => u.id === target.id)?.manual);

// ---- return it, pause, resume, finish --------------------------------------------------------------------------------------
await page.locator('.hoi-outliner .dk-row', { hasText: p.name }).first().click();
await page.locator('.plan-panel').getByRole('button', { name: 'Return', exact: true }).click();
await page.waitForTimeout(600);
check('Return gives the division back to the plan', !(await plan()).units.find((u) => u.id === target.id).manual);
await page.locator('.plan-panel').getByRole('button', { name: 'Pause', exact: true }).click();
await page.waitForTimeout(500);
check('Pause', (await plan()).status === 'Paused');
await page.locator('.plan-panel').getByRole('button', { name: 'Resume', exact: true }).click();
await page.waitForTimeout(500);
check('Resume', (await plan()).status === 'Executing');
for (let i = 0; i < 6 && (await plan())?.status !== 'Completed'; i++) await skipMonth();
check('the objective is taken: the plan is complete', (await plan())?.status === 'Completed');
await shot('completed');

check('no errors in the page', errors.length === 0, errors.slice(0, 3).join(' | '));
console.log(`\n${pass} passed, ${fail} failed — screenshots in ${OUT}`);
await browser.close();
process.exit(fail ? 1 : 0);
