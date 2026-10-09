// The 3D pilot in the browser: the Blender-made stands on the map (?stands=1), the viewer (?stands=view) at each level
// of detail, and the cost on the map with 0, 60 and 300 stands (?bench=stands). Uses the machine's GPU unless
// PW_SOFTWARE=1 (SwiftShader, as the other browser tests); says which renderer it ran on.
//
//   cd iron-front && NO_HMR=1 npx vite --port 5174 &
//   cd tools/browser-tests && PW_BASE=http://localhost:5174 node stands.mjs
import { chromium } from 'playwright';
import { mkdirSync } from 'node:fs';

const OUT = process.env.PW_OUT ?? '/tmp/pw-stands';
mkdirSync(OUT, { recursive: true });
const BASE = process.env.PW_BASE ?? 'http://127.0.0.1:5173';
const software = process.env.PW_SOFTWARE === '1';
const browser = await chromium.launch({
  args: software ? ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] : ['--use-angle=metal', '--enable-gpu', '--ignore-gpu-blocklist'],
});
const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
const errors = [];
page.on('pageerror', (e) => errors.push('pageerror: ' + e.message));
page.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); if (/stands bench|3D stands/.test(m.text())) console.log('      ' + m.text()); });
let pass = 0, fail = 0, n = 0;
const check = (what, ok, d = '') => { ok ? pass++ : fail++; console.log(`${ok ? 'PASS' : 'FAIL'}  ${what}${d ? '  — ' + d : ''}`); };
const shot = (name) => page.screenshot({ path: `${OUT}/${String(++n).padStart(2, '0')}-${name}.png`, timeout: 60000 }).catch((e) => console.log(`      (screenshot ${name} skipped: ${e.message.split('\n')[0]})`));
const S = (f, a) => page.evaluate(f, a);
const waitFor = async (f, ms = 60000) => { const t = Date.now(); while (Date.now() - t < ms) { if (await S(f).catch(() => false)) return true; await page.waitForTimeout(250); } return false; };

// ---- which GPU ------------------------------------------------------------------------------------------------------------
await page.goto(`${BASE}/?stands=view`, { waitUntil: 'domcontentloaded' });
const gpu = await S(() => {
  const c = document.createElement('canvas').getContext('webgl2');
  const ext = c?.getExtension('WEBGL_debug_renderer_info');
  return ext ? c.getParameter(ext.UNMASKED_RENDERER_WEBGL) : c?.getParameter(c.RENDERER);
});
console.log(`      (renderer: ${gpu})`);

// ---- the viewer ---------------------------------------------------------------------------------------------------------------
check('the viewer opens with the stand', await waitFor(() => !!window.__standView && /triangles/.test(document.querySelector('.sv-stats')?.textContent ?? '')));
await S(() => { document.querySelector('.sv-spin').checked = false; });
for (const lod of [0, 1, 2, 3]) {
  await S((l) => window.__standView.setLod(l), lod);
  await page.waitForTimeout(1500);
  const t = await S(() => document.querySelector('.sv-stats').textContent);
  check(`LOD${lod} drawn`, t.startsWith(`LOD${lod}`), t);
  await shot(`view-lod${lod}`);
}
// close up on the faces and hands
await S(() => { const v = window.__standView; v.setLod(0); v.cam.position.set(0.9, 1.55, 1.6); v.controls.target.set(0.2, 1.35, 0); });
await page.waitForTimeout(1200);
await shot('view-closeup');

// ---- on the map -------------------------------------------------------------------------------------------------------------
await page.goto(`${BASE}/?fixture=planwar&stands=1&cam=117.03,36.66,2.8`, { waitUntil: 'domcontentloaded' });
check('the fixture loads with the stands', await waitFor(() => window.__store?.ui.screen === 'game' && window.__stands?.ready, 180000));
await page.waitForTimeout(3000);
const drawn = await S(() => window.__stands.drawn);
check('standing Chinese infantry are drawn as stands', drawn.reduce((a, b) => a + b, 0) > 0, JSON.stringify(drawn));
await shot('map-stands');

// ---- the cost ---------------------------------------------------------------------------------------------------------------
await page.goto(`${BASE}/?fixture=planwar&bench=stands`, { waitUntil: 'domcontentloaded' });
check('the benchmark runs', await waitFor(() => Array.isArray(window.__benchResults) && window.__benchResults.length >= 4, 300000));
const res = await S(() => window.__benchResults);
for (const r of res ?? []) console.log(`      ${r.scenario}: ${r.fps} fps, p50 ${r.p50} ms, p95 ${r.p95} ms, ${r.tris} triangles, ${r.calls} draw calls, cpu ${r.cpu} ms, gpu ${r.gpu ?? '-'} ms`);

check('no errors in the page', errors.length === 0, errors.slice(0, 3).join(' | '));
console.log(`\n${pass} passed, ${fail} failed — screenshots in ${OUT} (renderer: ${gpu})`);
await browser.close();
process.exit(fail ? 1 : 0);
