// Start a game in headless Chromium and leave the page ready; exports helpers.
import { chromium } from 'playwright';

export async function startGame({ nation = 'GER', w = 1600, h = 1000 } = {}) {
  const browser = await chromium.launch({ executablePath: '/opt/pw-browsers/chromium-1194/chrome-linux/chrome', args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const page = await browser.newPage({ viewport: { width: w, height: h } });
  const errors = [];
  page.on('pageerror', (e) => errors.push('pageerror: ' + e.message + '\n' + (e.stack || '').split('\n').slice(0, 4).join('\n')));
  page.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); });
  await page.goto('http://127.0.0.1:5173/', { waitUntil: 'domcontentloaded' });
  await page.locator('button.btn.primary.big').first().click({ timeout: 120000 });
  await page.locator('.nation-row').first().waitFor({ timeout: 60000 });
  const rows = page.locator('.nation-row');
  const n = await rows.count();
  for (let i = 0; i < n; i++) {
    const t = await rows.nth(i).innerText();
    if (t.includes(nation === 'GER' ? 'German' : nation)) { await rows.nth(i).click(); break; }
  }
  await page.locator('button.btn.primary.big.wide').click();
  await page.locator('.cmd-tl').waitFor({ timeout: 180000 });
  await page.waitForTimeout(3000);
  await dismissEvents(page);
  return { browser, page, errors };
}

export async function dismissEvents(page) {
  for (let i = 0; i < 12; i++) {
    const b = page.locator('.event-back .ev-opt').first();
    if (!(await b.count())) return;
    await b.click({ timeout: 3000 }).catch(() => {});
    await page.waitForTimeout(400);
  }
}
