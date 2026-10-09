// Repeatable performance tests (open the game with ?bench=all, or ?bench=war, zoomout, zoomin, divisions, late,
// negotiations): each scenario sets up a situation in the engine, flies the camera along a fixed path while the clock
// runs, and records frame times, CPU time per frame, GPU time (where the browser exposes timer queries), draw calls
// and triangles, and the engine's time per simulated day. Results go to the bench panel, the console and
// window.__benchResults. Numbers from one machine say little about another: run it on the slow machines too.
import { store } from './store';
import { applyUpdate, getRenderer, newGame, setSpeed } from './controller';
import { call, engineMs } from '../engine';
import type { Update } from '../types';
import { lonLatToPx, pxToWorld } from '../map/world';

export interface BenchResult {
  scenario: string;
  frames: number;
  fps: number;
  p50: number;
  p95: number;
  slow: number;
  cpu: number;
  gpu: number | null;
  calls: number;
  tris: number;
  dayMs: number | null;
  units: number;
  dpr: number;
}

export const benchState: { running: string | null; results: BenchResult[]; note: string } = { running: null, results: [], note: '' };

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

function lonLatToWorld(lon: number, lat: number): [number, number] {
  const [px, py] = lonLatToPx(lon, lat);
  return pxToWorld(px, py);
}

/** Fly the camera through a list of [lon, lat, height] stops over `ms`, measuring every frame. */
async function measure(name: string, path: [number, number, number][], ms: number, runClock: boolean): Promise<BenchResult> {
  const r = getRenderer()!;
  benchState.running = name;
  store.bump();
  const frames: number[] = [];
  const cpu: number[] = [];
  const gpu: number[] = [];
  let calls = 0, tris = 0;
  r.forceBusy = true;
  r.stats.gpuSamples = [];
  const dayBefore = engineMs.tick;
  const dayMs: number[] = [];
  if (runClock) setSpeed(5);
  const t0 = performance.now();
  let last = t0;
  await new Promise<void>((resolve) => {
    const step = () => {
      const now = performance.now();
      const t = (now - t0) / ms;
      if (t >= 1) { resolve(); return; }
      frames.push(now - last);
      last = now;
      cpu.push(r.stats.cpu);
      calls = Math.max(calls, r.stats.calls);
      tris = Math.max(tris, r.stats.tris);
      if (engineMs.tick != null && engineMs.tick !== dayBefore) dayMs.push(engineMs.tick);
      // piecewise path, eased
      const seg = Math.min(path.length - 2, Math.floor(t * (path.length - 1)));
      const f = t * (path.length - 1) - seg;
      const e = f * f * (3 - 2 * f);
      const [lo0, la0, h0] = path[seg], [lo1, la1, h1] = path[seg + 1];
      const [x, z] = lonLatToWorld(lo0 + (lo1 - lo0) * e, la0 + (la1 - la0) * e);
      r.rig.jump(x, z, Math.exp(Math.log(h0) + (Math.log(h1) - Math.log(h0)) * e));
      requestAnimationFrame(step);
    };
    requestAnimationFrame(step);
  });
  if (runClock) setSpeed(0);
  r.forceBusy = false;
  gpu.push(...r.stats.gpuSamples);
  frames.shift();
  const sorted = [...frames].sort((a, b) => a - b);
  const q = (p: number) => sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * p))] ?? 0;
  const avg = frames.reduce((a, b) => a + b, 0) / Math.max(1, frames.length);
  const res: BenchResult = {
    scenario: name, frames: frames.length, fps: Math.round(1000 / Math.max(1, avg)), p50: +q(0.5).toFixed(1), p95: +q(0.95).toFixed(1),
    slow: Math.round((frames.filter((f) => f > 33.4).length / Math.max(1, frames.length)) * 100),
    cpu: +(cpu.reduce((a, b) => a + b, 0) / Math.max(1, cpu.length)).toFixed(2),
    gpu: gpu.length ? +(gpu.reduce((a, b) => a + b, 0) / gpu.length).toFixed(2) : null,
    calls, tris, dayMs: dayMs.length ? +(dayMs.reduce((a, b) => a + b, 0) / dayMs.length).toFixed(1) : null,
    units: store.v?.units.length ?? 0, dpr: r.renderer.getPixelRatio(),
  };
  benchState.results.push(res);
  benchState.running = null;
  store.bump();
  return res;
}

const EUROPE: [number, number, number][] = [[2, 49, 60], [8, 50, 30], [14, 50, 18], [20, 51, 30], [10, 48, 60]];
const WORLD: [number, number, number][] = [[-40, 30, 150], [40, 30, 150], [110, 30, 150], [170, 30, 150]];
const CLOSE: [number, number, number][] = [[6.2, 49.1, 4], [7.5, 49.6, 3], [9, 50.2, 5], [11, 50.8, 3.5]];
const SEAS: [number, number, number][] = [[-5, 55, 40], [3, 56, 25], [10, 55, 20], [18, 56, 30]];
/** Low over Shantung, at the closest zooms (where the 3D stands show). */
const SHANTUNG: [number, number, number][] = [[116.9, 36.5, 3.4], [118.3, 36.7, 2.9], [119.6, 36.9, 3.6], [120.9, 37.3, 3.0]];

/** The 3D pilot's cost: `n` stands spread over Shantung (a grid, a few hundred metres apart), drawn every frame. */
async function standsBench(counts: number[]) {
  const r = getRenderer()!;
  const { StandLayer } = await import('../render/stands');
  const { groundAt } = await import('../render/ground');
  const layer = new StandLayer(r, 1024);
  await layer.load();
  let spots: { x: number; y: number; z: number; yaw: number }[] = [];
  r.onFrame(() => layer.frame(spots));
  const out: string[] = [];
  // (a first flight to warm up — shaders, terrain, the stands' buffers — which is not counted)
  spots = [];
  await measure('warm-up', SHANTUNG, 5000, false);
  for (const n of counts) {
    spots = [];
    const side = Math.ceil(Math.sqrt(n));
    for (let i = 0; i < n; i++) {
      const lon = 116.7 + (4.4 * (i % side)) / Math.max(1, side - 1 || 1);
      const lat = 36.2 + (1.3 * Math.floor(i / side)) / Math.max(1, side - 1 || 1);
      const [x, z] = lonLatToWorld(lon, lat);
      spots.push({ x, y: groundAt(x, z), z, yaw: (i * 2.4) % (2 * Math.PI) });
    }
    const res = await measure(`3D stands ×${n}`, SHANTUNG, 8000, false);
    out.push(`${n}: ${res.fps} fps, p95 ${res.p95} ms, ${res.tris} tris, ${res.calls} calls, lods ${layer.drawn.join('/')}`);
  }
  spots = [];
  console.info('stands bench: ' + out.join(' | ') + ` (files ${layer.bytes} bytes, loaded in ${layer.loadMs} ms)`);
}

export async function runBench(which: string) {
  const all = which === 'all';
  benchState.results = [];
  benchState.note = navigator.userAgent;
  store.set({ panel: 'bench' });
  if (store.ui.screen !== 'game') await newGame('GER', true);
  store.v!.pending = [];
  await sleep(1500);
  const run = async (name: string, f: () => Promise<unknown>) => { if (all || which === name) await f(); };
  if (which === 'stands') { await standsBench([0, 60, 300]); console.table(benchState.results); (window as any).__benchResults = benchState.results; store.bump(); return; }
  await run('normal', () => measure('normal', EUROPE, 8000, false));
  await run('zoomout', () => measure('zoomout', WORLD, 8000, false));
  await run('zoomin', () => measure('zoomin', CLOSE, 8000, false));
  await run('war', async () => {
    applyUpdate((await call<{ view: Update }>('bench', { scenario: 'war' })).view);
    await measure('war (clock running)', EUROPE, 10000, true);
  });
  await run('divisions', async () => {
    applyUpdate((await call<{ view: Update }>('bench', { scenario: 'divisions', per: 60 })).view);
    await measure('hundreds of divisions', EUROPE, 10000, true);
  });
  await run('late', async () => {
    applyUpdate((await call<{ view: Update }>('bench', { scenario: 'late' })).view);
    await measure('fleets & aircraft', SEAS, 10000, true);
  });
  await run('negotiations', async () => {
    applyUpdate((await call<{ view: Update }>('bench', { scenario: 'negotiations' })).view);
    await measure('open negotiations', EUROPE, 6000, false);
  });
  console.table(benchState.results);
  (window as any).__benchResults = benchState.results;
  store.bump();
}
