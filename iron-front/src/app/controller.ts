// Glue between the C# engine, the 3D map and the UI.
import * as THREE from 'three';
import { store, atWar, sameFaction, warAllies, provName, type MapMode, type RoadView } from './store';
import { loadWorld, nearestCopy, pxToWorld, MAP_W, type MapData } from '../map/world';
import { MapRenderer } from '../render/MapRenderer';
import { PropLayer } from '../render/props';
import { UnitLayer } from '../render/units';
import { LabelLayer } from '../render/labels';
import { loadModels } from '../render/models';
import { networkMaterial, ribbons, tripled, type LineSpec } from '../render/lines';
import { FLAG_ATTACK, FLAG_FOG, FLAG_MOVE, FLAG_STRIPES } from '../render/terrain';
import { call, startEngine, tryCall } from '../engine';
import type { Catalog, ReachResult, RoadLink, RouteQuote, Tag, UnitView, View } from '../types';
import { fmtMonth, money } from '../ui/fmt';

let renderer: MapRenderer | null = null;
let props: PropLayer | null = null;
let units: UnitLayer | null = null;
let labels: LabelLayer | null = null;
let provNames: HTMLDivElement | null = null;
let network: THREE.Group | null = null;
const netMat = networkMaterial();
let reach: ReachResult | null = null;
let reachKey = '';
let roadLinks: RoadLink[] = [];
let roadKey = '';

const SAVE_KEY = 'iron-front:campaign';
const META_KEY = 'iron-front:campaign-meta';

export const getRenderer = () => renderer;

const hex = (h: string): [number, number, number] => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
export const TERRAIN_COL: Record<string, string> = { P: '#a9b86a', F: '#4f7a3a', H: '#a39360', M: '#8a7d6b', D: '#dcc48c', J: '#3a8a4a', S: '#6f8f7c', T: '#c6d0d4' };
const GOV_COL: Record<string, string> = { AbsoluteMonarchy: '#8a5fb0', ConstitutionalMonarchy: '#c9a24a', Republic: '#4a7fc8', Communist: '#b8322a', Fascist: '#4f4336' };
const RES_COL: Record<string, string> = { Coal: '#3f3f45', Iron: '#a0523a', Oil: '#161616', Gold: '#e8c24a' };

if (import.meta.hot) import.meta.hot.accept(() => location.reload());

export async function boot(canvas: HTMLCanvasElement, overlay: HTMLDivElement) {
  const w = window as any;
  if (w.__ironBooted) return;
  w.__ironBooted = true;
  const map = await loadWorld((stage) => store.set({ loadingStage: stage }));
  store.map = map;
  store.set({ loadingStage: 'Starting the engine' });
  await Promise.all([startEngine(), loadModels()]);
  store.set({ loadingStage: 'Reading the almanacs of 1900' });
  await new Promise((r) => setTimeout(r, 20));
  store.cat = call<Catalog>('init', { meta: map.metaJson });
  store.v = call<View>('template');
  store.set({ loadingStage: 'Raising the mountains' });
  await new Promise((r) => setTimeout(r, 20));
  renderer = new MapRenderer(canvas, map);
  if (import.meta.env.DEV) w.__iron = { get renderer() { return renderer; }, store, call };
  props = new PropLayer(renderer, map, (id) => store.cat?.provinces[id]?.terrain ?? 'P');
  labels = new LabelLayer(renderer, map);
  units = new UnitLayer(renderer, map, overlay, {
    onStackClick: (ids, owner, prov, ev) => onStackClick(ids, owner, prov, ev),
    onStackContext: (prov) => orderTo(prov),
  });
  provNames = document.createElement('div');
  provNames.className = 'prov-names';
  overlay.appendChild(provNames);
  renderer.onFrame((dt, t) => {
    const h = renderer!.rig.height;
    props!.update(t, h, canvas.clientHeight);
    units!.frame(dt, h);
    labels!.frame();
    updateProvinceNames();
    netMat.uniforms.uPx.value = renderer!.pxWorld();
    netMat.uniforms.uTime.value = t;
    netMat.uniforms.uAlpha.value = store.ui.roads.on ? 1 : THREE.MathUtils.clamp((45 - h) / 25, 0, 0.7);
    if (network) network.visible = store.ui.roads.on || h < 45;
    if (store.ui.screen === 'menu') {
      renderer!.rig.goalTarget.x += dt * 1.6;
    }
  });
  bindInput(canvas);
  syncAll(true);
  const cap = capitalOf('GER');
  if (cap) {
    const [x, z] = provWorld(cap);
    renderer.rig.jump(x - 10, z + 6, 150);
  }
  renderer.start();
  store.set({ screen: 'menu' });
  // development shortcuts: ?play=GER starts a game, &cam=lon,lat,height points the camera
  const params = new URLSearchParams(location.search);
  const play = params.get('play');
  if (play && store.v?.nations[play]) {
    newGame(play, true);
    store.v!.pending = store.v!.pending.filter((p) => p.id >= 0);
    store.bump();
  }
  const cam = params.get('cam')?.split(',').map(Number);
  if (cam && cam.length === 3) {
    const px = ((cam[0] + 180) / 360) * map.width;
    const yTop = 1.25 * Math.log(Math.tan(Math.PI / 4 + (0.4 * 80 * Math.PI) / 180));
    const py = (yTop - 1.25 * Math.log(Math.tan(Math.PI / 4 + (0.4 * cam[1] * Math.PI) / 180))) * (map.width / (2 * Math.PI));
    const [x, z] = pxToWorld(px, py);
    renderer.rig.jump(x, z, cam[2]);
  }
}

function capitalOf(tag: Tag) {
  return store.v?.nations[tag]?.capital ?? 0;
}

export function provWorld(id: number): [number, number] {
  const p = store.map!.provinces[id]!;
  return pxToWorld(p.poleX, p.poleY);
}

// ---- game lifecycle ---------------------------------------------------------------------------

export function previewNation(tag: Tag) {
  store.set({ pickNation: tag });
  const cap = capitalOf(tag);
  if (cap) focusProvince(cap, 60);
}

function enterGame(v: View) {
  store.v = v;
  reach = null;
  store.set({ screen: 'game', selectedProv: 0, selectedUnits: [], panel: null, mapMode: 'political', hoverPreview: null, roads: { on: false, view: 'network', build: null, from: 0, to: 0 } });
  renderer?.setPhysical(false);
  syncAll(true);
  const cap = v.player ? capitalOf(v.player) : 0;
  if (cap) focusProvince(cap, 40);
}

export function newGame(tag: Tag, historical: boolean) {
  const v = call<View>('newGame', { tag, historical });
  const n = v.nations[tag];
  enterGame(v);
  const def = store.cat?.nations.find((d) => d.tag === tag);
  store.v!.pending.unshift({
    id: -1, kind: 'Notice', title: `${n.name}, ${fmtMonth(v.date)}`, pic: 'politics', subject: tag, news: false,
    desc: `${def?.desc ?? ''}\n\nThe new century begins. Great powers race for industry, colonies and allies; in fourteen years the world will go to war. Guide ${n.name} through the age of empires and total war — the calendar does not stop in 1945.\n\nClick a province to select the armies in it and right-click to march or attack. Troops follow the roads and railways in peacetime; in a war zone they may cross open country. Press End Turn when ready.`,
    options: [{ label: 'To work', tooltip: null }],
  });
  store.bump();
  saveGame(true);
}

export function hasSave() {
  try {
    const m = localStorage.getItem(META_KEY);
    return m ? (JSON.parse(m) as { player: Tag; date: { y: number; m: number }; name: string }) : null;
  } catch {
    return null;
  }
}

export function continueGame() {
  try {
    const save = localStorage.getItem(SAVE_KEY);
    if (!save) return false;
    enterGame(call<View>('load', { save }));
    return true;
  } catch (e) {
    console.error(e);
    return false;
  }
}

export function toMenu() {
  store.v = call<View>('template');
  store.set({ screen: 'menu', panel: null, selectedProv: 0, selectedUnits: [], roads: { ...store.ui.roads, on: false, build: null } });
  syncAll(true);
}

export function toSelect() {
  store.v = call<View>('template');
  store.set({ screen: 'select', panel: null, selectedProv: 0, selectedUnits: [] });
  syncAll(true);
  previewNation(store.ui.pickNation ?? 'GER');
}

export function saveGame(silent = false) {
  const v = store.v;
  if (!v?.player || store.ui.screen !== 'game') return;
  try {
    localStorage.setItem(SAVE_KEY, call<string>('save'));
    localStorage.setItem(META_KEY, JSON.stringify({ player: v.player, date: v.date, name: v.nations[v.player]?.name }));
    if (!silent) store.toast('Game saved.', 'good');
  } catch (e) {
    console.error(e);
    store.toast('Could not save the game (storage full?).', 'bad');
  }
}

/** Apply a fresh view from the engine and redraw. */
export function applyView(v: View | null | undefined) {
  if (!v) return;
  const local = store.v?.pending.filter((p) => p.id < 0) ?? [];
  store.v = v;
  if (local.length) v.pending.unshift(...local);
  reach = null;
  reachKey = '';
  store.set({ selectedUnits: store.ui.selectedUnits.filter((id) => v.units.some((u) => u.id === id)) });
  syncAll();
}

export async function doEndTurn() {
  const v = store.v;
  if (!v || store.ui.processing || v.over) return;
  if (v.pending.length) {
    store.toast('First decide the matters awaiting you.', 'bad');
    return;
  }
  store.set({ processing: true, hoverPreview: null });
  await new Promise((r) => setTimeout(r, 40));
  try {
    const before = v.log.length ? v.log[v.log.length - 1] : null;
    const nv = call<View>('endTurn');
    applyView(nv);
    for (const b of nv.battles) {
      if (!nv.player || !(b.attackers.includes(nv.player) || b.defenders.includes(nv.player))) continue;
      const [x, z] = provWorld(b.prov);
      units?.battle(nearestCopy(x, renderer!.rig.target.x), z);
    }
    const fresh = before ? nv.log.slice(nv.log.findIndex((l) => l.turn === before.turn && l.text === before.text) + 1) : nv.log;
    for (const l of fresh.filter((l) => l.kind === 'War' && nv.player && l.tags?.includes(nv.player)).slice(-2)) store.toast(l.text, 'bad');
    saveGame(true);
  } catch (e: any) {
    console.error(e);
    store.toast(`The turn failed: ${e?.message ?? e}`, 'bad');
  }
  store.set({ processing: false });
}

// ---- pending decisions --------------------------------------------------------------------------

export function resolvePending(id: number, option: number) {
  const v = store.v;
  if (!v) return;
  if (id < 0) {
    v.pending = v.pending.filter((p) => p.id !== id);
    store.bump();
    return;
  }
  applyView(call<View>('resolve', { id, option }));
}

// ---- selection & orders (as in Total War: Three Kingdoms) ----------------------------------------------

/** Clicking a counter selects just that army (shift adds it to the selection). */
function onStackClick(ids: number[], owner: Tag, prov: number, ev: MouseEvent) {
  const v = store.v;
  if (!v || store.ui.screen !== 'game') return;
  if (owner !== v.player) {
    selectProvince(prov);
    return;
  }
  const sel = ev.shiftKey ? [...new Set([...store.ui.selectedUnits, ...ids])] : ids;
  store.set({ selectedUnits: sel, selectedProv: prov });
  renderer?.setSelected(prov);
  syncMap();
  syncUnits();
}

export function selectUnits(ids: number[]) {
  store.set({ selectedUnits: ids });
  syncMap();
  syncUnits();
}

/**
 * Clicking a province shows it and, like Total War, selects our troops there at once so a right-click can send them
 * on. Pick single divisions in the army panel to move only some of them.
 */
export function selectProvince(id: number, add = false) {
  const v = store.v;
  const mine = v && store.ui.screen === 'game' && id ? v.units.filter((u) => u.prov === id && u.owner === v.player && !u.transit).map((u) => u.id) : [];
  const sel = add ? [...new Set([...store.ui.selectedUnits, ...mine])] : mine;
  store.set({ selectedProv: id, selectedUnits: sel });
  renderer?.setSelected(id);
  if (v && store.ui.screen === 'select' && id) {
    const owner = v.prov[id]?.[0];
    if (owner && v.nations[owner]?.alive) store.set({ pickNation: owner });
  }
  syncMap();
  syncUnits();
}

export function selectedUnitObjs(): UnitView[] {
  const v = store.v;
  if (!v) return [];
  const set = new Set(store.ui.selectedUnits);
  return v.units.filter((u) => set.has(u.id));
}

function myReady(): UnitView[] {
  const v = store.v!;
  return selectedUnitObjs().filter((u) => u.owner === v.player && !u.transit);
}

export function currentReach(): ReachResult | null {
  const sel = myReady();
  if (!sel.length) return null;
  const key = sel.map((u) => u.id).join(',') + '|' + store.v!.turn + '|' + store.v!.units.length;
  if (key !== reachKey) {
    reachKey = key;
    reach = call<ReachResult>('reach', { units: sel.map((u) => u.id) });
  }
  return reach;
}

export function orderTo(target: number) {
  const v = store.v;
  if (!v || store.ui.screen !== 'game') return;
  const sel = myReady();
  if (!sel.length || !target) return;
  const res = call<{ msg: string | null; battle: { prov: number; won: boolean; atkLoss: number; defLoss: number } | null; view: View }>('move', { units: sel.map((u) => u.id), target });
  applyView(res.view);
  if (res.battle) {
    const b = res.battle;
    const [x, z] = provWorld(b.prov);
    units?.battle(nearestCopy(x, renderer!.rig.target.x), z);
    store.toast(`${b.won ? 'Victory' : 'Repulsed'} at ${provName(b.prov)}: we lost ${Math.round(b.atkLoss).toLocaleString('en')} men, they lost ${Math.round(b.defLoss).toLocaleString('en')}.`, b.won ? 'good' : 'bad');
  } else if (res.msg) store.toast(res.msg);
}

export function disbandSelected() {
  const ids = myReady().map((u) => u.id);
  if (!ids.length) return;
  applyView(call<View>('disband', { units: ids }));
  store.set({ selectedUnits: [] });
}

export function focusProvince(id: number, height?: number) {
  if (!renderer || !id || !store.map?.provinces[id]) return;
  const [x, z] = provWorld(id);
  renderer.rig.flyTo(x, z + 1, height ?? Math.min(renderer.rig.goalHeight, 35));
}

export function setMapMode(m: MapMode) {
  store.set({ mapMode: m });
  renderer?.setPhysical(m === 'terrain');
  syncMap();
}

/** Run an order through the engine; show its message and redraw. */
export function act(method: string, args: object = {}, okMsg?: string) {
  const res = tryCall<any>(method, args);
  const view: View | undefined = res.data && 'prov' in res.data ? res.data : res.data?.view;
  applyView(view);
  if (!res.ok) store.toast(res.error ?? 'That cannot be done.', 'bad');
  else if (res.data?.msg) store.toast(res.data.msg, res.data.ok === false ? 'bad' : 'good');
  else if (okMsg) store.toast(okMsg, 'good');
  store.bump();
  return res.ok && res.data?.ok !== false;
}

// ---- roads and railways --------------------------------------------------------------------------------

export function toggleRoads(on = !store.ui.roads.on) {
  store.set({ roads: { ...store.ui.roads, on, build: on ? store.ui.roads.build : null, from: 0, to: 0 }, panel: on ? 'roads' : store.ui.panel === 'roads' ? null : store.ui.panel });
  syncRoads(true);
  syncMap();
}

export function setRoadView(view: RoadView) {
  store.set({ roads: { ...store.ui.roads, view } });
  syncRoads(true);
}

export function setRoadBuild(build: { kind: 'road' | 'rail'; level: number } | null) {
  store.set({ roads: { ...store.ui.roads, build, from: 0, to: 0 } });
  syncMap();
}

export function roadQuote(): RouteQuote | null {
  const r = store.ui.roads;
  if (!r.build || !r.from || !r.to) return null;
  return call<RouteQuote>('roadQuote', { from: r.from, to: r.to, level: r.build.level, rail: r.build.kind === 'rail' });
}

export function buildRoad() {
  const r = store.ui.roads;
  if (!r.build || !r.from || !r.to) return;
  const what = r.build.kind === 'rail' ? (r.build.level === 2 ? 'double-track railway' : 'railway') : store.cat!.roadNames[r.build.level].toLowerCase();
  if (act('road', { from: r.from, to: r.to, level: r.build.level, rail: r.build.kind === 'rail' }, `Construction of a ${what} to ${provName(r.to)} has begun.`)) {
    store.set({ roads: { ...store.ui.roads, from: r.to, to: 0 } });
    syncRoads(true);
  }
}

function roadClick(id: number) {
  const r = store.ui.roads;
  if (!r.build || !id) return false;
  if (!r.from) store.set({ roads: { ...r, from: id, to: 0 } });
  else if (id !== r.from) store.set({ roads: { ...r, to: id } });
  syncMap();
  return true;
}

const ROAD_COL: [number, number, number, number][] = [[0, 0, 0, 0], [0.62, 0.55, 0.42, 0.7], [0.78, 0.66, 0.44, 0.9], [0.95, 0.78, 0.36, 1]];

/** Rebuild the network layer: road classes and railways, or in the traffic views the flows they carry. */
export function syncRoads(force = false) {
  if (!renderer || !store.v || !store.map) return;
  const view = store.ui.roads.view;
  const key = `${store.v.turn}|${view}|${store.ui.roads.on}`;
  if (!force && key === roadKey) return;
  roadKey = key;
  roadLinks = call<RoadLink[]>('roads');
  const map = store.map;
  const lines: LineSpec[] = [];
  const seat = (id: number) => {
    const p = map.provinces[id]!;
    return [p.seedX, p.seedY];
  };
  const flowIdx = view === 'people' ? 5 : view === 'trade' ? 6 : view === 'wealth' ? 7 : view === 'military' ? 8 : -1;
  let maxFlow = 1;
  const flowOf = (l: RoadLink) => (flowIdx > 0 ? ((l as unknown as number[])[flowIdx] ?? 0) : 0);
  if (flowIdx > 0) for (const l of roadLinks) maxFlow = Math.max(maxFlow, flowOf(l));
  for (const l of roadLinks) {
    const [a, b, road, rail, ferry] = l;
    if (!road && !rail) continue;
    const [ax, ay] = seat(a);
    let [bx, by] = seat(b);
    if (Math.abs(bx - ax) > MAP_W / 2) bx += bx < ax ? MAP_W : -MAP_W;
    const pts = [ax, ay, bx, by];
    if (flowIdx > 0) {
      const f = flowOf(l) / maxFlow;
      const t = f > 0 ? Math.min(1, Math.log10(1 + f * 999) / 3) : 0;
      if (t < 0.02) continue;
      const col: [number, number, number, number] =
        view === 'military' ? [0.9, 0.3, 0.2, 0.5 + 0.5 * t] : view === 'wealth' ? [0.95, 0.8, 0.3, 0.5 + 0.5 * t] : view === 'trade' ? [0.4, 0.8, 0.5, 0.5 + 0.5 * t] : [0.45, 0.7, 0.95, 0.5 + 0.5 * t];
      lines.push({ pts, width: 1.2 + 7 * t, kind: 0, color: col });
      continue;
    }
    if (road) lines.push({ pts, width: road === 3 ? 2.8 : road === 2 ? 1.9 : 1.1, kind: 0, color: ferry ? [0.5, 0.6, 0.7, 0.5] : ROAD_COL[road] });
    if (rail) lines.push({ pts, width: rail === 2 ? 3.6 : 2.6, kind: 1, color: [0.32, 0.3, 0.28, 1] });
  }
  if (network) {
    renderer.scene.remove(network);
    (network.children[0] as THREE.Mesh).geometry.dispose();
  }
  network = tripled(ribbons(lines, 3), netMat, 4);
  renderer.scene.add(network);
}

// ---- rendering sync ------------------------------------------------------------------------------

export function syncAll(force = false) {
  syncMap();
  syncUnits();
  syncRoads(force);
  const v = store.v;
  if (!v) return;
  props?.updateCities(v, force);
  labels?.update(v, force);
}

export function syncMap() {
  const v = store.v, cat = store.cat;
  if (!v || !cat || !renderer) return;
  const A = renderer.terrain.provAData, B = renderer.terrain.provBData;
  const mode = store.ui.mapMode;
  const player = v.player;
  const inGame = store.ui.screen === 'game';
  const r = inGame ? currentReach() : null;
  const move = new Set((r?.move ?? []).filter((m) => m[2]).map((m) => m[0]));
  const attack = new Set(r?.attack ?? []);
  const quote = inGame ? roadQuote() : null;
  const route = new Set<number>(quote?.path ?? []);
  if (store.ui.roads.from) route.add(store.ui.roads.from);
  const allies = inGame && player ? warAllies(player) : new Set<Tag>();
  const visible = inGame && v.visible ? new Set(v.visible) : null;
  const nationCol = new Map<Tag, [number, number, number]>();
  const col = (tag: Tag) => {
    let c = nationCol.get(tag);
    if (!c) nationCol.set(tag, (c = hex(v.nations[tag]?.color ?? '#808080')));
    return c;
  };
  const ownerIdx = new Map<Tag, number>();
  let nextIdx = 1;
  for (let id = 1; id < v.prov.length; id++) {
    const p = v.prov[id];
    const d = cat.provinces[id];
    if (!p || !d) continue;
    const [owner, controller, , , ind] = p;
    const i = id * 4;
    let c: [number, number, number];
    switch (mode) {
      case 'diplomatic': {
        if (!player) c = col(owner);
        else if (owner === player) c = [230, 196, 90];
        else if (atWar(player, owner)) c = [196, 58, 48];
        else if (sameFaction(player, owner) || allies.has(owner)) c = [86, 170, 92];
        else {
          const rel = (v.rel?.[owner] ?? 0) / 100;
          c = rel >= 0 ? [Math.round(200 - 110 * rel), Math.round(196 - 20 * rel), Math.round(170 + 40 * rel)] : [Math.round(200 + 20 * -rel), Math.round(196 - 90 * -rel), Math.round(170 - 90 * -rel)];
        }
        break;
      }
      case 'industry': {
        const t = Math.min(1, ind / 10);
        c = ind ? [Math.round(90 + 165 * t), Math.round(80 + 110 * t * t), Math.round(60 - 20 * t)] : [70, 72, 78];
        break;
      }
      case 'terrain':
        c = hex(TERRAIN_COL[d.terrain] ?? '#a9b86a');
        break;
      case 'government':
        c = hex(GOV_COL[v.nations[owner]?.gov ?? 'Republic'] ?? '#808080');
        break;
      case 'resources':
        c = d.res !== 'None' && v.date.y >= d.resYear ? hex(RES_COL[d.res] ?? '#888888') : d.res !== 'None' ? [150, 150, 150] : [205, 200, 188];
        break;
      default:
        c = col(owner);
    }
    A[i] = c[0];
    A[i + 1] = c[1];
    A[i + 2] = c[2];
    let flags = 0;
    if (controller !== owner && (mode === 'political' || mode === 'diplomatic')) flags |= FLAG_STRIPES;
    if (move.has(id) || route.has(id)) flags |= FLAG_MOVE;
    if (attack.has(id)) flags |= FLAG_ATTACK;
    if (visible && !visible.has(id)) flags |= FLAG_FOG;
    A[i + 3] = flags;
    const cc = col(controller);
    B[i] = cc[0];
    B[i + 1] = cc[1];
    B[i + 2] = cc[2];
    let oi = ownerIdx.get(owner);
    if (oi == null) ownerIdx.set(owner, (oi = nextIdx++ % 255 || 1));
    B[i + 3] = oi;
  }
  renderer.terrain.upload();
  renderer.terrain.updateBorderField();
  renderer.setSelected(store.ui.selectedProv);
}

export function syncUnits() {
  const v = store.v;
  if (!v || !units) return;
  units.sync(store.ui.screen === 'game' ? v : { ...v, units: [] }, new Set(store.ui.selectedUnits));
}

function updateProvinceNames() {
  const v = store.v;
  if (!v || !renderer || !provNames || !store.map) return;
  const h = renderer.rig.height;
  if (h > 34) {
    if (provNames.childElementCount) provNames.replaceChildren();
    return;
  }
  const want: { id: number; x: number; y: number }[] = [];
  const cam = renderer.rig.target;
  for (let id = 1; id < store.map.provinces.length; id++) {
    const p = store.map.provinces[id];
    if (!p || !p.area) continue;
    let [wx, wz] = pxToWorld(p.seedX, p.seedY);
    wx = nearestCopy(wx, cam.x);
    if (Math.abs(wx - cam.x) > h * 1.5 || Math.abs(wz - cam.y) > h * 1.2) continue;
    const s = renderer.project(new THREE.Vector3(wx, 0.02, wz + 0.12 * Math.max(1, h / 10)));
    if (!s.visible) continue;
    want.push({ id, x: s.x, y: s.y });
    if (want.length > 160) break;
  }
  const kids = provNames.children;
  while (kids.length < want.length) provNames.appendChild(document.createElement('div'));
  while (kids.length > want.length) provNames.lastChild!.remove();
  want.forEach((w, i) => {
    const el = kids[i] as HTMLDivElement;
    const name = store.cat!.provinces[w.id]!.name;
    if (el.textContent !== name) el.textContent = name;
    el.style.transform = `translate(${Math.round(w.x)}px, ${Math.round(w.y)}px) translate(-50%, 0)`;
    el.style.opacity = String(Math.min(1, (34 - h) / 10));
  });
}

// ---- input ------------------------------------------------------------------------------------------

function bindInput(canvas: HTMLCanvasElement) {
  let down: { x: number; y: number; button: number; world: THREE.Vector3 | null; moved: boolean } | null = null;
  const keys = new Set<string>();
  let mouse = { x: -1, y: -1, inside: false, t: 0 };
  window.addEventListener('resize', () => (mouse.inside = false));
  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  canvas.addEventListener('pointerdown', (e) => {
    const hit = renderer!.pick(e.clientX, e.clientY);
    down = { x: e.clientX, y: e.clientY, button: e.button, world: hit?.world ?? null, moved: false };
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointerenter', () => (mouse.inside = true));
  canvas.addEventListener('pointerleave', () => (mouse.inside = false));
  canvas.addEventListener('pointermove', (e) => {
    mouse = { x: e.clientX, y: e.clientY, inside: true, t: performance.now() };
    if (down && Math.abs(e.clientX - down.x) + Math.abs(e.clientY - down.y) > 5) down.moved = true;
    if (down && down.moved && (down.button === 0 || down.button === 1) && down.world) {
      // drag the map: keep the grabbed point under the cursor
      const rig = renderer!.rig;
      const ray = new THREE.Raycaster();
      const rect = canvas.getBoundingClientRect();
      ray.setFromCamera(new THREE.Vector2(((e.clientX - rect.left) / rect.width) * 2 - 1, -((e.clientY - rect.top) / rect.height) * 2 + 1), renderer!.camera);
      const plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), -down.world.y);
      const hit = ray.ray.intersectPlane(plane, new THREE.Vector3());
      if (hit) {
        rig.goalTarget.x += down.world.x - hit.x;
        rig.goalTarget.y += down.world.z - hit.z;
        rig.clampGoal();
        rig.target.copy(rig.goalTarget);
        rig.apply();
      }
      return;
    }
    const hit = renderer!.pick(e.clientX, e.clientY);
    const id = hit?.prov ?? 0;
    if (id !== store.ui.hoverProv) {
      renderer!.setHover(id);
      store.ui.hoverProv = id;
      updateHoverPreview(e.clientX, e.clientY);
      store.bump();
    } else if (store.ui.hoverPreview) {
      store.set({ hoverPreview: { ...store.ui.hoverPreview, x: e.clientX, y: e.clientY } });
    }
  });
  canvas.addEventListener('pointerup', (e) => {
    const d = down;
    down = null;
    if (!d || d.moved) return;
    const hit = renderer!.pick(e.clientX, e.clientY);
    const id = hit?.prov ?? 0;
    if (d.button === 0) {
      if (store.ui.screen === 'game' && roadClick(id)) return;
      if (store.ui.screen === 'game' || store.ui.screen === 'select') selectProvince(id, e.shiftKey);
    } else if (d.button === 2 && store.ui.screen === 'game') {
      if (store.ui.roads.build) setRoadBuild(null);
      else if (store.ui.selectedUnits.length) orderTo(id);
    }
  });
  canvas.addEventListener(
    'wheel',
    (e) => {
      e.preventDefault();
      const rig = renderer!.rig;
      const before = renderer!.pick(e.clientX, e.clientY);
      // quick zoom: each notch covers a lot of ground, and it follows the cursor
      const factor = Math.exp(THREE.MathUtils.clamp(e.deltaY, -300, 300) * 0.0032);
      const oldH = rig.goalHeight;
      rig.goalHeight = THREE.MathUtils.clamp(rig.goalHeight * factor, rig.min, rig.max);
      if (before && store.ui.screen !== 'menu') {
        const k = 1 - rig.goalHeight / oldH;
        const bx = nearestCopy(before.world.x, rig.goalTarget.x);
        rig.goalTarget.x += (bx - rig.goalTarget.x) * k;
        rig.goalTarget.y += (before.world.z - rig.goalTarget.y) * k;
      }
      rig.clampGoal();
    },
    { passive: false },
  );
  window.addEventListener('keydown', (e) => {
    if ((e.target as HTMLElement)?.tagName === 'INPUT') return;
    keys.add(e.key.toLowerCase());
    if (store.ui.screen !== 'game') return;
    if (e.key === 'Escape') {
      if (store.ui.roads.build) setRoadBuild(null);
      else if (store.ui.panel) {
        if (store.ui.panel === 'roads') toggleRoads(false);
        else store.set({ panel: null });
      } else selectProvince(0);
    }
    if (e.key === 'Enter') doEndTurn();
    const modes: MapMode[] = ['political', 'diplomatic', 'industry', 'terrain', 'government', 'resources'];
    const n = parseInt(e.key, 10);
    if (n >= 1 && n <= modes.length) setMapMode(modes[n - 1]);
    if (e.key.toLowerCase() === 'r') toggleRoads();
    if (e.key.toLowerCase() === 'c' && store.v?.player) focusProvince(capitalOf(store.v.player), 30);
  });
  window.addEventListener('keyup', (e) => keys.delete(e.key.toLowerCase()));
  window.addEventListener('blur', () => keys.clear());
  renderer!.onFrame((dt) => {
    const rig = renderer!.rig;
    const sp = rig.height * 1.2 * dt;
    let dx = 0, dz = 0;
    if (keys.has('w') || keys.has('arrowup')) dz -= sp;
    if (keys.has('s') || keys.has('arrowdown')) dz += sp;
    if (keys.has('a') || keys.has('arrowleft')) dx -= sp;
    if (keys.has('d') || keys.has('arrowright')) dx += sp;
    // screen-edge scrolling in the game
    // (only while the pointer is really on the map and has moved lately, so a stale position never scrolls away)
    if (store.ui.screen === 'game' && mouse.inside && !down && document.hasFocus() && performance.now() - mouse.t < 8000) {
      const edge = 6;
      if (mouse.x <= edge) dx -= sp;
      if (mouse.x >= window.innerWidth - edge) dx += sp;
      if (mouse.y <= edge) dz -= sp;
      if (mouse.y >= window.innerHeight - edge) dz += sp;
    }
    if (keys.has('q')) rig.goalHeight *= Math.exp(dt * 1.8);
    if (keys.has('e')) rig.goalHeight *= Math.exp(-dt * 1.8);
    if (dx || dz || keys.has('q') || keys.has('e')) {
      rig.goalTarget.x += dx;
      rig.goalTarget.y += dz;
      rig.clampGoal();
    }
  });
}

function updateHoverPreview(x: number, y: number) {
  const v = store.v;
  const id = store.ui.hoverProv;
  store.ui.hoverPreview = null;
  if (!v || store.ui.screen !== 'game' || !id) return;
  if (store.ui.roads.build && store.ui.roads.from && id !== store.ui.roads.from) {
    const b = store.ui.roads.build;
    const q = call<RouteQuote>('roadQuote', { from: store.ui.roads.from, to: id, level: b.level, rail: b.kind === 'rail' });
    store.ui.hoverPreview = {
      x, y,
      html: q.error
        ? `<b>${provName(id)}</b><div class="note bad">${q.error}</div>`
        : `<b>To ${provName(id)}</b><div>${Math.round(q.km).toLocaleString('en')} km · ${money(q.cost)} · ${q.months} months</div><div class="hint">Click to plan the route</div>`,
    };
    return;
  }
  const r = currentReach();
  if (!r) return;
  if (!r.attack.includes(id)) {
    const m = r.move.find((mv) => mv[0] === id);
    if (!m) return;
    const how = m[3] === 'r' ? 'by rail' : m[3] === 'o' ? 'across country (war zone)' : m[3] === 'f' ? 'by ferry' : 'by road';
    store.ui.hoverPreview = { x, y, html: `<b>${provName(id)}</b><div>${Math.ceil(m[1])} days ${how}${m[2] ? '' : ' (beyond this turn)'}</div><div class="hint">Right-click to march</div>` };
    return;
  }
  const sel = myReady();
  const pv = call<{ atk: number; def: number; ratio: number; notes: string[] } | null>('preview', { units: sel.map((u) => u.id), target: id });
  if (!pv) return;
  const odds = pv.ratio > 1.5 ? 'Overwhelming' : pv.ratio > 1.15 ? 'Favourable' : pv.ratio > 0.9 ? 'Even' : pv.ratio > 0.6 ? 'Unfavourable' : 'Hopeless';
  const cls = pv.ratio > 1.15 ? 'good' : pv.ratio > 0.9 ? 'even' : 'bad';
  store.ui.hoverPreview = {
    x, y,
    html: `<b>Attack ${provName(id)}</b><div class="odds ${cls}">${odds} (${pv.ratio.toFixed(2)}×)</div><div>Our attack ${pv.atk.toFixed(1)} vs defence ${pv.def.toFixed(1)}</div>${pv.notes.map((n) => `<div class="note">${n}</div>`).join('')}<div class="hint">Right-click to attack</div>`,
  };
}

export type { MapData };
