import { startGame, dismissEvents } from './start.mjs';
const { browser, page, errors } = await startGame();
const S = (f, a) => page.evaluate(f, a);
const shot = (n) => page.screenshot({ path: `/tmp/claude-0/pw/au-${n}.png` });
const log = (...a) => console.log(...a);
let pass = 0, fail = 0;
const check = (what, ok, d = '') => { ok ? pass++ : fail++; log(`${ok ? 'PASS' : 'FAIL'}  ${what}${d ? '  — ' + d : ''}`); };
const ui = () => S(() => { const s = window.__store; return { sel: s.ui.selectedUnits.length, prov: s.ui.selectedProv, city: s.ui.selectedCity, menu: s.ui.menu?.items?.map((i) => i.label) ?? null, hover: s.ui.hoverPreview?.html ?? null }; });
// close on Berlin
await S(() => window.__focusPx(2200, 545, 9)); await page.waitForTimeout(3500);
await dismissEvents(page);
const counters = page.locator('.counter.mine');
const n = await counters.count();
log('own counters visible:', n);
const boxes = [];
let merged = null;
for (let i = 0; i < n; i++) {
  const c = counters.nth(i);
  const b = await c.boundingBox();
  if (!b || b.x < 330 || b.x > 1250 || b.y < 180 || b.y > 600) continue;
  if (await c.locator('.c-more').count()) { merged = merged ?? b; continue; }
  boxes.push(b);
}
check('counters on screen', boxes.length >= 2, `${boxes.length}`);
// counters move while the camera settles: always click where they are now (found by name)
const nameAt = async (b) => S(([x, y]) => document.elementFromPoint(x, y)?.closest('.counter')?.querySelector('.c-name')?.textContent ?? '', [b.x + b.width / 2, b.y + b.height / 2]);
const n0 = await nameAt(boxes[0]);
const b1 = boxes.find((b) => Math.abs(b.x - boxes[0].x) + Math.abs(b.y - boxes[0].y) > 60) ?? boxes[1];
const n1 = await nameAt(b1);
const exact = (name) => new RegExp('^\\s*' + name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + '\\s*$');
const where = async (name) => { const c = page.locator('.counter.mine', { has: page.locator('.c-name', { hasText: exact(name) }) }).first(); return await c.boundingBox(); };
const cc = async (name) => { const b = await where(name); return [b.x + b.width / 2, b.y + b.height / 2]; };
log('counters used:', n0, '/', n1);
const c0p = () => cc(n0), c1p = () => cc(n1);
// --- A: selection
await page.waitForTimeout(1500);
await page.mouse.click(...(await c0p())); await page.waitForTimeout(600);
let u = await ui();
check('click an army counter: army selected', u.sel > 0, `${u.sel} divisions`);
check('army panel shows', await page.locator('.army-panel').count() === 1);
// find empty land: a point far from any counter, label or panel
const all = [];
for (let i = 0; i < await page.locator('.counter, .pn').count(); i++) { const b = await page.locator('.counter, .pn').nth(i).boundingBox(); if (b) all.push(b); }
let land = null;
for (let y = 300; y < 700 && !land; y += 37) for (let x = 300; x < 1250 && !land; x += 41) if (!all.some((b) => x > b.x - 70 && x < b.x + b.width + 70 && y > b.y - 70 && y < b.y + b.height + 90)) land = [x, y];
await page.mouse.click(land[0], land[1]); await page.waitForTimeout(600);
u = await ui();
check('click land beside the army: province selected, army deselected', u.sel === 0 && u.prov > 0, `prov ${u.prov}`);
check('army panel gone, no waypoint markers left', (await page.locator('.army-panel').count()) === 0 && (await page.locator('.waypoint:visible').count()) === 0);
// town label
const pn = page.locator('.pn', { hasText: 'Berlin' }).first();
const pb = await pn.boundingBox();
await page.mouse.click(pb.x + pb.width / 2, pb.y + 6); await page.waitForTimeout(600);
u = await ui();
check('click the town: city selected', u.city > 0, `city ${u.city}`);
// ctrl-click two counters
await page.mouse.click(...(await c0p())); await page.waitForTimeout(400);
const s1 = (await ui()).sel;
await page.keyboard.down('Control'); await page.mouse.click(...(await c1p())); await page.keyboard.up('Control'); await page.waitForTimeout(400);
const s2 = (await ui()).sel;
check('ctrl-click adds a second formation', s2 > s1, `${s1} → ${s2}`);
await page.keyboard.down('Control'); await page.mouse.click(...(await c1p())); await page.keyboard.up('Control'); await page.waitForTimeout(400);
check('ctrl-click again takes it out', (await ui()).sel === s1);
await page.keyboard.press('Escape'); await page.waitForTimeout(300);
check('Esc deselects the troops', (await ui()).sel === 0);
await page.keyboard.press('Escape'); await page.waitForTimeout(300);
// box select around both counters
const c0 = await where(n0), c1 = await where(n1);
const bx0 = Math.min(c0.x, c1.x) - 30, by0 = Math.min(c0.y, c1.y) - 30, bx1 = Math.max(c0.x + c0.width, c1.x + c1.width) + 30, by1 = Math.max(c0.y + c0.height, c1.y + c1.height) + 60;
await page.keyboard.down('Shift'); await page.mouse.move(bx0, by0); await page.mouse.down();
for (let k = 1; k <= 8; k++) await page.mouse.move(bx0 + (bx1 - bx0) * k / 8, by0 + (by1 - by0) * k / 8);
await shot('box');
await page.mouse.up(); await page.keyboard.up('Shift'); await page.waitForTimeout(500);
check('shift-drag box selects the formations inside', (await ui()).sel >= s2, `${(await ui()).sel}`);
await page.keyboard.press('Escape');
// a merged counter opens the chooser
if (merged) {
  await page.mouse.click(merged.x + merged.width / 2, merged.y + merged.height / 2); await page.waitForTimeout(500);
  const m = (await ui()).menu;
  check('a merged counter opens the formation chooser', !!m && m.length >= 2, (m ?? []).join(' | '));
  await page.keyboard.press('Escape'); await page.waitForTimeout(200);
}
// --- hover cursor and preview with one formation
await page.mouse.click(...(await c0p())); await page.waitForTimeout(500);
await page.mouse.move(land[0] + 3, land[1] + 3); await page.waitForTimeout(150); await page.mouse.move(land[0], land[1]); await page.waitForTimeout(900);
const cur = await S(() => document.querySelector('canvas').style.cursor);
u = await ui();
check('hover with troops selected: cursor shows the order', cur.includes('svg'), cur.slice(0, 40));
check('hover card previews the march', !!u.hover && /March|Within the province/.test(u.hover), (u.hover ?? '').replace(/<[^>]+>/g, ' ').slice(0, 120));
await shot('hover');
// far province for the preview path
const far = [land[0] + 260 < 1250 ? land[0] + 260 : land[0] - 260, land[1]];
await page.mouse.move(far[0], far[1]); await page.waitForTimeout(1000);
await shot('preview');
await page.mouse.click(far[0], far[1], { button: 'right' }); await page.waitForTimeout(800);
let order = await S(() => { const s = window.__store; const u = s.v.units.find((x) => x.id === s.ui.selectedUnits[0]); return u?.order ?? null; });
check('right-click: the order is given', !!order && (order.status === 'Active' || order.status === 'Completed'), order ? `${order.type} ${order.status} ${order.desc}` : 'none');
// waypoint with shift+right-click
const wp = [far[0], far[1] + 120 < 760 ? far[1] + 120 : far[1] - 120];
await page.keyboard.down('Shift'); await page.mouse.move(wp[0], wp[1]); await page.waitForTimeout(700);
const curW = await S(() => document.querySelector('canvas').style.cursor);
await page.mouse.click(wp[0], wp[1], { button: 'right' }); await page.keyboard.up('Shift'); await page.waitForTimeout(800);
order = await S(() => { const s = window.__store; const u = s.v.units.find((x) => x.id === s.ui.selectedUnits[0]); return u?.order ?? null; });
check('shift+right-click adds a waypoint', order && order.route.length >= 2, order ? `${order.route.length} waypoints` : 'none');
check('the waypoint cursor shows while shift is held', curW.includes('svg'));
await page.waitForTimeout(3000);
check('numbered waypoint markers on the map', (await page.locator('.waypoint:visible').count()) >= 2, `${await page.locator('.waypoint:visible').count()}`);
check('the panel lists the waypoints', (await page.locator('.ao-wp').count()) >= 2);
await shot('waypoints');
// stop
await page.keyboard.press('z'); await page.waitForTimeout(800);
order = await S(() => { const s = window.__store; const u = s.v.units.find((x) => x.id === s.ui.selectedUnits[0]); return { o: u?.order ?? null, next: u?.next }; });
check('Z stops the march', (!order.o || order.o.status === 'Cancelled') && order.next <= 0, JSON.stringify(order.o?.status));
// formation menu: right-click the other counter
await page.mouse.click(...(await c1p()), { button: 'right' }); await page.waitForTimeout(500);
u = await ui();
check('right-click our other formation: the formation menu', !!u.menu && u.menu.includes('Follow') && u.menu.includes('Merge'), (u.menu ?? []).join(', '));
await shot('formation-menu');
await page.keyboard.press('Escape');
// postures
await page.locator('.ap-orders .round', { hasText: '' }).first().waitFor();
const before = await S(() => window.__store.v.units.find((x) => x.id === window.__store.ui.selectedUnits[0])?.stance);
await page.locator('.ap-orders .round').nth(2).click(); await page.waitForTimeout(600);
const after = await S(() => window.__store.v.units.find((x) => x.id === window.__store.ui.selectedUnits[0])?.stance);
check('posture buttons work (forced march)', after === 'ForcedMarch', `${before} → ${after}`);
await shot('panel');
log('errors:', errors.filter((e) => !e.includes('ERR_CERT')).slice(0, 5));
log(`\n${pass} passed, ${fail} failed`);
await browser.close();
