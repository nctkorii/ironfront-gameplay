// Runs the map generator headless, reports data problems and writes preview PNGs.
//   npm run check:map [-- --crop x0,y0,x1,y1 --scale 1]
import { readFileSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { generateMap } from '../src/map/generate';
import { PROVINCES } from '../src/data/provinces';
import { NATION_BY_TAG } from '../src/data/nations';
import { writePNG } from './png';

const topo = JSON.parse(readFileSync(new URL('../node_modules/world-atlas/countries-50m.json', import.meta.url), 'utf8'));
const t0 = performance.now();
const map = generateMap(topo, PROVINCES.map((p) => ({ lon: p.lon, lat: p.lat })), (s) => process.stdout.write(`  ${s}\n`));
console.log(`generated in ${Math.round(performance.now() - t0)} ms`, map.timings);
console.log(`${PROVINCES.length} provinces, ${map.borders.length} border polylines, ${map.borders.reduce((a, b) => a + b.pts.length / 2, 0)} border vertices`);
for (const w of map.warnings) console.log('WARN', w, w.match(/province (\d+)/) ? PROVINCES[+w.match(/province (\d+)/)![1] - 1]?.name : '');

const issues: string[] = [];
for (let i = 0; i < PROVINCES.length; i++) {
  const d = PROVINCES[i];
  const g = map.provinces[i + 1];
  if (!NATION_BY_TAG[d.owner]) issues.push(`${d.name}: unknown owner ${d.owner}`);
  for (const c of [...d.cores, ...d.claims]) if (!NATION_BY_TAG[c] && c !== 'YUG') issues.push(`${d.name}: unknown core/claim ${c}`);
  if (g.snapDist > 3) issues.push(`${d.name}: seed snapped ${g.snapDist.toFixed(1)}px (region ${g.region})`);
  if (g.area > 0 && g.area < 60) issues.push(`${d.name}: tiny area ${g.area}px (region ${g.region})`);
  if (g.neighbors.length === 0 && g.straits.length === 0 && !g.coastal) issues.push(`${d.name}: isolated`);
}
const names = new Map<string, number>();
for (const p of PROVINCES) names.set(p.name, (names.get(p.name) || 0) + 1);
for (const [n, c] of names) if (c > 1) issues.push(`duplicate name ${n}`);
console.log(issues.join('\n') || 'no issues');

if (process.argv.includes('--regions')) {
  for (let i = 0; i < PROVINCES.length; i++) console.log(PROVINCES[i].name.padEnd(22), PROVINCES[i].owner, map.provinces[i + 1].region, map.provinces[i + 1].area);
}

// preview
const W = map.width, H = map.height;
const cropArg = process.argv.indexOf('--crop');
let [x0, y0, x1, y1] = [0, 0, W, H];
if (cropArg > 0) [x0, y0, x1, y1] = process.argv[cropArg + 1].split(',').map(Number);
const scaleArg = process.argv.indexOf('--scale');
const scale = scaleArg > 0 ? Number(process.argv[scaleArg + 1]) : 0.5;
const ow = Math.round((x1 - x0) * scale), oh = Math.round((y1 - y0) * scale);
const img = new Uint8Array(ow * oh * 4);
const hex = (h: string) => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
const colors = PROVINCES.map((p) => hex(NATION_BY_TAG[p.owner]?.color || '#ff00ff'));
for (let oy = 0; oy < oh; oy++) {
  for (let ox = 0; ox < ow; ox++) {
    const x = Math.min(W - 1, Math.floor(x0 + ox / scale)), y = Math.min(H - 1, Math.floor(y0 + oy / scale));
    const i = y * W + x;
    const o = (oy * ow + ox) * 4;
    let c: number[];
    if (!map.land[i]) {
      const depth = map.coast[i * 2 + 1];
      c = [30 + depth * 0.05, 60 + depth * 0.1, 90 + depth * 0.15].map((v) => Math.min(255, v));
      c = [28, 58 - Math.min(20, depth / 8), 88 - Math.min(20, depth / 6)];
    } else {
      const id = map.ids[i];
      c = id ? colors[id - 1] : [150, 145, 130];
      const xr = Math.min(W - 1, x + 1), yd = Math.min(H - 1, y + 1);
      if (map.ids[y * W + xr] !== id || map.ids[yd * W + x] !== id) {
        const other = map.ids[y * W + xr] !== id ? map.ids[y * W + xr] : map.ids[yd * W + x];
        const ownerA = id ? PROVINCES[id - 1].owner : '';
        const ownerB = other ? PROVINCES[other - 1].owner : '';
        c = ownerA !== ownerB ? [20, 20, 20] : c.map((v) => v * 0.7);
      }
    }
    img[o] = c[0]; img[o + 1] = c[1]; img[o + 2] = c[2]; img[o + 3] = 255;
  }
}
// seeds
for (const p of map.provinces) {
  if (!p.id) continue;
  const ox = Math.round((p.seedX - x0) * scale), oy = Math.round((p.seedY - y0) * scale);
  for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
    const xx = ox + dx, yy = oy + dy;
    if (xx < 0 || yy < 0 || xx >= ow || yy >= oh) continue;
    const o = (yy * ow + xx) * 4;
    img[o] = 255; img[o + 1] = 255; img[o + 2] = 255;
  }
}
mkdirSync(new URL('../.preview', import.meta.url), { recursive: true });
const out = fileURLToPath(new URL(`../.preview/map${cropArg > 0 ? '-crop' : ''}.png`, import.meta.url));
writePNG(out, ow, oh, img);
console.log('wrote', out, ow, 'x', oh);
