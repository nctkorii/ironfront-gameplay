// Glue between the C# engine (running in a worker), the 3D map and the UI: the daily clock, orders, selection, the
// roads tool, and input.
import * as THREE from 'three';
import { store, atWar, sameFaction, warAllies, provName, type ContextMenu, type MapMode, type Panel, type PlanDraft, type RoadView, type UIState } from './store';
import { getSave, putSave } from './saves';
import { FleetLayer } from '../render/fleets';
import { AirLayer, MISSION_LABEL } from '../render/air';
import { loadWorld, lonLatToPx, MAP_W, nearestCopy, pxToWorld, worldToPx, WORLD_W, WRAPS, type MapData } from '../map/world';
import { MapRenderer } from '../render/MapRenderer';
import { TownLayer } from '../render/towns';
import { BridgeLayer } from '../render/bridges';
import { ForestLayer } from '../render/trees';
import { PLOT_PX, StructureLayer } from '../render/structures';
import { WeatherFx } from '../render/weather';
import { coastDistance, elevation } from '../render/ground';
import { UnitLayer } from '../render/units';
import { LabelLayer } from '../render/labels';
import { PlaceNames } from '../render/placenames';
import { loadModels } from '../render/models';
import { initRoutes, route, routeFromPts, seat, setCustomShapes, slice } from '../render/routes';
import { K, NET_COLORS, NET_WIDTH, networkLayer, networkMaterial } from '../render/network';
import type { LineSpec } from '../render/lines';
import { FLAG_ATTACK, FLAG_FAR, FLAG_FOG, FLAG_MOVE, FLAG_OUTDATED, FLAG_STRIPES, FLAG_UNKNOWN } from '../render/terrain';
import { call, startEngine, tryCall } from '../engine';
import type { BattleView, BuildOptionsView, Catalog, FleetView, PlanView, ReachResult, RoadLink, RouteQuote, RoutePreview, SeaQuote, Tag, UnitView, Update, View, WingView } from '../types';
import { COMMAND_LABEL, cursorFor, type CommandKind } from '../ui/cursors';
import { fmtDate, money } from '../ui/fmt';

let renderer: MapRenderer | null = null;
let towns: TownLayer | null = null;
let bridges: BridgeLayer | null = null;
let forests: ForestLayer | null = null;
let structures: StructureLayer | null = null;
let weather: WeatherFx | null = null;
if (import.meta.env.DEV) Object.assign(window as any, {
  __store: store, __focusPx: (x: number, y: number, h?: number) => focusPx(x, y, h), __act: (m: string, a: object) => act(m, a),
  // a province by name, and where on the screen its interior lies (its pole of inaccessibility, clear of the town label)
  __prov: (name: string) => store.cat?.provinces.findIndex((p) => p?.name === name) ?? -1,
  // (a point inside the province that the map itself is under — not a counter, a town label or a panel — or null)
  __provScreen: (id: number) => {
    const p = store.map?.provinces[id];
    if (!p || !renderer) return null;
    const canvas = renderer.canvas;
    const pts: [number, number][] = [[p.poleX, p.poleY], [p.cx, p.cy]];
    for (let i = 0; i + 1 < p.samples.length; i += 2) pts.push([p.samples[i], p.samples[i + 1]]);
    for (const [x, y] of pts) {
      const [wx, wz] = pxToWorld(x, y);
      const pr = renderer.project(new THREE.Vector3(nearestCopy(wx, renderer.rig.target.x), 0.02, wz));
      if (!pr.visible || pr.x < 0 || pr.y < 0 || pr.x > window.innerWidth || pr.y > window.innerHeight) continue;
      if (document.elementFromPoint(pr.x, pr.y) !== canvas) continue;
      if (renderer.pick(pr.x, pr.y)?.prov !== id) continue;
      return pr;
    }
    return null;
  },
}); // for the browser tests
let units: UnitLayer | null = null;
let stands: import('../render/stands').StandLayer | null = null;
let fleets: FleetLayer | null = null;
let air: AirLayer | null = null;
let labels: LabelLayer | null = null;
let names: PlaceNames | null = null;
const netMat = networkMaterial();
let network: THREE.Group | null = null;
let overlayNet: THREE.Group | null = null;
let ordersNet: THREE.Group | null = null;
let plansNet: THREE.Group | null = null;
let reach: ReachResult | null = null;
let reachKey = '';
/** The order a right-click would give at the place under the cursor (worked out while hovering). */
let intent: { key: string; kind: CommandKind; target: number; city: boolean; px: number; py: number; reason?: string; formation?: number } | null = null;
/** The planned route drawn while hovering, and the numbered waypoint markers of the selection's orders. */
let previewNet: THREE.Group | null = null;
const waypointEls: HTMLDivElement[] = [];
let overlayEl: HTMLDivElement | null = null;
let roadLinks: RoadLink[] = [];
let roadKey = '';

const SAVE_KEY = 'iron-front:campaign';
const META_KEY = 'iron-front:campaign-meta';
/** Milliseconds per game day at each clock speed (0 = paused). */
export const SPEEDS = [0, 2400, 1200, 600, 280, 110];

export const getRenderer = () => renderer;

const hex = (h: string): [number, number, number] => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
export const TERRAIN_COL: Record<string, string> = { P: '#a9b86a', F: '#4f7a3a', H: '#a39360', M: '#8a7d6b', D: '#dcc48c', J: '#3a8a4a', S: '#6f8f7c', T: '#c6d0d4' };
const GOV_COL: Record<string, string> = { AbsoluteMonarchy: '#8a5fb0', ConstitutionalMonarchy: '#c9a24a', Republic: '#4a7fc8', Communist: '#b8322a', Fascist: '#4f4336' };
const RES_COL: Record<string, string> = { Coal: '#3f3f45', Iron: '#a0523a', Oil: '#161616', Gold: '#e8c24a' };
const TERRAIN_NAME: Record<string, string> = { P: 'Plains', F: 'Forest', H: 'Hills', M: 'Mountains', D: 'Desert', J: 'Jungle', S: 'Marsh', T: 'Tundra' };

if (import.meta.hot) import.meta.hot.accept(() => location.reload());

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

export async function boot(canvas: HTMLCanvasElement, overlay: HTMLDivElement) {
  const w = window as any;
  if (w.__ironBooted) return;
  w.__ironBooted = true;
  const map = await loadWorld((stage) => store.set({ loadingStage: stage }));
  store.map = map;
  initRoutes(map);
  store.set({ loadingStage: 'Starting the engine' });
  await Promise.all([startEngine(), loadModels()]);
  store.set({ loadingStage: 'Reading the almanacs of 1912' });
  store.cat = await call<Catalog>('init', { meta: map.metaJson });
  store.v = await call<View>('template');
  store.set({ loadingStage: 'Raising the mountains' });
  await sleep(20);
  renderer = new MapRenderer(canvas, map);
  towns = new TownLayer(renderer, map);
  structures = new StructureLayer(renderer);
  bridges = new BridgeLayer(map);
  renderer.scene.add(bridges.group);
  forests = new ForestLayer(map, renderer.terrain, renderer.quality);
  renderer.scene.add(forests.group);
  weather = new WeatherFx(renderer, map, renderer.terrain);
  if (import.meta.env.DEV) (window as any).__weather = weather;
  towns.setCatalog(store.cat);
  if (import.meta.env.DEV)
    w.__iron = { get renderer() { return renderer; }, store, call, get units() { return units; }, get towns() { return towns; }, get fleets() { return fleets; }, ctl: { selectProvince, orderTo, setSpeed, setStance, focusProvince, selectFleet, selectWing, selectCity, seaMoveTo } };
  labels = new LabelLayer(renderer, map);
  names = new PlaceNames(renderer, map, overlay, (id, ev) => (id > 0 ? selectCity(id) : cityContext(-id, ev)));
  names.setHabitability((id, popK) => towns!.habitabilityOf(id, popK));
  units = new UnitLayer(renderer, map, overlay, {
    onStackClick: (ids, owner, prov, ev, f) => onStackClick(ids, owner, prov, ev, f),
    onStackContext: (prov, ev, f, owner) => stackContext(prov, ev, f, owner),
    onBattleClick: (b) => openBattle(b),
    onClusterClick: (x, z) => renderer?.rig.flyTo(x, z + 0.5, Math.max(renderer.rig.min, renderer.rig.goalHeight * 0.45)),
    onStackChoose: (stacks, ev, x, z) => chooseStack(stacks, ev, x, z),
  });
  overlayEl = overlay;
  fleets = new FleetLayer(renderer, overlay, { onClick: (id) => selectFleet(id), onContext: (id, ev) => fleetContext(id, ev) });
  air = new AirLayer(renderer, overlay, (id) => seat(id), {
    onBaseClick: (prov, ids) => selectWing(nextWing(prov, ids)),
    onBaseContext: (prov, ids, ev) => { if (ids.length) selectWing(store.ui.selectedWing && ids.includes(store.ui.selectedWing) ? store.ui.selectedWing : ids[0]); openMenu(airMenu(prov, ev)); },
  });
  renderer.keepBusy(() => !!units?.animating() || !!fleets?.animating() || !!air?.animating() || !!weather?.animating() || store.ui.clock.speed > 0 || !!store.ui.roads.build);
  // the 3D pilot: ?stands=1 draws standing Chinese infantry as the Blender-made stand (render/stands.ts)
  if (new URLSearchParams(location.search).get('stands') === 'view') import('../render/standview').then((m) => m.openStandView());
  if (new URLSearchParams(location.search).get('stands') === '1') {
    import('../render/stands').then(async ({ StandLayer }) => {
      const sl = new StandLayer(renderer!);
      await sl.load();
      stands = sl;
      units!.useStands = true;
      if (import.meta.env.DEV) (window as any).__stands = sl;
      console.info(`3D stands: ${sl.bytes} bytes, ${sl.tris.join(' / ')} triangles, loaded in ${sl.loadMs} ms`);
    }).catch((e) => console.warn('3D stands unavailable', e));
  }
  renderer.onFrame((dt, t) => {
    const h = renderer!.rig.height;
    units!.frame(dt, h, t);
    stands?.frame(units!.standSpots);
    fleets!.frame(dt, h);
    air!.frame(t, h);
    towns!.frame(t, h, canvas.clientHeight, units!.figure);
    structures!.frame();
    bridges!.frame(h);
    forests!.frame(renderer!.rig.target.x, renderer!.rig.target.y, h);
    weather!.frame(dt, t);
    placeWaypoints();
    placePlanTags();
    labels!.frame();
    names!.frame(h, towns!.scale);
    clockOfDay(dt);
    netMat.uniforms.uPx.value = renderer!.pxWorld();
    netMat.uniforms.uTime.value = t;
    netMat.uniforms.uNear.value = THREE.MathUtils.clamp((60 - h) / 40, 0, 1);
    netMat.uniforms.uFocus.value = store.ui.roads.on ? 1 : 0;
    if (store.ui.screen === 'menu') {
      // behind the menu the camera drifts over the map (round the world, or back and forth over a regional map)
      if (WRAPS) renderer!.rig.goalTarget.x += dt * 1.6;
      else renderer!.rig.goalTarget.x = Math.sin(t * 0.03) * WORLD_W * 0.22;
    }
  });
  bindInput(canvas);
  syncAll(true);
  const cap = capitalOf('GER');
  if (cap) {
    const [x, z] = provWorld(cap);
    renderer.rig.jump(x - 10, z + 6, 120);
  }
  renderer.start();
  store.set({ screen: 'menu' });
  // development shortcuts: ?play=GER starts a game, &cam=lon,lat,height points the camera
  const params = new URLSearchParams(location.search);
  const play = params.get('play');
  if (play && store.v?.nations[play]) {
    await newGame(play, true);
    store.v!.pending = store.v!.pending.filter((p) => p.id >= 0);
    store.bump();
  }
  // (development builds only) ?fixture=planwar loads a fixed test scenario (see tools/Web/WebFixtures.cs)
  const fixture = params.get('fixture');
  if (fixture && import.meta.env.DEV) {
    const fx = await tryCall<View>('fixture', { name: fixture });
    if (fx.ok) { enterGame(fx.data); focusProvince(fx.data.prov.findIndex((p) => p && p[1] === 'JAP' && p[0] === 'CHI'), 26); }
    else store.toast(fx.error ?? 'No such fixture', 'bad');
  }
  const bench = params.get('bench');
  if (bench) (await import('./bench')).runBench(bench);
  const cam = params.get('cam')?.split(',').map(Number);
  if (cam && cam.length === 3) {
    const [px, py] = lonLatToPx(cam[0], cam[1]);
    const [x, z] = pxToWorld(px, py);
    renderer.rig.jump(x, z, cam[2]);
  }
}

function capitalOf(tag: Tag) {
  return store.v?.nations[tag]?.capital ?? 0;
}

/** A province's seat (its town) in world coordinates. */
export function provWorld(id: number): [number, number] {
  const [px, py] = seat(id);
  return pxToWorld(px, py);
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
  store.set({
    screen: 'game', selectedProv: 0, selectedUnits: [], panel: null, mapMode: 'political', hoverPreview: null,
    roads: { on: false, view: 'network', build: null, mode: 'route', curve: true, from: 0, to: 0, quote: null, draw: null },
    clock: { speed: 0, last: 2 }, battle: null, selectedCity: 0, selectedFleet: 0, selectedWing: 0, menu: null, transfer: null,
    armyFocus: { formation: 0, division: 0, brigade: -1, battalion: -1 }, negotiation: { partner: null, items: [], review: null, type: 'Treaty' },
    planDraft: null, planOpen: 0,
  });
  renderer?.setPhysical(false);
  renderer?.setDataFill(false);
  supplyLevels = '';
  if (v.migrated) store.toast('This save came from an older version of Iron Front and has been brought up to date (fleets, air wings, corps and harbours were set up).', 'info');
  syncAll(true);
  const cap = v.player ? capitalOf(v.player) : 0;
  if (cap) focusProvince(cap, 30);
}

export async function newGame(tag: Tag, historical: boolean) {
  store.set({ processing: true });
  const v = await call<View>('newGame', { tag, historical });
  store.set({ processing: false });
  const n = v.nations[tag];
  enterGame(v);
  const def = store.cat?.nations.find((d) => d.tag === tag);
  store.v!.pending.unshift({
    id: -1, kind: 'Notice', title: `${n.name}, ${fmtDate(v.date)}`, pic: 'politics', subject: tag, news: false,
    desc: `${def?.desc ?? ''}\n\nThe Republic begins. The great powers race for industry, colonies and allies; in two years the world may go to war. Guide ${n.name} through the age of empires and total war — the calendar does not stop in 1945.\n\nThe clock is paused. Press Space (or the play button) to let the days run, and choose a speed. Click a province to select the divisions in it; right-click to march or attack. Divisions travel only by road, rail and ferry; set them to march, rest or dig in from the army panel.`,
    options: [{ label: 'To work', tooltip: null }],
  });
  store.bump();
  saveGame(true);
}

export function hasSave() {
  try {
    const m = localStorage.getItem(META_KEY);
    return m ? (JSON.parse(m) as { player: Tag; date: { y: number; m: number; d?: number }; name: string }) : null;
  } catch {
    return null;
  }
}

export async function continueGame() {
  try {
    const save = await getSave(SAVE_KEY);
    if (!save) return false;
    enterGame(await call<View>('load', { save }));
    return true;
  } catch (e) {
    console.error(e);
    store.toast('That save could not be read (it may be from an older version).', 'bad');
    return false;
  }
}

export async function toMenu() {
  setSpeed(0);
  store.v = await call<View>('template');
  store.set({ screen: 'menu', panel: null, selectedProv: 0, selectedUnits: [], roads: { ...store.ui.roads, on: false, build: null, draw: null } });
  syncAll(true);
}

export async function toSelect() {
  store.v = await call<View>('template');
  store.set({ screen: 'select', panel: null, selectedProv: 0, selectedUnits: [] });
  syncAll(true);
  previewNation(store.ui.pickNation ?? 'CHI');
}

export async function saveGame(silent = false) {
  const v = store.v;
  if (!v?.player || store.ui.screen !== 'game') return;
  try {
    const save = await call<string>('save');
    await putSave(SAVE_KEY, save);
    localStorage.setItem(META_KEY, JSON.stringify({ player: v.player, date: v.date, name: v.nations[v.player]?.name }));
    if (!silent) store.toast('Game saved.', 'good');
  } catch (e) {
    console.error(e);
    if (!silent) store.toast('Could not save the game (storage full?).', 'bad');
  }
}

// ---- applying the engine's updates -------------------------------------------------------------------------

/** Merge a full view or a day's update from the engine into the store and redraw what changed. */
let nextNoteId = 1;
/** Reports worth a token: good and bad news for us, and wars, diplomacy and economic news that name us. */
function isNoteworthy(l: { kind: string; tags?: string[] | null }, player: string) {
  if (l.kind === 'Good' || l.kind === 'Bad') return true;
  return (l.kind === 'War' || l.kind === 'Diplo' || l.kind === 'Econ') && !!l.tags?.includes(player);
}

export function applyUpdate(u: Update | null | undefined, ms = 350) {
  if (!u) return;
  const tStart = performance.now();
  const prof: Record<string, number> = {};
  const lap = (k: string) => { prof[k] = performance.now() - tStart; };
  const v0 = store.v;
  const local = v0?.pending.filter((p) => p.id < 0) ?? [];
  let provChanged = false;
  if (u.full) {
    store.v = u;
    provChanged = true;
  } else if (v0) {
    v0.date = u.date;
    v0.day = u.day;
    v0.units = u.units;
    v0.battlesNow = u.battlesNow;
    v0.battles = u.battles;
    if (u.prov) {
      v0.prov = u.prov;
      provChanged = true;
    }
    if (u.logNew.length) {
      v0.log = [...v0.log, ...u.logNew].slice(-220);
      // the reports that matter to us wait as tokens on the left edge until read or put away
      const fresh = v0.player ? u.logNew.filter((l) => isNoteworthy(l, v0.player!)) : [];
      if (fresh.length) store.ui.notes = [...store.ui.notes, ...fresh.map((l) => ({ id: nextNoteId++, kind: l.kind, text: l.text, prov: l.prov, date: l.date }))].slice(-12);
    }
    v0.pending = u.pending;
    v0.over = u.over;
    if (u.meLite && v0.me) Object.assign(v0.me, u.meLite);
    v0.fleets = u.fleets;
    v0.wings = u.wings;
    v0.clashes = u.clashes;
    v0.structures = u.structures;
    v0.ghosts = u.ghosts;
    v0.wx = u.wx;
    v0.fx = u.fx;
    v0.formations = u.formations;
    v0.leaders = u.leaders;
    v0.transferReady = u.transferReady;
    v0.proposals = u.proposals;
    v0.plans = u.plans;
    if (u.intel !== v0.intel || u.city !== v0.city) provChanged = true;
    v0.intel = u.intel;
    v0.city = u.city;
  }
  const v = store.v!;
  if (local.length) v.pending.unshift(...local.filter((l) => !v.pending.some((p) => p.id === l.id)));
  const sel = store.ui.selectedUnits.filter((id) => v.units.some((x) => x.id === id));
  if (sel.length !== store.ui.selectedUnits.length) store.ui.selectedUnits = sel;
  reachKey = '';
  if (store.ui.selectedFleet && !v.fleets?.some((f) => f.id === store.ui.selectedFleet)) store.ui.selectedFleet = 0;
  if (store.ui.selectedWing && !v.wings?.some((w) => w.id === store.ui.selectedWing)) store.ui.selectedWing = 0;
  if (store.ui.planOpen && !v.plans?.some((p) => p.id === store.ui.planOpen)) store.ui.planOpen = 0;
  lap('merge');
  syncUnits(ms);
  fleets?.sync(v, ms);
  air?.sync(v);
  structures?.sync(v);
  if (v.wx) { renderer?.terrain.setWeather(v.wx); weather?.setWeather(v.wx); }
  weather?.setDisasters(v.fx, v.day);
  lap('units');
  // two corps asked to reorganise have met: open the transfer
  const tr = (v.transferReady ?? []).find((t) => t[0] && t[1]);
  if (tr && !store.ui.transfer) store.ui.transfer = { a: tr[0], b: tr[1], prov: tr[2] };
  if (provChanged) {
    syncMap();
    lap('map');
    towns?.update(v);
    lap('towns');
    labels?.update(v);
    if (store.cat) names?.update(v, store.cat);
    lap('labels');
  } else if (store.ui.planOpen && store.ui.screen === 'game') syncMap(); // (the open plan's dangers and fallback line, day by day)
  // the supply map mode follows the engine's supply day by day
  if (store.ui.mapMode === 'supply' && v.day !== supplyDay) refreshSupply();
  if (u.full) syncRoads(true);
  syncOrders();
  lap('orders');
  // news of the day for the player
  const me = v.player;
  const fresh = u.full ? [] : u.logNew;
  for (const l of fresh) {
    if (!me || !l.tags?.includes(me)) continue;
    if (l.kind === 'War' || l.kind === 'Bad') store.toast(l.text, 'bad');
    else if (l.kind === 'Good') store.toast(l.text, 'good');
  }
  for (const b of v.battles) {
    const [x, z] = provWorld(b.prov);
    units?.battle(nearestCopy(x, renderer!.rig.target.x), z);
  }
  // naval battles, convoy attacks, air combat and bombing raids of the day
  for (const [cx, cy, kind] of v.clashes ?? []) {
    const [x, z] = pxToWorld(cx, cy);
    const wx = nearestCopy(x, renderer!.rig.target.x);
    if (kind === 1 || kind === 2) { units?.flash(wx, z, true); units?.flash(wx + 0.05, z - 0.04); }
    else if (kind === 4) units?.flash(wx, z, true);
    else units?.flash(wx, z);
  }
  if (store.ui.battle) {
    const cur = v.battlesNow.find((b) => b.id === store.ui.battle!.id);
    store.ui.battle = cur ?? null;
  }
  renderer?.invalidate();
  store.bump();
  if (import.meta.env.DEV) (window as any).__applyProf = prof;
  if (import.meta.env.DEV) { (window as any).__applyProf = prof; (window as any).__store = store; }
}

/** @deprecated name kept for panels: apply a view returned by an order. */
export const applyView = (v: Update | null | undefined) => applyUpdate(v);

// ---- the clock ----------------------------------------------------------------------------------------------

let clockRunning = false;

export function setSpeed(speed: number) {
  const s = Math.max(0, Math.min(SPEEDS.length - 1, speed));
  store.set({ clock: { speed: s, last: s > 0 ? s : store.ui.clock.last } });
  if (s > 0) runClock();
}

export function togglePause() {
  const c = store.ui.clock;
  // time cannot run past a decision: pressing play opens the first one waiting
  const waiting = blockingDecisions();
  if (!c.speed && waiting.length) { store.set({ openPending: waiting[0].id }); return; }
  setSpeed(c.speed > 0 ? 0 : c.last || 2);
}

/** Decisions that stop the clock until answered. */
export function blockingDecisions() {
  return (store.v?.pending ?? []).filter((p) => !p.news || p.options.length > 1);
}

async function runClock() {
  if (clockRunning) return;
  clockRunning = true;
  try {
    while (store.ui.clock.speed > 0 && store.ui.screen === 'game' && store.v && !store.v.over) {
      if (blockingDecisions().length) {
        store.set({ clock: { speed: 0, last: store.ui.clock.speed } });
        break;
      }
      const ms = SPEEDS[store.ui.clock.speed];
      const t0 = performance.now();
      const u = await call<Update>('tick', { days: 1 });
      applyUpdate(u, ms);
      if (u.full) saveGame(true);
      const left = ms - (performance.now() - t0);
      if (left > 0) await sleep(left);
    }
  } catch (e: any) {
    console.error(e);
    store.toast(`The clock stopped: ${e?.message ?? e}`, 'bad');
    store.set({ clock: { speed: 0, last: store.ui.clock.last } });
  }
  clockRunning = false;
}

// ---- pending decisions --------------------------------------------------------------------------------------

export async function resolvePending(id: number, option: number) {
  const v = store.v;
  if (!v) return;
  const wasOpen = store.ui.openPending === id;
  if (id < 0) {
    v.pending = v.pending.filter((p) => p.id !== id);
    store.bump();
  } else applyUpdate(await call<View>('resolve', { id, option }));
  // answered from the window: go on to the next decision that holds the clock, else close
  if (wasOpen) store.set({ openPending: blockingDecisions()[0]?.id ?? null });
}

// ---- selection & orders --------------------------------------------------------------------------------------

/** Clear every kind of selection (a province, troops, a town, a fleet, an air wing). */
function clearSelection() {
  store.ui.selectedUnits = [];
  store.ui.selectedCity = 0;
  store.ui.selectedFleet = 0;
  store.ui.selectedWing = 0;
  store.ui.menu = null;
  towns?.setSelected(0);
  if (names) names.selected = 0;
  fleets?.setSelected(0);
  air?.setSelected(0);
}

/**
 * Clicking a counter (or the figures) selects that formation. Ctrl- (or shift-) click adds it to the selection or takes
 * it out again; several formations selected stay separate formations. Foreign troops are only inspected: what our
 * intelligence knows of them is shown, and they never become controllable.
 */
function onStackClick(ids: number[], owner: Tag, prov: number, ev: MouseEvent, formation: number) {
  const v = store.v;
  if (!v || store.ui.screen !== 'game') return;
  if (owner !== v.player) {
    clearSelection();
    clearPreview();
    store.set({ selectedUnits: ids, selectedProv: prov, armyFocus: { formation, division: 0, brigade: -1, battalion: -1 } });
    renderer?.setSelected(prov);
    refreshReach();
    syncUnits();
    return;
  }
  const add = ev.ctrlKey || ev.metaKey || ev.shiftKey;
  const mine = store.ui.selectedUnits.filter((id) => v.units.find((u) => u.id === id)?.owner === v.player);
  let sel: number[];
  if (add && ids.every((id) => mine.includes(id))) sel = mine.filter((id) => !ids.includes(id));
  else sel = add ? [...new Set([...mine, ...ids])] : ids;
  clearSelection();
  clearPreview();
  const focus = sel.length && ids.some((id) => sel.includes(id)) ? formation : v.units.find((u) => u.id === sel[0])?.f ?? 0;
  store.set({ selectedUnits: sel, selectedProv: prov, panel: store.ui.panel === 'battle' ? null : store.ui.panel, armyFocus: { formation: focus, division: 0, brigade: -1, battalion: -1 } });
  renderer?.setSelected(prov);
  refreshReach();
  syncUnits();
}

/** Drop the troop selection and everything drawn for it (reach, planned route, waypoints). */
export function deselectUnits() {
  store.set({ selectedUnits: [], armyFocus: { formation: 0, division: 0, brigade: -1, battalion: -1 } });
  clearPreview();
  refreshReach();
  syncUnits();
}

/** A counter standing for several formations: choose which (each stays its own formation). */
function chooseStack(stacks: { units: number[]; owner: Tag; prov: number; formation: number; name: string }[], ev: MouseEvent, x: number, z: number) {
  const v = store.v;
  if (!v) return;
  const mine = stacks.filter((s) => s.owner === v.player);
  const items: ContextMenu['items'] = [];
  for (const st of stacks) {
    const own = st.owner === v.player;
    items.push({
      label: `${own ? '' : (v.nations[st.owner]?.adj ?? st.owner) + ' — '}${st.name}`,
      hint: `${st.units.length} division${st.units.length === 1 ? '' : 's'} at ${provName(st.prov)}${own ? '' : ' (inspect: what our intelligence knows)'}`,
      run: () => onStackClick(st.units, st.owner, st.prov, { ctrlKey: false, metaKey: false, shiftKey: false } as MouseEvent, st.formation),
    });
  }
  if (mine.length > 1) items.push({ label: `All ${mine.length} of our formations`, hint: 'Select them together (they stay separate formations)', run: () => { onStackClick([...new Set(mine.flatMap((s) => s.units))], v.player!, mine[0].prov, { ctrlKey: false, metaKey: false, shiftKey: false } as MouseEvent, mine[0].formation); } });
  items.push({ label: 'Zoom in', hint: 'Bring the camera down to tell them apart', run: () => renderer?.rig.flyTo(x, z + 0.5, Math.max(renderer.rig.min, renderer.rig.goalHeight * 0.45)) });
  openMenu({ x: ev.clientX, y: ev.clientY, title: `${stacks.length} formations here`, items });
}

export function selectUnits(ids: number[], formation?: number) {
  clearPreview();
  store.ui.selectedCity = 0;
  store.ui.selectedFleet = 0;
  store.ui.selectedWing = 0;
  fleets?.setSelected(0);
  air?.setSelected(0);
  towns?.setSelected(0);
  const f = formation ?? store.v?.units.find((u) => u.id === ids[0])?.f ?? 0;
  // (as in HOI4, the selected troops' panel and a department window share the left of the screen: troops chosen on the
  // map close the window)
  const panel = ids.length && store.ui.panel && store.ui.panel !== 'roads' ? null : store.ui.panel;
  store.set({ selectedUnits: ids, armyFocus: { formation: f, division: 0, brigade: -1, battalion: -1 }, panel });
  refreshReach();
  syncUnits();
}

/**
 * Clicking a province shows it and, as in Total War, selects our field forces standing there at once so a right-click
 * can send them on (garrisons inside the town are selected through the town). Pick single divisions in the army panel.
 */
export function selectProvince(id: number, add = false) {
  const v = store.v;
  // clicking the land selects the province, never the troops standing on it: armies are picked by their icon or model
  const keep = add ? [...store.ui.selectedUnits] : [];
  clearSelection();
  clearPreview();
  const sel = keep;
  const f = v?.units.find((u) => u.id === sel[0])?.f ?? 0;
  store.set({ selectedProv: id, selectedUnits: sel, armyFocus: { formation: f, division: 0, brigade: -1, battalion: -1 } });
  renderer?.setSelected(id);
  if (v && store.ui.screen === 'select' && id) {
    const owner = v.prov[id]?.[0];
    if (owner && v.nations[owner]?.alive) store.set({ pickNation: owner });
  }
  refreshReach();
  syncUnits();
}

/** A town: its dossier (and our garrison in it, selected). */
export function selectCity(id: number) {
  const v = store.v;
  if (!v || store.ui.screen !== 'game') return;
  clearSelection();
  clearPreview();
  towns?.setSelected(id);
  if (names) names.selected = id;
  // the town's dossier only; its garrison is picked from the dossier or its own marker
  store.set({ selectedCity: id, selectedProv: id, selectedUnits: [] });
  renderer?.setSelected(id);
  refreshReach();
  syncUnits();
}

export function selectFleet(id: number) {
  if (!store.v || store.ui.screen !== 'game') return;
  clearSelection();
  fleets?.setSelected(id);
  store.set({ selectedFleet: id, selectedProv: 0 });
  renderer?.setSelected(0);
  refreshReach();
  syncUnits();
}

export function selectWing(id: number) {
  if (!store.v || store.ui.screen !== 'game' || !id) return;
  clearSelection();
  air?.setSelected(id);
  store.set({ selectedWing: id, selectedProv: 0 });
  renderer?.setSelected(0);
  refreshReach();
  syncUnits();
}

/** Repeated clicks on an airfield cycle through the wings based there. */
function nextWing(_prov: number, ids: number[]) {
  const cur = store.ui.selectedWing;
  const i = ids.indexOf(cur);
  return ids[(i + 1) % ids.length] ?? 0;
}

export function openMenu(m: ContextMenu | null) {
  store.set({ menu: m });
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

/** Where the selection can march (fetched from the engine, then drawn on the map). */
async function refreshReach(force = false) {
  if (force) reachKey = '';
  const sel = myReady();
  if (!sel.length) {
    reach = null;
    reachKey = '';
    syncMap();
    return;
  }
  const key = sel.map((u) => u.id).join(',') + '|' + sel.map((u) => u.prov).join(',');
  if (key === reachKey) return;
  reachKey = key;
  const r = await call<ReachResult>('reach', { units: sel.map((u) => u.id) });
  if (reachKey !== key) return;
  reach = r;
  syncMap();
}

export const currentReach = () => reach;

/**
 * Right-click on a province with troops selected. Into a province where our own field forces stand, the troops are
 * offered a choice: merge into that corps, transfer divisions between the two, or cancel (a right-click on the town
 * itself marches them into it as a garrison instead).
 */
export async function orderTo(target: number, opts: { city?: boolean; join?: number; mode?: number; ev?: MouseEvent; at?: [number, number] } = {}) {
  const v = store.v;
  if (!v || store.ui.screen !== 'game') return;
  const sel = myReady();
  if (!sel.length || !target) return;
  // (right-clicking another corps' counter offers to merge; a point on the land is simply a place to go)
  if (!opts.city && !opts.join && opts.ev && !opts.at) {
    const selSet = new Set(sel.map((u) => u.id));
    const here = v.units.filter((u) => u.prov === target && u.owner === v.player && !u.transit && !u.city && u.next <= 0 && !selSet.has(u.id));
    const corps = [...new Set(here.map((u) => u.f))].filter((f) => f > 0);
    if (here.length && !v.units.some((u) => u.prov === target && atWar(v.player!, u.owner))) {
      const f = corps[0] ?? 0;
      const fv = v.formations?.find((x) => x.id === f);
      openMenu({
        x: opts.ev.clientX, y: opts.ev.clientY,
        title: `Our troops at ${provName(target)}${fv ? ` — ${fv.name}` : ''}`,
        items: [
          { label: 'Merge', hint: `March there and join ${fv?.name ?? 'the forces there'} (one corps, one commander)`, disabled: fv && here.length + sel.length > 6 ? 'A corps holds at most six divisions' : null, run: () => orderTo(target, { join: f || -1, mode: 1 }) },
          { label: 'Transfer', hint: 'March there, then exchange divisions between the two corps', run: () => orderTo(target, { join: f || -1, mode: 2 }) },
          { label: 'Cancel', hint: 'Give no order (right-click the town itself to garrison it)', run: () => undefined },
        ],
      });
      return;
    }
  }
  // the exact point clicked: the troops go by road or rail to the province, then across country to it
  const at = opts.at && !opts.city && !opts.join ? { x: opts.at[0], y: opts.at[1] } : {};
  const res = await call<{ msg: string | null; error?: boolean; view: Update }>('moveEx', { units: sel.map((u) => u.id), target, join: Math.max(0, opts.join ?? 0), mode: opts.mode ?? 0, city: !!opts.city, ...at });
  applyUpdate(res.view, 400);
  if (res.msg) store.toast(res.msg, res.error ? 'bad' : 'info');
  clearPreview();
}

/** Several formations selected: send them together in the chosen manner (group, spread out, concentrated). */
export async function orderGroup(target: number, at: [number, number] | null) {
  const sel = myReady();
  if (!sel.length) return;
  const res = await call<{ msg: string | null; error?: boolean; view: Update }>('moveGroup', { units: sel.map((u) => u.id), target, mode: store.ui.groupMode, ...(at ? { x: at[0], y: at[1] } : {}) });
  applyUpdate(res.view, 400);
  if (res.msg) store.toast(res.msg, res.error ? 'bad' : 'info');
  clearPreview();
}

/** Shift+right-click: add a waypoint to the selection's march (or start one). */
export async function addWaypoint(target: number, at: [number, number] | null, city = false) {
  const sel = myReady();
  if (!sel.length) return;
  const res = await tryCall<{ msg: string | null; error?: boolean; view: Update }>('orderAppend', { units: sel.map((u) => u.id), target, city, ...(at && !city ? { x: at[0], y: at[1] } : {}) });
  if (res.data?.view) applyUpdate(res.data.view, 400);
  if (!res.ok) store.toast(res.error ?? 'Cannot add that waypoint.', 'bad');
  else if (res.data?.msg) store.toast(res.data.msg, res.data.error ? 'bad' : 'info');
}

/** Stop the selection at once (the march ends where they stand). */
export async function stopSelected() {
  const ids = myReady().map((u) => u.id);
  if (!ids.length) return;
  await act('orderStop', { units: ids });
  clearPreview();
}

export async function removeWaypoint(index: number) {
  const ids = myReady().map((u) => u.id);
  if (ids.length) await act('orderRemoveWaypoint', { units: ids, index });
}

export async function leaveTown() {
  const ids = selectedUnitObjs().filter((u) => u.owner === store.v?.player && u.city).map((u) => u.id);
  if (ids.length) await act('leaveCity', { units: ids });
}

/**
 * Right-click on another of our formations with troops selected: what the two can do together — follow, support,
 * merge, exchange divisions, and (for corps) join its army or form a new army with it. Only what the chain of
 * command allows is offered; nothing merges unless asked.
 */
function formationMenu(ev: MouseEvent, prov: number, targetFormation: number, targetUnits: number[]) {
  const v = store.v;
  if (!v) return;
  const sel = myReady();
  if (!sel.length) return;
  const tf = v.formations?.find((f) => f.id === targetFormation);
  const sf = [...new Set(sel.map((u) => u.f))].map((id) => v.formations?.find((f) => f.id === id)).filter((f): f is NonNullable<typeof f> => !!f);
  const name = tf?.name ?? `the troops at ${provName(prov)}`;
  const here = targetUnits.length;
  const items: ContextMenu['items'] = [
    { label: 'Follow', hint: `March after ${name} wherever it goes`, disabled: tf ? null : 'Only a formation can be followed', run: () => act('orderFollow', { units: sel.map((u) => u.id), target: targetFormation }) },
    { label: 'Support', hint: `Stay close to ${name} and join its battles`, disabled: tf ? null : 'Only a formation can be supported', run: () => act('orderFollow', { units: sel.map((u) => u.id), target: targetFormation, support: true }) },
    { label: 'Merge', hint: `March there and join ${name} (one corps, one commander)`, disabled: here + sel.length > 6 ? 'A corps holds at most six divisions' : null, run: () => { if (confirm(`Merge ${sel.length} division${sel.length === 1 ? '' : 's'} into ${name}? They become one corps under its commander.`)) orderTo(prov, { join: targetFormation || -1, mode: 1 }); } },
    { label: 'Exchange divisions', hint: 'March there, then move divisions between the two corps', run: () => orderTo(prov, { join: targetFormation || -1, mode: 2 }) },
  ];
  const parent = tf?.parent ? v.formations?.find((f) => f.id === tf.parent) : undefined;
  if (tf && tf.level === 0 && sf.length && sf.every((f) => f.level === 0)) {
    if (parent && sf.some((f) => f.parent !== parent.id)) items.push({ label: `Attach to ${parent.name}`, hint: `Put the selected corps under ${parent.name}'s command`, run: () => Promise.all(sf.map((f) => act('attachFormation', { id: f.id, parent: parent.id }))).then(() => store.toast(`Now under ${parent.name}.`, 'good')) });
    if (!tf.parent && sf.every((f) => !f.parent)) items.push({ label: 'Form an army', hint: `Raise a new army from ${name} and the selected corps`, run: () => act('raise', { ids: [tf.id, ...sf.map((f) => f.id)] }, 'A new army is formed.') });
  }
  items.push({ label: 'Cancel', hint: 'Give no order', run: () => undefined });
  openMenu({ x: ev.clientX, y: ev.clientY, title: `Our troops — ${name}`, items });
}

/** Right-click on water with troops selected: embark for that point at sea (or change a convoy's course). */
export async function seaMoveTo(x: number, y: number, prov = 0) {
  const sel = selectedUnitObjs().filter((u) => u.owner === store.v?.player);
  if (!sel.length) return;
  const res = await tryCall<{ msg: string | null; view: Update }>('seaMove', { units: sel.map((u) => u.id), x, y, prov });
  if (res.data?.view) applyUpdate(res.data.view, 400);
  if (!res.ok) store.toast(res.error ?? 'That voyage is not possible.', 'bad');
  else if (res.data?.msg) store.toast(res.data.msg);
}

/** Right-click on a counter with troops selected: attack it if hostile, or the formation menu if it is ours. */
function stackContext(prov: number, ev: MouseEvent, f: number, owner: Tag) {
  const v = store.v;
  if (!v || !myReady().length) return;
  if (owner !== v.player) {
    if (!atWar(v.player!, owner)) { store.toast(`Those are ${v.nations[owner]?.adj ?? owner} troops: we are not at war with them.`, 'bad'); return; }
    // an enemy force: attack the province it holds (HOI4), or go after the force itself wherever it goes
    const theirs = v.units.filter((u) => u.prov === prov && u.owner === owner && (f <= 0 || u.f === f));
    const lead = theirs.sort((a, b) => (b.str ?? 0) - (a.str ?? 0))[0];
    const name = (f > 0 ? v.formations?.find((x) => x.id === f)?.name : null) ?? lead?.name ?? `the ${v.nations[owner]?.adj ?? owner} troops`;
    const sel = myReady();
    openMenu({
      x: ev.clientX, y: ev.clientY,
      title: `${v.nations[owner]?.name ?? owner} — ${name}`,
      items: [
        { label: `Attack ${provName(prov)}`, hint: 'Attack the province: the battle is fought from where our troops stand, and they march in once it is won', run: () => orderTo(prov) },
        {
          label: `Attack ${name}`, hint: 'Go after this force: attack it here, and if it falls back, pursue it and attack again until it is destroyed',
          disabled: lead ? null : 'No division to target',
          run: async () => {
            const res = await tryCall<{ msg: string | null; view: Update }>('orderHunt', { units: sel.map((u) => u.id), target: lead!.id });
            if (res.data?.view) applyUpdate(res.data.view, 400);
            store.toast(res.ok ? res.data?.msg ?? 'Done.' : res.error ?? 'Cannot attack it.', res.ok ? 'info' : 'bad');
            clearPreview();
          },
        },
        { label: 'Cancel', hint: 'Give no order', run: () => undefined },
      ],
    });
    return;
  }
  const targetUnits = v.units.filter((u) => u.f === f && u.prov === prov).map((u) => u.id);
  if (targetUnits.some((id) => store.ui.selectedUnits.includes(id))) return;
  formationMenu(ev, prov, f, targetUnits);
}

/** Right-click on a town: march the selection into it as a garrison (or its base camp), with no merge prompt. */
function cityContext(prov: number, ev: MouseEvent) {
  const v = store.v;
  if (!v) return;
  if (store.ui.selectedUnits.length) { orderTo(prov, { city: true }); return; }
  if (store.ui.selectedWing) { openMenu(airMenu(prov, ev)); return; }
  if (store.ui.selectedFleet) { fleetOrders(store.ui.selectedFleet, ev, prov, 0, 0); return; }
}

const STANCE_DONE: Record<string, string> = {
  Idle: 'The divisions halt in their normal posture.', March: 'Formed up in march columns, ready to move off.', ForcedMarch: 'Forced march: the columns push on as hard as they can.',
  Entrench: 'The divisions start digging in.', Encamp: 'The divisions make camp: rest, refit and replacements.', Recon: 'Patrols go out: the force scouts ahead.',
  Reserve: 'Held in reserve: ready to move up to any battle close by.', Redeploy: 'Strategic redeployment: the troops entrain for a fast move through friendly territory.',
};

export async function setStance(stance: import('../types').Stance) {
  const ids = myReady().map((u) => u.id);
  if (!ids.length) { store.toast('Select troops of ours first.', 'bad'); return; }
  const res = await call<{ msg: string | null; view: Update }>('stance', { units: ids, stance });
  applyUpdate(res.view);
  store.toast(res.msg ? `Cannot: ${res.msg}` : STANCE_DONE[stance] ?? 'Done.', res.msg ? 'bad' : 'info');
  refreshReach(true);
}

// ---- fleets and air wings --------------------------------------------------------------------------------------

function fleetContext(id: number, ev: MouseEvent) {
  const v = store.v;
  if (!v) return;
  const f = v.fleets.find((x) => x.id === id);
  if (!f) return;
  if (f.owner === v.player) { selectFleet(id); return; }
  // an enemy fleet: send ours to hunt it
  if (store.ui.selectedFleet) fleetOrders(store.ui.selectedFleet, ev, 0, f.x, f.y);
}

const FLEET_MISSIONS: { id: FleetView['mission']; label: string; hint: string; prov?: boolean; sea?: boolean }[] = [
  { id: 'Patrol', label: 'Sail here and patrol', hint: 'Steam to this point and watch these waters: engage enemy squadrons and convoys that come within reach', sea: true },
  { id: 'Intercept', label: 'Hunt enemy fleets', hint: 'Seek out and engage enemy squadrons in this area', sea: true },
  { id: 'Escort', label: 'Escort convoys', hint: 'Protect our troopships and merchantmen in this area', sea: true },
  { id: 'Raid', label: 'Raid shipping', hint: 'Cruisers and submarines sink the enemy’s merchantmen: his trade and supply suffer', sea: true },
  { id: 'Blockade', label: 'Blockade the port', hint: 'Close this harbour: its supply and trade by sea are cut', prov: true },
  { id: 'Bombard', label: 'Bombard the coast', hint: 'Heavy guns support our troops fighting here (+attack) and batter its forts', prov: true },
];

/** Orders for a fleet at a point at sea or against a coastal province. */
export function fleetOrders(id: number, ev: MouseEvent, prov: number, x: number, y: number) {
  const v = store.v;
  if (!v) return;
  const f = v.fleets.find((q) => q.id === id);
  if (!f || f.owner !== v.player) return;
  const coastal = prov > 0 && !!store.map?.provinces[prov]?.coastal;
  const hostile = prov > 0 && atWar(v.player!, v.prov[prov]?.[1] ?? '');
  const items: ContextMenu['items'] = [];
  for (const m of FLEET_MISSIONS) {
    if (m.prov && !(coastal && hostile)) continue;
    if (m.sea && prov > 0 && !coastal) continue;
    items.push({ label: m.label, hint: m.hint, run: () => act('fleetMission', { id, mission: m.id, x, y, prov: m.prov ? prov : 0 }, `The ${f.name}: ${m.label.toLowerCase()}.`) });
  }
  if (prov > 0 && (v.prov[prov]?.[7] ?? 0) > 0 && (v.prov[prov]?.[1] === v.player || sameFaction(v.player!, v.prov[prov]?.[1] ?? ''))) items.push({ label: 'Base here', hint: 'Make this harbour the fleet’s home port', run: () => act('fleetRebase', { id, prov }, `The ${f.name} moves its base to ${provName(prov)}.`) });
  items.push({ label: 'Return to port', hint: 'Back to the home port to refit (readiness recovers there)', run: () => act('fleetMission', { id, mission: 'Port', x: 0, y: 0, prov: 0 }, `The ${f.name} returns to port.`) });
  openMenu({ x: ev.clientX, y: ev.clientY, title: `${f.name} — orders`, items });
}

const AIR_MISSIONS: { id: WingView['mission']; label: string; hint: string; types: string[]; sea?: boolean }[] = [
  { id: 'Superiority', label: 'Air superiority', hint: 'Fighters sweep the sky over this area: our battles below gain, the enemy’s aircraft suffer', types: ['FTR'] },
  { id: 'Intercept', label: 'Intercept raids', hint: 'Defend this area against enemy bombers and reconnaissance', types: ['FTR'] },
  { id: 'Support', label: 'Close support', hint: 'Attack enemy troops in battle here (+attack or +defence for our side)', types: ['FTR', 'BMB'] },
  { id: 'Bombing', label: 'Strategic bombing', hint: 'Bomb its factories, railways, harbour and airfield', types: ['BMB'] },
  { id: 'Recon', label: 'Reconnaissance', hint: 'Photograph the area: enemy troops, and a full survey of its cities (industry, forts, bases)', types: ['RCN'] },
  { id: 'NavalPatrol', label: 'Maritime patrol', hint: 'Find enemy fleets and convoys at sea for our warships', types: ['NAV', 'BMB', 'RCN'], sea: true },
  { id: 'Airlift', label: 'Airlift supplies', hint: 'Fly supplies to troops cut off or far from the railheads', types: ['TRN'] },
];

function airMenu(prov: number, ev: MouseEvent, x = 0, y = 0): ContextMenu | null {
  const v = store.v;
  const w = v?.wings.find((q) => q.id === store.ui.selectedWing);
  if (!v || !w || w.owner !== v.player) return null;
  const items: ContextMenu['items'] = [];
  for (const m of AIR_MISSIONS) {
    if (!m.types.includes(w.type)) continue;
    if (m.sea && prov > 0) continue;
    if (!m.sea && prov <= 0) continue;
    items.push({ label: m.label, hint: m.hint, run: () => act('wingMission', { id: w.id, mission: m.id, prov, x, y }, `The ${w.name}: ${m.label.toLowerCase()}${prov ? ` over ${provName(prov)}` : ''}.`) });
  }
  if (prov > 0 && (v.prov[prov]?.[8] ?? 0) > 0 && v.prov[prov]?.[1] === v.player) items.push({ label: 'Move to this airfield', hint: 'Rebase the wing here (closer to the front means more targets in range)', run: () => act('wingRebase', { id: w.id, prov }, `The ${w.name} moves to ${provName(prov)}.`) });
  items.push({ label: 'Stand down', hint: 'Keep the wing on the ground: readiness and losses recover', run: () => act('wingMission', { id: w.id, mission: 'Idle', prov: 0, x: 0, y: 0 }, `The ${w.name} stands down.`) });
  return { x: ev.clientX, y: ev.clientY, title: `${w.name} — ${MISSION_LABEL[w.mission]}`, items };
}

export async function disbandSelected() {
  const ids = myReady().map((u) => u.id);
  if (!ids.length) return;
  applyUpdate(await call<View>('disband', { units: ids }));
  store.set({ selectedUnits: [] });
}

export function focusProvince(id: number, height?: number) {
  if (!renderer || !id || !store.map?.provinces[id]) return;
  const [x, z] = provWorld(id);
  renderer.rig.flyTo(x, z + 1, height ?? Math.min(renderer.rig.goalHeight, 30));
}

/** Fly to a point of the map (map pixels): a fleet at sea, a convoy. */
export function focusPx(px: number, py: number, height?: number) {
  if (!renderer) return;
  const [x, z] = pxToWorld(px, py);
  renderer.rig.flyTo(nearestCopy(x, renderer.rig.goalTarget.x), z + 1, height ?? Math.min(renderer.rig.goalHeight, 30));
}

/** The minimap: drawn by the renderer into this element (the globe, bottom right). */
export function attachGlobe(el: HTMLElement | null) {
  renderer?.setMinimap(el);
}

/** Where the minimap looks and the outline of the view on it (see MapRenderer.minimapView). */
export function globeView() {
  return renderer?.minimapView() ?? null;
}

/** Fly to the point under the minimap at (u, v), 0–1 across it. */
export function globeClick(u: number, v: number) {
  const g = renderer?.minimapView();
  if (!g) return;
  const [px, py] = worldToPx(g.cx + (u - 0.5) * g.span, g.cz + (v - 0.5) * g.span);
  focusPx(px, py);
}

/** The camera's position over the map (map pixels), for the globe. */
export function cameraPx(): [number, number] | null {
  if (!renderer) return null;
  return worldToPx(renderer.rig.goalTarget.x, renderer.rig.goalTarget.y);
}

// ---- build mode: choosing the province, placing and pulling down ------------------------------------------------

let buildRot = 0;
let lastHover: { hit: ReturnType<MapRenderer['pick']>; x: number; y: number } | null = null;

/** Why a building cannot stand on this plot of the map (the engine checks money, slots and technology). */
export function plotError(kind: string, prov: number, px: number, py: number): string | null {
  const m = store.map, v = store.v, def = store.cat?.structureDefs.find((d) => d.id === kind);
  if (!m || !v || !def) return 'Unknown building';
  if (def.city) return null;
  const x = Math.floor(((px % m.width) + m.width) % m.width), y = Math.floor(py);
  if (y < 0 || y >= m.height) return 'Off the map';
  const here = m.ids[y * m.width + x];
  if (here === 0) return 'Not on water';
  if (here !== prov) return `Outside ${provName(prov)}`;
  const coast = coastDistance(px, py);
  if (def.coast && coast > 2.5) return 'Must stand on the shore';
  if (coast < 0.3) return 'Too close to the water\'s edge';
  const h = elevation(px, py);
  const slope = Math.max(Math.abs(elevation(px + 1, py) - elevation(px - 1, py)), Math.abs(elevation(px, py + 1) - elevation(px, py - 1))) / 2;
  if (h > 2000 || slope > (def.flat ? 60 : 160)) return def.flat ? 'A runway needs level ground' : 'Too steep: mountains';
  const seat = m.provinces[prov];
  if (seat && Math.hypot(seat.seedX - px, seat.seedY - py) < 2.2) return 'The town stands here (city upgrades: click the town)';
  if ((v.structures ?? []).some((s) => Math.abs(s.x - px) < PLOT_PX && Math.abs(s.y - py) < PLOT_PX)) return 'Too close to another building';
  return null;
}

function buildHover(hit: ReturnType<MapRenderer['pick']>, x: number, y: number) {
  lastHover = { hit, x, y };
  const b = store.ui.build;
  if (!b?.item || !b.prov || !hit) { structures?.setGhost(null); if (store.ui.hoverPreview) store.set({ hoverPreview: null }); return; }
  const def = store.cat?.structureDefs.find((d) => d.id === b.item);
  if (!def) return;
  if (def.city) {
    structures?.setGhost(null);
    const onTown = towns?.pick(x, y, renderer!.canvas) === b.prov;
    store.set({ hoverPreview: { x, y, html: onTown ? `<b>${def.name}</b><div class="hint">Click the town to build</div>` : `<b>${def.name}</b><div class="hint">Click the town of ${provName(b.prov)}</div>` } });
    return;
  }
  const err = plotError(b.item, b.prov, hit.px, hit.py);
  structures?.setGhost(b.item, hit.px, hit.py, !err, buildRot);
  store.set({ hoverPreview: { x, y, html: `<b>${def.name}</b>${err ? `<div class="bad">${err}</div>` : '<div class="hint">Click to build · R to turn · right-click to put down</div>'}` } });
}

async function buildClick(button: number, id: number, hit: ReturnType<MapRenderer['pick']>, e: MouseEvent) {
  const b = store.ui.build!;
  const v = store.v!;
  if (button === 2) {
    if (b.item) { store.set({ build: { ...b, item: null }, hoverPreview: null }); structures?.setGhost(null); return; }
    const s = structures?.pick(e.clientX, e.clientY, renderer!.canvas);
    if (s && s.owner === v.player) {
      const def = store.cat?.structureDefs.find((d) => d.id === s.kind);
      openMenu({
        x: e.clientX, y: e.clientY, title: `${def?.name ?? s.kind}${s.months > 0 ? ` — ${Math.ceil(s.months)} months to go` : ''}`,
        items: [{ label: s.months > 0 ? 'Abandon the works' : 'Demolish', hint: s.months > 0 ? 'Half the unspent money comes back' : 'Its level goes with it; some salvage comes back', run: () => act('demolishStructure', { id: s.id }, `${def?.name ?? 'The building'} ${s.months > 0 ? 'abandoned' : 'demolished'}.`) }],
      });
    }
    return;
  }
  if (button !== 0 || !hit) return;
  // choosing the province (one of ours) first, or another one
  if (!b.item || !b.prov) {
    if (id && v.prov[id]?.[0] === v.player && v.prov[id]?.[1] === v.player) {
      store.set({ build: { ...b, prov: id } });
      renderer?.setSelected(id);
      refreshBuildOptions();
    } else if (id) store.toast('Choose one of our own provinces (not occupied).', 'bad');
    return;
  }
  const def = store.cat?.structureDefs.find((d) => d.id === b.item);
  if (!def) return;
  if (def.city) {
    if (towns?.pick(e.clientX, e.clientY, renderer!.canvas) !== b.prov) { store.toast(`Click the town of ${provName(b.prov)} to build ${def.name.toLowerCase()}.`, 'bad'); return; }
    if (await act('place', { prov: b.prov, kind: b.item, x: 0, y: 0, rot: 0 }, `${def.name} under way in ${provName(b.prov)}.`)) refreshBuildOptions();
    return;
  }
  const err = plotError(b.item, b.prov, hit.px, hit.py);
  if (err) { store.toast(err, 'bad'); return; }
  if (await act('place', { prov: b.prov, kind: b.item, x: hit.px, y: hit.py, rot: buildRot }, `${def.name} under way in ${provName(b.prov)}.`)) refreshBuildOptions();
}

/** The builder's prices and what stands in the way, for the chosen province. */
export async function refreshBuildOptions() {
  const b = store.ui.build;
  if (!b?.prov) { store.set({ buildOptions: null }); return; }
  const res = await tryCall<BuildOptionsView>('buildOptions', { prov: b.prov });
  if (res.ok && res.data && store.ui.build?.prov === b.prov) store.set({ buildOptions: res.data });
}

export function pickBuildItem(item: string | null) {
  const b = store.ui.build;
  if (!b) return;
  if (store.ui.roads.build) setRoadBuild(null);
  store.set({ build: { ...b, item: b.item === item ? null : item } });
  if (!item) structures?.setGhost(null);
}

/** Build mode on or off: the interface hides and the builder's tray opens (on our selected province, if any). */
export function enterBuildMode() {
  if (store.ui.build) {
    if (store.ui.roads.build) setRoadBuild(null);
    store.set({ build: null, buildOptions: null, hoverPreview: null });
    structures?.setGhost(null);
    return;
  }
  const v = store.v;
  const prov = store.ui.selectedProv && v?.prov[store.ui.selectedProv]?.[0] === v?.player ? store.ui.selectedProv : 0;
  store.set({ build: { prov, item: null }, buildOptions: null, panel: null, profile: false, dock: null, selectedUnits: [], selectedFleet: 0, selectedWing: 0, menu: null, openPending: null, hoverPreview: null });
  if (prov) { renderer?.setSelected(prov); refreshBuildOptions(); }
}

/**
 * Build mode's roads and railways: lay one by drawing on the map — click to set points (each stretch curving on
 * from the last), or press and drag for a straight stretch — then Enter to build. Picking the same kind again puts
 * the tool down.
 */
export function pickRoadTool(kind: 'road' | 'rail', level: number) {
  const b = store.ui.build;
  if (!b) return;
  const cur = store.ui.roads.build;
  structures?.setGhost(null);
  if (cur && cur.kind === kind && cur.level === level) { setRoadBuild(null); return; }
  store.set({ build: { ...b, item: null }, hoverPreview: null, roads: { ...store.ui.roads, build: { kind, level }, mode: 'draw', curve: true, from: 0, to: 0, quote: null, draw: null } });
  syncPlan();
  syncMap();
}

/** Run the world on to the first day of next month (stopping early if a decision needs us). */
let skipping = false;
export async function skipMonth() {
  if (skipping || !store.v || store.v.over || store.ui.screen !== 'game') return;
  if (blockingDecisions().length) { store.toast('A decision awaits before time can move on.', 'bad'); return; }
  skipping = true;
  store.set({ clock: { speed: 0, last: store.ui.clock.last || store.ui.clock.speed || 2 }, processing: true });
  try {
    const u = await call<Update>('tick', { days: 31 });
    applyUpdate(u, 600);
    if (u.full) saveGame(true);
  } catch (e: any) {
    store.toast(`The clock stopped: ${e?.message ?? e}`, 'bad');
  } finally {
    skipping = false;
    store.set({ processing: false });
  }
}

export function openBattle(b: BattleView) {
  store.set({ battle: b, panel: 'battle' });
}

export function setMapMode(m: MapMode) {
  store.set({ mapMode: m });
  renderer?.setPhysical(m === 'terrain');
  renderer?.setDataFill(m === 'supply');
  syncMap();
  if (m === 'supply') refreshSupply();
}

/** Run an order through the engine; show its message and redraw. */
export async function act(method: string, args: object = {}, okMsg?: string) {
  const res = await tryCall<any>(method, args);
  const view: Update | undefined = res.data && typeof res.data === 'object' && 'prov' in res.data ? res.data : res.data?.view;
  applyUpdate(view);
  if (!res.ok) store.toast(res.error ?? 'That cannot be done.', 'bad');
  else if (res.data?.msg) store.toast(res.data.msg, res.data.ok === false ? 'bad' : 'good');
  else if (okMsg) store.toast(okMsg, 'good');
  store.bump();
  return res.ok && res.data?.ok !== false;
}

// ---- roads and railways --------------------------------------------------------------------------------

export function toggleRoads(on = !store.ui.roads.on) {
  store.set({ roads: { ...store.ui.roads, on, build: on ? store.ui.roads.build : null, from: 0, to: 0, quote: null, draw: null }, panel: on ? 'roads' : store.ui.panel === 'roads' ? null : store.ui.panel });
  syncRoads(true);
  syncPlan();
  syncMap();
}

export function setRoadView(view: RoadView) {
  store.set({ roads: { ...store.ui.roads, view } });
  syncRoads(true);
}

export function setRoadBuild(build: { kind: 'road' | 'rail'; level: number } | null) {
  store.set({ roads: { ...store.ui.roads, build, from: 0, to: 0, quote: null, draw: null } });
  syncPlan();
  syncMap();
}

export function setRoadMode(mode: 'route' | 'draw') {
  store.set({ roads: { ...store.ui.roads, mode, from: 0, to: 0, quote: null, draw: null } });
  syncPlan();
  syncMap();
}

export function setRoadCurve(curve: boolean) {
  store.set({ roads: { ...store.ui.roads, curve } });
  syncPlan();
}

/** Cost and time of the route being planned (route mode: from one province to another). */
async function refreshRoadQuote() {
  const r = store.ui.roads;
  if (!r.build || !r.from || !r.to) return;
  const q = await call<RouteQuote>('roadQuote', { from: r.from, to: r.to, level: r.build.level, rail: r.build.kind === 'rail' });
  store.set({ roads: { ...store.ui.roads, quote: q } });
  syncPlan();
  syncMap();
}

export async function buildRoad() {
  const r = store.ui.roads;
  if (!r.build) return;
  const what = r.build.kind === 'rail' ? (r.build.level === 2 ? 'double-track railway' : 'railway') : store.cat!.roadNames[r.build.level].toLowerCase();
  if (r.mode === 'draw') {
    const plan = drawPlan();
    if (!plan) return;
    if (await act('roadPath', { provs: plan.provs, level: r.build.level, rail: r.build.kind === 'rail', shapes: plan.shapes }, `Construction of the ${what} has begun.`)) {
      store.set({ roads: { ...store.ui.roads, draw: null, quote: null } });
      syncRoads(true);
      syncPlan();
    }
    return;
  }
  if (!r.from || !r.to) return;
  if (await act('road', { from: r.from, to: r.to, level: r.build.level, rail: r.build.kind === 'rail' }, `Construction of a ${what} to ${provName(r.to)} has begun.`)) {
    store.set({ roads: { ...store.ui.roads, from: r.to, to: 0, quote: null } });
    syncRoads(true);
    syncPlan();
  }
}

function roadClick(id: number, px: number, py: number) {
  const r = store.ui.roads;
  if (!r.build) return false;
  if (r.mode === 'draw') {
    drawClick(px, py);
    return true;
  }
  if (!id) return true;
  if (!r.from) store.set({ roads: { ...r, from: id, to: 0, quote: null } });
  else if (id !== r.from) {
    store.set({ roads: { ...r, to: id, quote: null } });
    refreshRoadQuote();
  }
  syncPlan();
  syncMap();
  return true;
}

// ---- free drawing with curves --------------------------------------------------------------------------------

/**
 * Where a point of the line really goes: onto a town if one is close by; otherwise drawn gently towards easier ground
 * — along the valley rather than up the slope, off the water — without leaving the cursor's neighbourhood.
 */
function snap(px: number, py: number): [number, number] {
  const id = store.map!.ids[Math.floor(py) * MAP_W + Math.floor(((px % MAP_W) + MAP_W) % MAP_W)];
  if (id) {
    const [sx, sy] = seat(id);
    if (Math.hypot(sx - px, sy - py) < 9) return [sx, sy];
  }
  const d = store.ui.roads.draw;
  const from = d?.pts.length ? d.pts[d.pts.length - 1] : null;
  if (!from) return [px, py];
  const cost = (x: number, y: number) => {
    const len = Math.hypot(x - from[0], y - from[1]) || 1;
    // the grade from the last point (metres per map pixel), water heavily, and the pull back to the cursor
    const grade = Math.abs(elevation(x, y) - elevation(from[0], from[1])) / len;
    const wet = coastDistance(x, y) < 0.3 ? 400 : 0;
    return grade + wet + Math.hypot(x - px, y - py) * 6;
  };
  let best: [number, number] = [px, py], bc = cost(px, py);
  const R = 3.2;
  for (const r of [R / 2, R]) {
    for (let k = 0; k < 12; k++) {
      const a = (k / 12) * Math.PI * 2, x = px + Math.cos(a) * r, y = py + Math.sin(a) * r;
      const c = cost(x, y);
      if (c < bc) { bc = c; best = [x, y]; }
    }
  }
  // (only part of the way: a pull, not a lock)
  return [px + (best[0] - px) * 0.55, py + (best[1] - py) * 0.55];
}

/** Press-and-drag in the drawing: a straight stretch from the last point (or from where the drag began). */
let straightDrag = false;

function dragStraight(startPx: number, startPy: number, px: number, py: number) {
  const r = store.ui.roads;
  if (!straightDrag) {
    straightDrag = true;
    if (!r.draw?.pts.length) store.set({ roads: { ...r, draw: { pts: [snap(startPx, startPy)], cursor: null }, quote: null } });
  }
  const d = store.ui.roads.draw!;
  d.cursor = snap(px, py);
  syncPlan();
}

function endStraight() {
  if (!straightDrag) return false;
  straightDrag = false;
  const r = store.ui.roads;
  const d = r.draw;
  if (d?.cursor && d.pts.length) {
    const seg = segmentTo(d.pts, d.cursor, false);
    store.set({ roads: { ...r, draw: { pts: [...d.pts, ...seg.slice(1)], cursor: d.cursor }, quote: null } });
    refreshDrawQuote();
  }
  syncPlan();
  return true;
}

function drawClick(px: number, py: number) {
  const r = store.ui.roads;
  const [x, y] = snap(px, py);
  const d = r.draw ?? { pts: [], cursor: null };
  if (!d.pts.length) {
    store.set({ roads: { ...r, draw: { pts: [[x, y]], cursor: [x, y] }, quote: null } });
  } else {
    // commit the segment to the cursor (the curve bends from the last direction towards the mouse)
    const seg = segmentTo(d.pts, [x, y], r.curve);
    store.set({ roads: { ...r, draw: { pts: [...d.pts, ...seg.slice(1)], cursor: [x, y] }, quote: null } });
  }
  syncPlan();
  refreshDrawQuote();
}

/** The next segment from the last point of the drawing to `to`: straight, or a curve continuing the last heading. */
function segmentTo(pts: [number, number][], to: [number, number], curve: boolean): [number, number][] {
  const a = pts[pts.length - 1];
  let bx = to[0];
  if (bx - a[0] > MAP_W / 2) bx -= MAP_W;
  else if (a[0] - bx > MAP_W / 2) bx += MAP_W;
  const b: [number, number] = [bx, to[1]];
  const len = Math.hypot(b[0] - a[0], b[1] - a[1]);
  if (!curve || pts.length < 2 || len < 2) return [a, b];
  const p = pts[pts.length - 2];
  const hl = Math.hypot(a[0] - p[0], a[1] - p[1]) || 1;
  const c: [number, number] = [a[0] + ((a[0] - p[0]) / hl) * len * 0.5, a[1] + ((a[1] - p[1]) / hl) * len * 0.5];
  const out: [number, number][] = [];
  const n = Math.max(4, Math.ceil(len / 3));
  for (let i = 0; i <= n; i++) {
    const t = i / n;
    out.push([(1 - t) * (1 - t) * a[0] + 2 * (1 - t) * t * c[0] + t * t * b[0], (1 - t) * (1 - t) * a[1] + 2 * (1 - t) * t * c[1] + t * t * b[1]]);
  }
  return out;
}

function drawCursor(px: number, py: number) {
  const r = store.ui.roads;
  if (!r.draw || !r.draw.pts.length) return;
  r.draw.cursor = snap(px, py);
  syncPlan();
}

/** The drawn line as provinces crossed in order, with the shape of each link (town to town along the drawing). */
function drawPlan(): { provs: number[]; shapes: number[][] } | null {
  const d = store.ui.roads.draw;
  const map = store.map!;
  if (!d || d.pts.length < 2) return null;
  // sample the drawing densely and read the province under each point
  const samples: { x: number; y: number; id: number }[] = [];
  for (let i = 0; i + 1 < d.pts.length; i++) {
    const [x0, y0] = d.pts[i], [x1, y1] = d.pts[i + 1];
    const n = Math.max(1, Math.ceil(Math.hypot(x1 - x0, y1 - y0)));
    for (let k = 0; k < n; k++) {
      const x = x0 + ((x1 - x0) * k) / n, y = y0 + ((y1 - y0) * k) / n;
      samples.push({ x, y, id: map.ids[Math.floor(y) * MAP_W + Math.floor(((x % MAP_W) + MAP_W) % MAP_W)] });
    }
  }
  const last = d.pts[d.pts.length - 1];
  samples.push({ x: last[0], y: last[1], id: map.ids[Math.floor(last[1]) * MAP_W + Math.floor(((last[0] % MAP_W) + MAP_W) % MAP_W)] });
  const provs: number[] = [];
  for (const s of samples) if (s.id && provs[provs.length - 1] !== s.id) provs.push(s.id);
  if (provs.length < 2) return null;
  // each link runs from one town to the next through the part of the drawing between them
  const shapes: number[][] = [];
  const nearest = (id: number, from: number) => {
    const [sx, sy] = seat(id);
    let best = from, bd = Infinity;
    for (let i = from; i < samples.length; i++) {
      const dd = Math.hypot(samples[i].x - sx, samples[i].y - sy);
      if (dd < bd) { bd = dd; best = i; }
    }
    return best;
  };
  let cursor = 0;
  for (let k = 0; k + 1 < provs.length; k++) {
    const i0 = nearest(provs[k], cursor), i1 = nearest(provs[k + 1], i0);
    const pts: number[] = [...seat(provs[k])];
    for (let i = i0 + 1; i < i1; i += 2) pts.push(samples[i].x, samples[i].y);
    pts.push(...seat(provs[k + 1]));
    shapes.push(pts.map((v) => Math.round(v * 10) / 10));
    cursor = i0;
  }
  return { provs, shapes };
}

async function refreshDrawQuote() {
  const r = store.ui.roads;
  const plan = drawPlan();
  if (!r.build || !plan) return;
  const q = await call<RouteQuote>('roadPathQuote', { provs: plan.provs, level: r.build.level, rail: r.build.kind === 'rail', shapes: plan.shapes });
  store.set({ roads: { ...store.ui.roads, quote: q } });
}

export function undoDrawPoint() {
  const r = store.ui.roads;
  if (!r.draw) return;
  const pts = r.draw.pts.slice(0, Math.max(0, r.draw.pts.length - 6));
  store.set({ roads: { ...r, draw: pts.length ? { pts, cursor: r.draw.cursor } : null, quote: null } });
  syncPlan();
  refreshDrawQuote();
}

export function clearDraw() {
  store.set({ roads: { ...store.ui.roads, draw: null, quote: null, from: 0, to: 0 } });
  syncPlan();
  syncMap();
}

// ---- the hour and the season -------------------------------------------------------------------------------------

let dayKey = '';
/** How far through the day the clock is (0 midnight … 1), at 120°E. */
let dayPhase = 0.4;

/**
 * Day and night sweep over the map with the game clock, as in Hearts of Iron: the hours run through each day while time
 * runs (frozen while paused). At the faster speeds, when a day flashes past in a fraction of a second, the night is
 * drawn fainter and then not at all, so the map does not strobe.
 */
function clockOfDay(dt: number) {
  if (!renderer) return;
  const d = store.v?.date;
  const key = d ? `${d.y}-${d.m}-${d.d ?? 1}` : '';
  const sp = store.ui.screen === 'game' ? store.ui.clock.speed : 0;
  if (key !== dayKey) {
    if (dayKey && dayPhase > 0.5) dayPhase = 0;
    dayKey = key;
  } else if (sp > 0) dayPhase = Math.min(0.999, dayPhase + (dt * 1000) / SPEEDS[sp]);
  renderer.hour = dayPhase * 24;
  const len = sp > 0 ? SPEEDS[sp] : SPEEDS[1];
  renderer.nightK = store.ui.screen === 'game' ? 0.9 * THREE.MathUtils.smoothstep(len, 250, 1200) : 0;
  // midwinter in mid-January, high summer in mid-July
  const month = d ? d.m - 1 + ((d.d ?? 15) - 1) / 30 : 0;
  renderer.winter = Math.max(0, Math.cos(((month - 0.5) / 12) * Math.PI * 2));
}

// ---- network drawing ------------------------------------------------------------------------------------------

/** Rebuild the network layer: road classes and railways, or in the traffic views the flows they carry. */
export async function syncRoads(force = false) {
  if (!renderer || !store.v || !store.map) return;
  const view = store.ui.roads.view;
  const key = `${store.v.turn}|${view}|${store.ui.roads.on}|${store.v.me?.roadProjects.length ?? 0}`;
  if (!force && key === roadKey) return;
  roadKey = key;
  roadLinks = await call<RoadLink[]>('roads');
  setCustomShapes(roadLinks);
  const me = store.v.player;
  const owner = (id: number) => store.v?.prov[id]?.[0];
  const lines: LineSpec[] = [];
  const flowIdx = store.ui.roads.on ? (view === 'people' ? 5 : view === 'trade' ? 6 : view === 'wealth' ? 7 : view === 'military' ? 8 : -1) : -1;
  let maxFlow = 1;
  const flowOf = (l: RoadLink) => (flowIdx > 0 ? (((l as unknown as number[])[flowIdx] as number) ?? 0) : 0);
  if (flowIdx > 0) for (const l of roadLinks) maxFlow = Math.max(maxFlow, flowOf(l));
  const colour = (c: [number, number, number], a = 1): [number, number, number, number] => [c[0], c[1], c[2], a];
  for (const l of roadLinks) {
    const [a, b, road, rail, ferry] = l;
    if (!road && !rail) continue;
    const pts = route(a, b).pts;
    const own = !!me && (owner(a) === me || owner(b) === me) ? 10 : 0;
    if (flowIdx > 0) {
      const f = flowOf(l) / maxFlow;
      const t = f > 0 ? Math.min(1, Math.log10(1 + f * 999) / 3) : 0;
      if (t < 0.02) continue;
      const col: [number, number, number] = view === 'military' ? [0.95, 0.3, 0.2] : view === 'wealth' ? [1, 0.82, 0.3] : view === 'trade' ? [0.4, 0.9, 0.5] : [0.45, 0.72, 1];
      lines.push({ pts, width: 2 + 9 * t, kind: K.flow + own, color: colour(col, 0.55 + 0.45 * t) });
      continue;
    }
    if (ferry) {
      lines.push({ pts, width: NET_WIDTH[K.ferry], kind: K.ferry + own, color: colour(NET_COLORS.ferry, 0.8) });
      continue;
    }
    if (rail) lines.push({ pts, width: NET_WIDTH[rail === 2 ? K.rail2 : K.rail], kind: (rail === 2 ? K.rail2 : K.rail) + own, color: colour(rail === 2 ? NET_COLORS.rail2 : NET_COLORS.rail) });
    else if (road) {
      const k = road === 3 ? K.highway : road === 2 ? K.road : K.track;
      lines.push({ pts, width: NET_WIDTH[k], kind: k + own, color: colour(road === 3 ? NET_COLORS.highway : road === 2 ? NET_COLORS.road : NET_COLORS.track) });
    }
  }
  // works in progress: hatched in the colour of what they will become
  for (const p of store.v.me?.roadProjects ?? []) {
    const c = p.rail ? (p.level >= 2 ? NET_COLORS.rail2 : NET_COLORS.rail) : p.level >= 3 ? NET_COLORS.highway : p.level >= 2 ? NET_COLORS.road : NET_COLORS.track;
    lines.push({ pts: route(p.a, p.b).pts, width: NET_WIDTH[K.building], kind: K.building + 10, color: colour(c, 0.9) });
  }
  if (network) {
    renderer.scene.remove(network);
    (network.children[0] as THREE.Mesh).geometry.dispose();
  }
  network = networkLayer(lines, netMat, 4);
  renderer.scene.add(network);
  renderer.showOnMinimap(network);
  bridges?.update(roadLinks, (a, b) => route(a, b).pts);
  renderer.invalidate();
}

/** The route being planned in the roads tool (and the drawing in progress). */
function syncPlan() {
  if (!renderer) return;
  const r = store.ui.roads;
  const lines: LineSpec[] = [];
  const white: [number, number, number, number] = [1, 1, 1, 1];
  if (r.build && r.mode === 'route' && r.from) {
    const path = r.quote?.path;
    if (path?.length) {
      let cur = r.from;
      for (const nx of path) {
        lines.push({ pts: route(cur, nx).pts, width: NET_WIDTH[K.plan], kind: K.plan, color: r.quote?.error ? [1, 0.35, 0.3, 1] : white });
        cur = nx;
      }
    }
  }
  if (r.build && r.mode === 'draw' && r.draw?.pts.length) {
    const pts = r.draw.pts.flat();
    if (pts.length >= 4) lines.push({ pts, width: NET_WIDTH[K.plan], kind: K.plan, color: white });
    if (r.draw.cursor) {
      const seg = segmentTo(r.draw.pts, r.draw.cursor, r.curve && !straightDrag).flat();
      if (seg.length >= 4) lines.push({ pts: seg, width: NET_WIDTH[K.plan] * 0.8, kind: K.plan, color: [1, 0.9, 0.5, 0.8] });
    }
  }
  if (overlayNet) {
    renderer.scene.remove(overlayNet);
    (overlayNet.children[0] as THREE.Mesh).geometry.dispose();
    overlayNet = null;
  }
  if (lines.length) {
    overlayNet = networkLayer(lines, netMat, 5);
    renderer.scene.add(overlayNet);
  }
  renderer.invalidate();
}

/** Our armies' marching orders: dashes along the roads still to travel (bold for the selection). */
function syncOrders() {
  if (!renderer || !store.v) return;
  const v = store.v;
  const sel = new Set(store.ui.selectedUnits);
  const lines: LineSpec[] = [];
  const seen = new Set<string>();
  for (const u of v.units) {
    if (u.owner !== v.player || u.transit) continue;
    // the cross-country leg: from the town at the end of the road (or from where it stands) to the point it was sent
    if (u.gp > 0 && u.gx >= 0) {
      const [sx, sy] = u.path?.length ? seat(u.gp) : u.sx >= 0 ? [u.sx, u.sy] : seat(u.prov);
      const fkey = `F${u.gp}|${sx},${sy}|${u.gx},${u.gy}`;
      if (!seen.has(fkey) || sel.has(u.id)) {
        seen.add(fkey);
        lines.push({ pts: [sx, sy, u.gx, u.gy], width: sel.has(u.id) ? 3.6 : 2.2, kind: K.order, color: sel.has(u.id) ? [1, 0.9, 0.5, 1] : [0.95, 0.9, 0.7, 0.7] });
      }
    }
    if (!u.path?.length) continue;
    const key = `${u.prov}|${u.path.join(',')}`;
    if (seen.has(key) && !sel.has(u.id)) continue;
    seen.add(key);
    const selected = sel.has(u.id);
    const col: [number, number, number, number] = u.battle ? [1, 0.35, 0.25, 1] : selected ? [0.6, 1, 0.45, 1] : [0.85, 0.95, 0.8, 0.7];
    let cur = u.prov;
    u.path.forEach((nx, i) => {
      const r = route(cur, nx);
      lines.push({ pts: i === 0 ? slice(r, u.prog, 1) : r.pts, width: selected ? 4.5 : 2.6, kind: K.order, color: col });
      cur = nx;
    });
  }
  // courses at sea: our convoys (the troops' voyage still ahead) and our fleets under way, in naval blue
  const seen2 = new Set<string>();
  for (const u of v.units) {
    const t = u.transit;
    if (u.owner !== v.player || !t?.route || t.route.length < 4) continue;
    const key = t.route.join(',');
    if (seen2.has(key) && !sel.has(u.id)) continue;
    seen2.add(key);
    const r = routeFromPts(t.route);
    const f0 = t.km > 0 ? Math.min(1, t.done / t.km) : 0;
    if (f0 >= 0.999) continue;
    lines.push({ pts: slice(r, f0, 1), width: sel.has(u.id) ? 4.5 : 3, kind: K.order, color: t.assault ? [1, 0.4, 0.3, 1] : [0.55, 0.82, 1, 0.95] });
  }
  for (const f of v.fleets ?? []) {
    if (f.owner !== v.player || !f.route || f.route.length < 4 || f.done >= f.km) continue;
    const r = routeFromPts(f.route);
    lines.push({ pts: slice(r, f.km > 0 ? f.done / f.km : 0, 1), width: store.ui.selectedFleet === f.id ? 4 : 2.4, kind: K.order, color: [0.75, 0.9, 1, 0.75] });
  }
  if (ordersNet) {
    renderer.scene.remove(ordersNet);
    (ordersNet.children[0] as THREE.Mesh).geometry.dispose();
    ordersNet = null;
  }
  if (lines.length) {
    ordersNet = networkLayer(lines, netMat, 6);
    renderer.scene.add(ordersNet);
  }
}

// ---- rendering sync ------------------------------------------------------------------------------

export function syncAll(force = false) {
  syncMap();
  syncUnits();
  syncRoads(force);
  syncOrders();
  const v = store.v;
  if (!v) return;
  const inGame = store.ui.screen === 'game';
  fleets?.sync(inGame ? v : { ...v, fleets: [] }, 0);
  air?.sync(inGame ? v : { ...v, wings: [] });
  if (v.wx) { renderer?.terrain.setWeather(v.wx); weather?.setWeather(v.wx); }
  weather?.setDisasters(v.fx, v.day);
  towns?.update(v, force);
  structures?.sync(v);
  labels?.update(v, force);
  if (store.cat) names?.update(v, store.cat);
}

export function syncMap() {
  const v = store.v, cat = store.cat;
  if (!v || !cat || !renderer) return;
  const A = renderer.terrain.provAData, B = renderer.terrain.provBData;
  const mode = store.ui.mapMode;
  const player = v.player;
  const inGame = store.ui.screen === 'game';
  const r = inGame ? reach : null;
  const move = new Set((r?.move ?? []).filter((m) => m[4]).map((m) => m[0]));
  const far = new Set((r?.move ?? []).filter((m) => m[2] && !m[4]).map((m) => m[0]));
  const attack = new Set(r?.attack ?? []);
  const route_ = new Set<number>(store.ui.roads.quote?.path ?? []);
  if (store.ui.roads.from) route_.add(store.ui.roads.from);
  const allies = inGame && player ? warAllies(player) : new Set<Tag>();
  const visible = inGame && v.visible ? new Set(v.visible) : null;
  const intel = v.intel && v.intel.length === v.prov.length ? v.intel : null;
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
      case 'supply': {
        // our supply: red where none reaches, through amber, to green where it is full; others' land greyed
        const ch = supplyLevels.charCodeAt(id) - 48;
        if (ch >= 0 && ch <= 9) {
          const t = ch / 9;
          c = t < 0.5 ? [196, Math.round(52 + 2 * t * 128), 40] : [Math.round(196 - (t - 0.5) * 2 * 120), Math.round(180 - (t - 0.5) * 2 * 20), Math.round(40 + (t - 0.5) * 2 * 30)];
        } else {
          const oc = col(owner);
          const g = Math.round((oc[0] + oc[1] + oc[2]) / 3 * 0.45 + 70);
          c = [g, g, g];
        }
        break;
      }
      default:
        c = col(owner);
    }
    A[i] = c[0];
    A[i + 1] = c[1];
    A[i + 2] = c[2];
    let flags = 0;
    if (controller !== owner && (mode === 'political' || mode === 'diplomatic' || mode === 'supply')) flags |= FLAG_STRIPES;
    if (move.has(id) || route_.has(id)) flags |= FLAG_MOVE;
    else if (far.has(id)) flags |= FLAG_FAR;
    if (attack.has(id)) flags |= FLAG_ATTACK;
    // the intelligence picture: confirmed (clear), estimated (light fog), outdated (faded), unknown (dark)
    if (inGame && intel) {
      const lv = intel.charCodeAt(id) - 48;
      if (lv === 0) flags |= FLAG_UNKNOWN;
      else if (lv === 1) flags |= FLAG_OUTDATED;
      else if (lv === 2) flags |= FLAG_FOG;
    } else if (visible && !visible.has(id)) flags |= FLAG_FOG;
    // (only occupied ground is striped, in the occupier's colour, as in HOI4: a subject's own land is plain)
    A[i + 3] = flags;
    const cc = col(controller);
    B[i] = cc[0];
    B[i + 1] = cc[1];
    B[i + 2] = cc[2];
    let oi = ownerIdx.get(owner);
    if (oi == null) ownerIdx.set(owner, (oi = nextIdx++ % 255 || 1));
    B[i + 3] = oi;
  }
  // battle plans: in the drawing mode the enemy border a front can run along, the front drawn and the objective; else
  // the front and objective of the plan open in the plan panel
  const pd = inGame ? store.ui.planDraft : null;
  const open = inGame && !pd && store.ui.planOpen ? v.plans?.find((x) => x.id === store.ui.planOpen) : undefined;
  const pFront = pd ? draftFront(pd) : open?.front ?? [];
  const pObj = pd ? pd.objectives : open?.objective ? [open.objective, ...(open.next ?? [])] : [];
  const pBorder = !pd || pd.mode === 'fallback' || pd.enemy ? [] : pd.landing ? [...pd.coasts, ...pd.candidates] : pd.candidates;
  renderer.terrain.setOverlay(pd ? [] : r?.zoc ?? [], pd ? [] : r?.support ?? [], pBorder, pFront, pObj, pd ? [] : open?.danger ?? [], pd ? pd.fallback : open?.fallback ?? []);
  renderer.terrain.upload();
  renderer.terrain.updateBorderField();
  renderer.setSelected(store.ui.selectedProv);
}

export function syncUnits(ms = 350) {
  const v = store.v;
  if (!v || !units) return;
  const list = store.ui.screen === 'game' ? v.units : [];
  units.sync(v, list, new Set(store.ui.selectedUnits), ms);
  units.setBattles(store.ui.screen === 'game' ? v.battlesNow ?? [] : []);
  syncOrders();
  syncPlans();
}

// ---- battle plans ------------------------------------------------------------------------------------------------

/** Line colours of a plan by its state (and the draft being drawn). */
const PLAN_COL: Record<string, [number, number, number, number]> = {
  Preparing: [1, 0.68, 0.08, 1], Executing: [0.93, 0.16, 0.1, 1], Paused: [0.4, 0.58, 0.95, 1], Completed: [0.28, 0.78, 0.28, 1],
  FallingBack: [0.66, 0.7, 0.78, 1], Draft: [1, 0.5, 0.08, 1],
};
/** The fallback line (pale blue), the landing's crossing (sea blue), the later legs of a chain (the plan's colour, fainter). */
const FALLBACK_COL: [number, number, number, number] = [0.8, 0.9, 1, 0.95];
const SEA_COL: [number, number, number, number] = [0.5, 0.78, 1, 0.95];
const faint = (c: [number, number, number, number]): [number, number, number, number] => [c[0], c[1], c[2], 0.62];
/** Plan lines are drawn as our own (full strength from afar too). */
const PLAN_KIND = K.flow + 10;
let borderIdx: Map<string, ArrayLike<number>[]> | null = null;

function bordersBetween(a: number, b: number): ArrayLike<number>[] {
  if (!borderIdx) {
    borderIdx = new Map();
    for (const bd of store.map?.borders ?? []) {
      const k = bd.a < bd.b ? `${bd.a},${bd.b}` : `${bd.b},${bd.a}`;
      const l = borderIdx.get(k);
      if (l) l.push(bd.pts);
      else borderIdx.set(k, [bd.pts]);
    }
  }
  return borderIdx.get(a < b ? `${a},${b}` : `${b},${a}`) ?? [];
}

/** Held by us or by those fighting beside us (where the front line runs from). */
function ourSide(id: number) {
  const v = store.v;
  const c = v?.prov[id]?.[1];
  if (!v?.player || !c) return false;
  return c === v.player || warAllies(v.player).has(c) || sameFaction(v.player, c);
}

/** The front line: the border between each enemy province of the front and the land of ours beside it. */
function frontLines(front: number[], col: [number, number, number, number], width: number, out: LineSpec[]) {
  const map = store.map;
  if (!map) return;
  for (const f of front)
    for (const n of map.provinces[f]?.neighbors ?? [])
      if (ourSide(n)) for (const pts of bordersBetween(f, n)) out.push({ pts, width, kind: PLAN_KIND, color: col });
}

/** The fallback line: the borders of its provinces that face the front (the side the enemy would come from). */
function fallbackLines(line: number[], front: number[], col: [number, number, number, number], width: number, out: LineSpec[]) {
  const map = store.map;
  if (!map || !line.length) return;
  const on = new Set(line);
  const fs = front.map(seat);
  const toFront = (id: number) => {
    if (!fs.length) return 0;
    const [x, y] = seat(id);
    return Math.min(...fs.map(([fx, fy]) => Math.hypot(fx - x, fy - y)));
  };
  for (const f of line) {
    const df = toFront(f);
    for (const n of map.provinces[f]?.neighbors ?? [])
      if (!on.has(n) && (!fs.length || toFront(n) <= df + 1)) for (const pts of bordersBetween(f, n)) out.push({ pts, width, kind: PLAN_KIND, color: col });
  }
}

/** An arrowhead at the end of a polyline. */
function arrowHead(pts: number[], col: [number, number, number, number], width: number, out: LineSpec[]) {
  const n = pts.length;
  if (n < 4) return;
  let dx = pts[n - 2] - pts[n - 4], dy = pts[n - 1] - pts[n - 3];
  const l = Math.hypot(dx, dy) || 1;
  dx /= l; dy /= l;
  const L = Math.min(18, l * 0.6), a = 0.5;
  const tip = [pts[n - 2], pts[n - 1]];
  const rot = (s: number) => [tip[0] - L * (dx * Math.cos(a) - s * dy * Math.sin(a)), tip[1] - L * (dy * Math.cos(a) + s * dx * Math.sin(a))];
  out.push({ pts: [...rot(1), tip[0], tip[1], ...rot(-1)], width, kind: PLAN_KIND, color: col });
}

/** The axis of attack: from our side of the line through the provinces to take, ending in an arrowhead at the objective. */
function arrowLines(axis: number[], col: [number, number, number, number], width: number, out: LineSpec[]) {
  const map = store.map;
  if (!map || axis.length < 1) return;
  const first = axis[0];
  const obj = axis[axis.length - 1];
  const [ox, oy] = seat(obj);
  const [fx, fy] = seat(first);
  // the province of ours most squarely behind the first enemy province, looking towards the objective
  let start: [number, number] | null = null, best = -2;
  const dl = Math.hypot(ox - fx, oy - fy) || 1;
  for (const n of map.provinces[first]?.neighbors ?? []) {
    if (!ourSide(n)) continue;
    const [nx, ny] = seat(n);
    const l = Math.hypot(fx - nx, fy - ny) || 1;
    const dot = axis.length > 1 ? ((fx - nx) * (ox - fx) + (fy - ny) * (oy - fy)) / (l * dl) : 0;
    if (dot > best) { best = dot; start = [(nx + fx) / 2, (ny + fy) / 2]; }
  }
  const pts: number[] = start ? [...start] : [];
  for (const id of axis) pts.push(...seat(id));
  if (pts.length < 4) return;
  out.push({ pts, width, kind: PLAN_KIND, color: col });
  arrowHead(pts, col, width, out);
}

/** A later leg of a chain of objectives: from one objective to the next. */
function legLines(leg: number[], col: [number, number, number, number], width: number, out: LineSpec[]) {
  const pts: number[] = [];
  for (const id of leg) pts.push(...seat(id));
  if (pts.length < 4) return;
  out.push({ pts, width, kind: PLAN_KIND, color: col });
  arrowHead(pts, col, width, out);
}

/** A landing: the crossing from the harbour of ours to the enemy shore. */
function seaArrow(port: number, shore: number, col: [number, number, number, number], width: number, out: LineSpec[]) {
  if (!port || !shore) return;
  const pts = [...seat(port), ...seat(shore)];
  out.push({ pts, width, kind: PLAN_KIND, color: col });
  arrowHead(pts, col, width, out);
}

/** Our battle plans on the map: fronts, arrows (chained), fallback lines, landings (and the draft). */
export function syncPlans() {
  if (!renderer || !store.v) return;
  const v = store.v;
  const lines: LineSpec[] = [];
  const inGame = store.ui.screen === 'game';
  const pd = store.ui.planDraft;
  if (inGame) {
    for (const p of v.plans ?? []) {
      if (pd && pd.edit === p.id) continue;
      const open = store.ui.planOpen === p.id;
      const col = PLAN_COL[p.status] ?? PLAN_COL.Preparing;
      const w = open ? 1 : 0.72;
      frontLines(p.front, col, 9 * w, lines);
      if (p.status !== 'Completed' && p.status !== 'FallingBack') {
        arrowLines(p.axis, col, 11 * w, lines);
        for (const leg of p.legs ?? []) legLines(leg, faint(col), 8 * w, lines);
        if (p.landing && p.port && !p.taken && p.front.length) seaArrow(p.port, p.front[0], SEA_COL, 8 * w, lines);
      }
      if (p.fallback?.length && (open || p.status === 'FallingBack')) fallbackLines(p.fallback, p.front, FALLBACK_COL, 7 * w, lines);
    }
    if (pd) {
      const shown = draftFront(pd);
      frontLines(shown, PLAN_COL.Draft, 9, lines);
      if (!pd.error) {
        arrowLines(pd.axis, PLAN_COL.Draft, 11, lines);
        for (const leg of pd.legs) legLines(leg, faint(PLAN_COL.Draft), 8, lines);
        if (pd.landing && pd.port && shown.length) seaArrow(pd.port, shown[0], SEA_COL, 8, lines);
      }
      if (pd.fallback.length) fallbackLines(pd.fallback, shown, FALLBACK_COL, 8, lines);
    }
  }
  if (plansNet) {
    renderer.scene.remove(plansNet);
    (plansNet.children[0] as THREE.Mesh).geometry.dispose();
    plansNet = null;
  }
  if (lines.length) {
    plansNet = networkLayer(lines, netMat, 7);
    renderer.scene.add(plansNet);
  }
  renderer.invalidate();
}

/** The draft's front as the engine reads it (the whole border, for a front against a nation), else as drawn. */
function draftFront(d: PlanDraft) {
  return d.enemy && d.shown.length ? d.shown : d.front;
}

/** Battle plan mode: draw a front for the selected divisions (or redraw plan `edit`). */
export async function startPlan(edit = 0) {
  const v = store.v;
  if (!v?.player || store.ui.screen !== 'game') return;
  let units: number[] = [], front: number[] = [], objectives: number[] = [], fallback: number[] = [], enemy: string | null = null, landing = false;
  if (edit) {
    const p = v.plans?.find((x) => x.id === edit);
    if (!p) return;
    enemy = p.enemy ?? null;
    landing = !!p.landing;
    front = enemy ? [] : [...p.front];
    objectives = p.objective ? [p.objective, ...(p.next ?? [])] : [];
    fallback = [...(p.fallback ?? [])];
    units = p.units.map((u) => u.id);
  } else {
    units = selectedUnitObjs().filter((u) => u.owner === v.player && !u.transit).map((u) => u.id);
    if (!units.length) { store.toast('Select the divisions for the plan first (click a corps or an army), then press K.', 'bad'); return; }
  }
  const res = await tryCall<{ provs: number[]; coasts: number[]; enemies: { tag: string; name: string; count: number }[] }>('planCandidates', {});
  const candidates = res.ok ? res.data.provs : [];
  const coasts = res.ok ? res.data.coasts ?? [] : [];
  if (!candidates.length && !coasts.length) { store.toast('No enemy border to draw a front along: no enemy we are at war with holds land next to ours.', 'bad'); return; }
  clearPreview();
  if (store.ui.build) store.set({ build: null });
  const draft: PlanDraft = {
    units, front, enemy, landing, objectives, fallback, mode: 'front', edit, candidates, coasts, enemies: res.ok ? res.data.enemies ?? [] : [],
    axis: [], legs: [], port: 0, shown: [], error: null,
  };
  store.set({ planDraft: draft, menu: null, panel: null });
  syncMap();
  syncPlans();
  if (front.length || enemy) checkDraft();
}

/** What the draft asks of the engine: its shape. */
function draftShape(d: PlanDraft) {
  return { front: d.enemy ? [] : d.front, enemy: d.enemy, landing: d.landing, objectives: d.objectives, fallback: d.fallback };
}

let draftSeq = 0;
/** Ask the engine whether the draft will do (and for the front, axis, legs and harbour to draw). */
async function checkDraft() {
  const d = store.ui.planDraft;
  if (!d) return;
  const seq = ++draftSeq;
  if (!d.front.length && !d.enemy) { store.set({ planDraft: { ...d, error: null, axis: [], legs: [], port: 0, shown: [] } }); syncMap(); syncPlans(); return; }
  const r = await call<{ error: string | null; axis: number[]; front: number[]; port: number; legs: number[][] }>('planCheck', draftShape(d));
  const cur = store.ui.planDraft;
  if (seq !== draftSeq || !cur) return;
  store.set({ planDraft: { ...cur, error: r.error, axis: r.axis ?? [], legs: r.legs ?? [], port: r.port ?? 0, shown: r.front ?? [] } });
  syncMap();
  syncPlans();
}

/** A click in the drawing mode: a province joins the front (or the fallback line), or leaves it. */
export function planToggle(id: number, add?: boolean) {
  const d = store.ui.planDraft;
  if (!d || !id) return;
  if (d.mode === 'fallback') {
    const on = d.fallback.includes(id);
    if (!ourSide(id)) { if (add === undefined) store.toast(`${provName(id)} is not ours: a fallback line runs through our own ground.`, 'bad'); return; }
    if (add === true && on) return;
    store.set({ planDraft: { ...d, fallback: on ? d.fallback.filter((x) => x !== id) : [...d.fallback, id] } });
    syncMap();
    checkDraft();
    return;
  }
  const on = d.front.includes(id);
  const ok = d.landing ? d.coasts.includes(id) || d.candidates.includes(id) : d.candidates.includes(id);
  if (!ok) {
    if (add === undefined) store.toast(ourSide(id) ? `${provName(id)} is our own ground: a front runs along the enemy provinces of the border.` : d.landing ? `${provName(id)} is not enemy coast we could land on.` : `${provName(id)} is not on the border with an enemy we are at war with.`, 'bad');
    return;
  }
  if (add === true && on) return;
  // (a province drawn by hand ends a front along the whole border)
  const base = d.enemy ? [] : d.front;
  const front = on && !d.enemy ? base.filter((x) => x !== id) : [...base, id];
  store.set({ planDraft: { ...d, front, enemy: null } });
  syncMap();
  checkDraft();
}

/** A right-click in the drawing mode: the province to take (again to clear it); with shift, the next objective after the last. */
export function planSetObjective(id: number, chain = false) {
  const d = store.ui.planDraft;
  if (!d || !id) return;
  let objectives: number[];
  if (chain) objectives = d.objectives.includes(id) ? d.objectives.filter((x) => x !== id) : [...d.objectives, id];
  else objectives = d.objectives.length === 1 && d.objectives[0] === id ? [] : [id];
  store.set({ planDraft: { ...d, objectives } });
  syncMap();
  checkDraft();
}

/** The whole border with one nation as the front (again to go back to drawing it). */
export function planSetEnemy(tag: string | null) {
  const d = store.ui.planDraft;
  if (!d) return;
  store.set({ planDraft: { ...d, enemy: d.enemy === tag ? null : tag, landing: false, front: [], mode: 'front' } });
  syncMap();
  syncPlans();
  checkDraft();
}

/** A landing: the front is enemy coast taken from the sea. */
export function planSetLanding(on: boolean) {
  const d = store.ui.planDraft;
  if (!d) return;
  store.set({ planDraft: { ...d, landing: on, enemy: null, front: [], mode: 'front' } });
  syncMap();
  syncPlans();
  checkDraft();
}

/** What a click draws: the front, or the fallback line. */
export function planSetMode(mode: PlanDraft['mode']) {
  const d = store.ui.planDraft;
  if (!d) return;
  store.set({ planDraft: { ...d, mode } });
  syncMap();
}

export async function confirmPlanDraft() {
  const d = store.ui.planDraft;
  if (!d) return;
  if (!d.front.length && !d.enemy) { store.toast(d.landing ? 'Choose the enemy coast to land on.' : 'Draw the front first: click enemy provinces along the border.', 'bad'); return; }
  const shape = draftShape(d);
  const res = d.edit
    ? await tryCall<{ plan: number; view: Update }>('planEdit', { id: d.edit, ...shape })
    : await tryCall<{ plan: number; msg: string; view: Update }>('planCreate', { units: d.units, ...shape });
  if (!res.ok) { store.toast(res.error ?? 'The plan cannot be made', 'bad'); return; }
  applyUpdate(res.data.view);
  store.set({ planDraft: null, planOpen: d.edit || res.data.plan });
  store.toast((res.data as { msg?: string }).msg ?? 'The plan is redrawn.', 'good');
  syncMap();
  syncPlans();
}

export function cancelPlanDraft() {
  store.set({ planDraft: null });
  syncMap();
  syncPlans();
}

export function openPlan(id: number) {
  const p = store.v?.plans?.find((x) => x.id === id);
  store.set({ planOpen: id, panel: null });
  if (p?.front.length) focusProvince(p.front[0]);
  syncMap();
  syncPlans();
}

export function closePlan() {
  store.set({ planOpen: 0 });
  syncMap();
  syncPlans();
}

async function planCall(method: string, args: object, ok?: string) {
  const res = await tryCall<{ msg?: string; view: Update }>(method, args);
  if (!res.ok) { store.toast(res.error ?? 'Not possible', 'bad'); return false; }
  applyUpdate(res.data.view);
  if (res.data.msg || ok) store.toast(res.data.msg ?? ok!, 'info');
  syncMap();
  syncPlans();
  return true;
}

/** Execute, pause, resume, fall back, go back to the front, or cancel a plan. */
export async function planCommand(id: number, cmd: 'execute' | 'resume' | 'pause' | 'fallback' | 'front' | 'cancel') {
  if (await planCall('planCmd', { id, cmd }) && cmd === 'cancel') closePlan();
}

/** Hand divisions under manual orders back to their plan. */
export const planReturn = (units: number[]) => planCall('planReturn', { units });
/** Put divisions into a plan, or take them out of it. */
export const planAssign = (id: number, units: number[]) => planCall('planEdit', { id, add: units }, 'Assigned to the plan.');
export const planRemove = (id: number, units: number[]) => planCall('planEdit', { id, remove: units }, 'Taken out of the plan.');
/** Halt one division of a plan by hand (the plan leaves it alone until it is returned). */
export const planStopUnit = (unit: number) => planCall('orderStop', { units: [unit] });

/** The odds at each plan's spearhead, as a tag on the map (the engine's estimate for the divisions facing it). */
const planTagEls: HTMLElement[] = [];
function placePlanTags() {
  const v = store.v;
  if (!v || !renderer || !overlayEl) return;
  const tags: { prov: number; text: string; cls: string; tip: string }[] = [];
  if (store.ui.screen === 'game' && !store.ui.planDraft)
    for (const p of v.plans ?? []) {
      if (!p.oddsAt || p.status === 'Completed' || p.status === 'FallingBack') continue;
      const name = provName(p.oddsAt);
      if (p.odds > 0) {
        const cls = p.odds >= 1.5 ? 'good' : p.odds >= 0.8 ? 'fair' : 'bad';
        tags.push({ prov: p.oddsAt, text: `${p.odds.toFixed(1)}×`, cls, tip: `${p.name}: the engine rates the attack on ${name} at ${p.odds.toFixed(2)}× the defence (the divisions facing it, with the planning bonus)\nBelow 0.8× the plan calls an attack risky` });
      } else tags.push({ prov: p.oddsAt, text: 'open', cls: 'good', tip: `${p.name}: ${name} is undefended — the divisions facing it walk in` });
    }
  while (planTagEls.length < tags.length) {
    const el = document.createElement('div');
    el.className = 'plan-odds';
    el.addEventListener('pointerdown', (ev) => ev.stopPropagation());
    overlayEl.appendChild(el);
    planTagEls.push(el);
  }
  const camX = renderer.rig.target.x;
  planTagEls.forEach((el, i) => {
    const t = tags[i];
    if (!t) { el.style.display = 'none'; return; }
    const [sx, sy] = seat(t.prov);
    let [wx, wz] = pxToWorld(sx, sy);
    wx = nearestCopy(wx, camX);
    const pr = renderer!.project(new THREE.Vector3(wx, 0.02, wz));
    el.style.display = pr.visible ? '' : 'none';
    el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -150%)`;
    if (el.textContent !== t.text) el.textContent = t.text;
    const cls = `plan-odds ${t.cls}`;
    if (el.className !== cls) el.className = cls;
    el.dataset.tip = t.tip;
  });
}

// ---- the supply map mode -----------------------------------------------------------------------------------------

/** Our supply level per province ('0'–'9', '-' where we have none), from the engine; fetched in the supply map mode. */
let supplyLevels = '';
let supplyDay = -1;
async function refreshSupply() {
  const v = store.v;
  if (!v || store.ui.mapMode !== 'supply') return;
  supplyDay = v.day;
  const r = await tryCall<{ levels: string }>('supplyMap', {});
  if (!r.ok) return;
  supplyLevels = r.data.levels;
  syncMap();
}

export function planOf(unitId: number): PlanView | undefined {
  const v = store.v;
  const u = v?.units.find((x) => x.id === unitId);
  return u?.plan ? v?.plans?.find((p) => p.id === u.plan) : undefined;
}

// ---- input ------------------------------------------------------------------------------------------

function bindInput(canvas: HTMLCanvasElement) {
  let down: { x: number; y: number; button: number; world: THREE.Vector3 | null; moved: boolean; px: number; py: number } | null = null;
  let box: { x: number; y: number; el: HTMLDivElement | null } | null = null;
  // battle plan mode: shift + drag paints the front along the border
  let paint = false;
  const keys = new Set<string>();
  let mouse = { x: -1, y: -1, inside: false, t: 0 };
  window.addEventListener('resize', () => (mouse.inside = false));
  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  canvas.addEventListener('pointerdown', (e) => {
    const hit = renderer!.pick(e.clientX, e.clientY);
    down = { x: e.clientX, y: e.clientY, button: e.button, world: hit?.world ?? null, moved: false, px: hit?.px ?? 0, py: hit?.py ?? 0 };
    // shift + drag on the map: a box to select our formations in it
    box = e.button === 0 && e.shiftKey && store.ui.screen === 'game' && !store.ui.build && !store.ui.roads.build && !store.ui.planDraft ? { x: e.clientX, y: e.clientY, el: null } : null;
    paint = e.button === 0 && e.shiftKey && !!store.ui.planDraft;
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointerenter', () => (mouse.inside = true));
  canvas.addEventListener('pointerleave', () => {
    mouse.inside = false;
    // the pointer went onto a panel or button: the map's hover preview must not linger on top of it
    if (store.ui.hoverPreview || store.ui.hoverProv) {
      renderer!.setHover(0);
      store.ui.hoverProv = 0;
      store.set({ hoverPreview: null });
    }
  });
  canvas.addEventListener('pointermove', (e) => {
    mouse = { x: e.clientX, y: e.clientY, inside: true, t: performance.now() };
    if (down && Math.abs(e.clientX - down.x) + Math.abs(e.clientY - down.y) > 5) down.moved = true;
    if (box && down?.moved) {
      if (!box.el) { box.el = document.createElement('div'); box.el.className = 'select-box'; document.body.appendChild(box.el); }
      const x0 = Math.min(box.x, e.clientX), y0 = Math.min(box.y, e.clientY);
      Object.assign(box.el.style, { left: `${x0}px`, top: `${y0}px`, width: `${Math.abs(e.clientX - box.x)}px`, height: `${Math.abs(e.clientY - box.y)}px` });
      return;
    }
    if (paint && down?.moved) {
      const hit = renderer!.pick(e.clientX, e.clientY);
      if (hit?.prov) planToggle(hit.prov, true);
      return;
    }
    if (down && down.moved && down.button === 0 && down.world && store.ui.roads.build && store.ui.roads.mode === 'draw') {
      // drawing a road: the drag lays a straight stretch instead of moving the map
      const hit = renderer!.pick(e.clientX, e.clientY);
      if (hit) dragStraight(down.px, down.py, hit.px, hit.py);
      return;
    }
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
        renderer!.invalidate();
      }
      return;
    }
    const hit = renderer!.pick(e.clientX, e.clientY);
    if (store.ui.build) buildHover(hit, e.clientX, e.clientY);
    if (hit && store.ui.roads.build && store.ui.roads.mode === 'draw') drawCursor(hit.px, hit.py);
    const id = hit?.prov ?? 0;
    if (store.ui.planDraft && store.ui.screen === 'game') {
      // the drawing mode: say what a click and a right-click here would do
      const d = store.ui.planDraft;
      if (id !== store.ui.hoverProv) { renderer!.setHover(id); store.ui.hoverProv = id; }
      const fb = d.mode === 'fallback';
      const cand = fb ? ourSide(id) : d.landing ? d.coasts.includes(id) || d.candidates.includes(id) : d.candidates.includes(id);
      const on = fb ? d.fallback.includes(id) : d.front.includes(id);
      canvas.style.cursor = cand ? 'pointer' : id ? 'crosshair' : '';
      const click = fb
        ? (cand ? (on ? 'Click: take it off the fallback line' : 'Click: add it to the fallback line') : 'Not ours: a fallback line runs through our own ground')
        : cand ? (on ? 'Click: take it out of the front' : d.landing ? 'Click: land here' : 'Click: add it to the front') : ourSide(id) ? 'Our own ground (the front runs along the enemy side)' : d.landing ? 'Not enemy coast' : 'Not on the border with an enemy';
      const k = d.objectives.indexOf(id);
      const right = k >= 0 ? (d.objectives.length > 1 ? `Objective ${k + 1} of ${d.objectives.length} · shift+right-click: take it out of the chain` : 'Right-click: clear the objective') : 'Right-click: make it the objective · shift+right-click: the next objective after the last';
      const html = !id ? '' : `<b>${provName(id)}</b><br>${click}<br>${right}`;
      store.set({ hoverPreview: html ? { x: e.clientX, y: e.clientY, html } : null });
      return;
    }
    const commanding = store.ui.screen === 'game' && !store.ui.build && !store.ui.roads.build && myCommandable().length > 0;
    if (commanding) {
      // troops selected: say what a right-click here would do (cursor, card, planned route)
      hoverCommand(e, hit);
      if (id !== store.ui.hoverProv) { renderer!.setHover(id); store.ui.hoverProv = id; }
      return;
    }
    canvas.style.cursor = '';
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
    if (paint) { paint = false; if (d?.moved) return; }
    if (endStraight()) return;
    if (box) {
      const b = box;
      box = null;
      b.el?.remove();
      if (d?.moved && units && store.v?.player) {
        const ids = units.stacksInRect(b.x, b.y, e.clientX, e.clientY, store.v.player);
        const keep = e.ctrlKey || e.metaKey ? store.ui.selectedUnits.filter((id) => store.v!.units.find((u) => u.id === id)?.owner === store.v!.player) : [];
        const sel = [...new Set([...keep, ...ids])];
        if (sel.length) { clearSelection(); clearPreview(); store.set({ selectedUnits: sel, armyFocus: { formation: store.v.units.find((u) => u.id === sel[0])?.f ?? 0, division: 0, brigade: -1, battalion: -1 } }); refreshReach(); syncUnits(); store.toast(`${sel.length} division${sel.length === 1 ? '' : 's'} selected.`); }
        return;
      }
    }
    if (!d || d.moved) return;
    const hit = renderer!.pick(e.clientX, e.clientY);
    const id = hit?.prov ?? 0;
    if (store.ui.menu) store.set({ menu: null });
    // battle plan mode: click adds (or takes out) a province of the front, right-click sets the objective
    if (store.ui.planDraft && store.ui.screen === 'game') {
      if (d.button === 0) planToggle(id);
      else if (d.button === 2) planSetObjective(id, e.shiftKey);
      return;
    }
    // build mode with the road tool in hand: the map is the drawing board
    if (store.ui.build && store.ui.roads.build && store.ui.screen === 'game') {
      if (d.button === 0 && hit) roadClick(id, hit.px, hit.py);
      else if (d.button === 2) {
        if (store.ui.roads.draw?.pts.length) clearDraw();
        else setRoadBuild(null);
      }
      return;
    }
    // what was clicked: a town (its buildings), else the land (a province) or the sea
    const town = store.ui.screen === 'game' && !store.ui.roads.build ? towns?.pick(e.clientX, e.clientY, canvas) ?? 0 : 0;
    const sea = !!hit && id === 0 && hit.py > 0 && hit.py < (store.map?.height ?? 0);
    if (store.ui.build && store.ui.screen === 'game') {
      buildClick(d.button, id, hit, e);
      return;
    }
    if (d.button === 0) {
      if (store.ui.screen === 'game' && hit && roadClick(id, hit.px, hit.py)) return;
      // an army's own figures are its click target, as its counter is; otherwise the town, else the land
      const army = store.ui.screen === 'game' && !store.ui.roads.build ? units?.pickModel(e.clientX, e.clientY, canvas) : null;
      if (army) onStackClick(army.units, army.owner, army.prov, e, army.formation);
      else if (town) selectCity(town);
      else if (store.ui.screen === 'game' || store.ui.screen === 'select') selectProvince(id, e.shiftKey);
    } else if (d.button === 2 && store.ui.screen === 'game') {
      if (store.ui.roads.build) {
        if (store.ui.roads.mode === 'draw' && store.ui.roads.draw?.pts.length) refreshDrawQuote();
        else setRoadBuild(null);
      } else if (store.ui.selectedFleet && hit) fleetOrders(store.ui.selectedFleet, e, sea ? 0 : id, hit.px, hit.py);
      else if (store.ui.selectedWing && hit) openMenu(airMenu(sea ? 0 : id, e, hit.px, hit.py));
      else if (myCommandable().length && hit) commandAt(e, hit, id, town, sea);
      else if (store.ui.selectedUnits.length && hit) store.toast('Those troops are not ours to command — select our own formations.', 'bad');
    }
  });
  canvas.addEventListener(
    'wheel',
    (e) => {
      e.preventDefault();
      if (down?.moved) return;
      const rig = renderer!.rig;
      const before = renderer!.pick(e.clientX, e.clientY);
      // quick zoom, following the cursor (gently, so the view never lurches)
      const factor = Math.exp(THREE.MathUtils.clamp(e.deltaY, -240, 240) * 0.003);
      const oldH = rig.goalHeight;
      rig.goalHeight = THREE.MathUtils.clamp(rig.goalHeight * factor, rig.min, rig.max);
      if (before && store.ui.screen !== 'menu' && rig.goalHeight < oldH) {
        const k = (1 - rig.goalHeight / oldH) * 0.7;
        const bx = nearestCopy(before.world.x, rig.goalTarget.x);
        rig.goalTarget.x += (bx - rig.goalTarget.x) * k;
        rig.goalTarget.y += (before.world.z - rig.goalTarget.y) * k;
      }
      rig.clampGoal();
      renderer!.invalidate();
    },
    { passive: false },
  );
  // Space and Enter are the clock's keys in the game: they must not also press the button last clicked (which keeps
  // the focus — "Execute" turned into "Pause", say), except in a dialog, where Enter answers it
  const hotkeyOnButton = (e: KeyboardEvent) => (e.key === ' ' || e.key === 'Enter') && store.ui.screen === 'game'
    && (e.target as HTMLElement)?.tagName === 'BUTTON' && !(e.target as HTMLElement).closest('.modal, .modal-back, .event-back');
  window.addEventListener('keyup', (e) => { if (hotkeyOnButton(e)) e.preventDefault(); }, true);
  window.addEventListener('keydown', (e) => {
    const tag = (e.target as HTMLElement)?.tagName;
    if (tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA') return;
    if (hotkeyOnButton(e)) e.preventDefault();
    keys.add(e.key.toLowerCase());
    if (store.ui.screen !== 'game') return;
    if (e.key === ' ') {
      e.preventDefault();
      togglePause();
    }
    if (e.key === '+' || e.key === '=') setSpeed(Math.max(1, store.ui.clock.speed + 1));
    if (e.key === '-' || e.key === '_') setSpeed(Math.max(1, store.ui.clock.speed - 1));
    if (e.key === 'Escape') {
      // close the innermost thing open: a menu, the road tool, build mode, a report, a register, a window, the selection
      if (store.ui.menu) store.set({ menu: null });
      else if (store.ui.planDraft) cancelPlanDraft();
      else if (store.ui.roads.build) {
        if (store.ui.roads.draw) clearDraw();
        else setRoadBuild(null);
      } else if (store.ui.build) store.set({ build: store.ui.build.item ? { ...store.ui.build, item: null } : null });
      else if (store.ui.openPending != null) store.set({ openPending: null });
      else if (store.ui.profile) store.set({ profile: false });
      else if (store.ui.dock) store.set({ dock: null });
      else if (store.ui.panel) {
        if (store.ui.panel === 'roads') toggleRoads(false);
        else store.set({ panel: null });
      } else if (store.ui.selectedUnits.length) deselectUnits();
      else selectProvince(0);
    }
    if (e.key === 'Enter') {
      if (store.ui.planDraft) confirmPlanDraft();
      else if (store.ui.roads.build && store.ui.roads.quote && !store.ui.roads.quote.error) buildRoad();
      else if (!store.ui.build && !store.ui.roads.build) skipMonth();
    }
    if (e.key === 'Backspace' && store.ui.roads.draw) undoDrawPoint();
    if (e.metaKey || e.ctrlKey || e.altKey) {
      if (e.key.toLowerCase() === 's') { e.preventDefault(); saveGame(); }
      return;
    }
    // 1–5 set the game speed (as in HOI4, and as the clock's tooltips say); Shift+1–7 the map modes
    const modes: MapMode[] = ['political', 'diplomatic', 'industry', 'terrain', 'government', 'resources', 'supply'];
    const n = e.code?.startsWith('Digit') ? parseInt(e.code.slice(5), 10) : parseInt(e.key, 10);
    if (e.shiftKey && n >= 1 && n <= modes.length) { if (store.ui.roads.on) toggleRoads(false); setMapMode(modes[n - 1]); return; }
    if (!e.shiftKey && n >= 1 && n <= 5) { setSpeed(n); return; }
    // the departments (letters, and F1–F6 as in other grand strategy games), the globe's registers, build mode
    // (the keys the department buttons show in their tooltips: letters, and F1–F9 as in other grand strategy games)
    const panelKeys: Record<string, Panel> = {
      c: 'council', r: 'research', l: 'laws', i: 'spies', t: 'economy', p: 'diplomacy',
      F1: 'government', F2: 'council', F3: 'laws', F4: 'research', F5: 'diplomacy', F6: 'spies', F7: 'trade', F8: 'military', F9: 'forces',
    };
    const dockKeys: Record<string, UIState['dock']> = { f: 'factions', g: 'land', n: 'sea', v: 'air', x: 'wars' };
    const k = e.key.length === 1 ? e.key.toLowerCase() : e.key;
    if (store.ui.build) {
      if (k === 'r' || k === 'q' || k === 'e') { buildRot = (buildRot + (k === 'q' ? -45 : 45) + 360) % 360; if (lastHover) buildHover(lastHover.hit, lastHover.x, lastHover.y); return; }
      if (k === 'b') enterBuildMode();
      return;
    }
    if (panelKeys[k] && !store.ui.build) { e.preventDefault(); store.set({ panel: store.ui.panel === panelKeys[k] ? null : panelKeys[k], profile: false }); }
    else if (dockKeys[k] && !store.ui.build) store.set({ dock: store.ui.dock === dockKeys[k] ? null : dockKeys[k] });
    else if (k === 'm') setMapMode(modes[(modes.indexOf(store.ui.mapMode) + 1) % modes.length]);
    else if (k === 'b') enterBuildMode();
    else if (k === 'z' && myCommandable().length) stopSelected();
    else if (k === 'k') {
      // battle plans: a new plan for the selected troops, or the list of plans
      if (store.ui.planDraft) cancelPlanDraft();
      else if (myCommandable().length) startPlan();
      else store.set({ dock: store.ui.dock === 'plans' ? null : 'plans' });
    }
    else if (k === 'o') toggleRoads();
    else if (k === 'h' && store.v?.player) focusProvince(capitalOf(store.v.player), 24);
    else if (k === 'Tab') { e.preventDefault(); store.set({ profile: !store.ui.profile }); }
  });
  window.addEventListener('keyup', (e) => {
    keys.delete(e.key.toLowerCase());
    // shift released: the cursor goes back from "waypoint" to the plain order
    if (e.key === 'Shift' && intent) { intent = null; if (lastPointer) hoverCommand(lastPointer.e, lastPointer.hit); }
  });
  window.addEventListener('blur', () => keys.clear());
  renderer!.onFrame((dt) => {
    const rig = renderer!.rig;
    const sp = rig.height * 1.2 * dt;
    let dx = 0, dz = 0;
    if (keys.has('w') || keys.has('arrowup')) dz -= sp;
    if (keys.has('s') || keys.has('arrowdown')) dz += sp;
    if (keys.has('a') || keys.has('arrowleft')) dx -= sp;
    if (keys.has('d') || keys.has('arrowright')) dx += sp;
    // screen-edge scrolling (only while the pointer is really on the map and has moved lately)
    if (store.ui.screen === 'game' && mouse.inside && !down && document.hasFocus() && performance.now() - mouse.t < 8000) {
      const edge = 5;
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
      renderer!.invalidate();
    }
  });
}

// ---- commanding the selected troops from the map -----------------------------------------------------------------

/** Our own selected divisions that can take orders (at sea too: a convoy can be redirected). */
function myCommandable(): UnitView[] {
  const v = store.v;
  if (!v) return [];
  return selectedUnitObjs().filter((u) => u.owner === v.player);
}

let lastPointer: { e: PointerEvent; hit: ReturnType<MapRenderer['pick']> } | null = null;
let previewSeq = 0;

/**
 * Work out what a right-click would do at the cursor, from what is selected and what is under it: an army (ours: the
 * formation menu; the enemy's: attack it), a town (enter it, or assault it), the sea (embark), or the land (march,
 * attack, land from the ships…). The cursor changes to say so, the card gives the route, the days and anything to know,
 * and the planned route is drawn. The engine is asked only when the place under the cursor changes.
 */
function hoverCommand(e: PointerEvent, hit: ReturnType<MapRenderer['pick']>) {
  lastPointer = { e, hit };
  const v = store.v!;
  const canvas = renderer!.canvas;
  const sel = myCommandable();
  if (!hit) { setIntent(null, e); return; }
  const id = hit.prov;
  const army = units?.pickModel(e.clientX, e.clientY, canvas) ?? null;
  const town = army ? 0 : towns?.pick(e.clientX, e.clientY, canvas) ?? 0;
  const sea = id === 0 && hit.py > 0 && hit.py < (store.map?.height ?? 0);
  const ids = sel.map((u) => u.id);
  if (army && army.owner === v.player && !army.units.some((u) => ids.includes(u))) {
    setIntent({ key: `F${army.formation}`, kind: 'formation', target: army.prov, city: false, px: hit.px, py: hit.py, formation: army.formation }, e,
      `<b>${COMMAND_LABEL.formation}</b><div>${v.formations?.find((f) => f.id === army.formation)?.name ?? 'Our troops'}</div><div class="hint">Right-click: follow, support, merge, exchange divisions…</div>`);
    return;
  }
  if (army && army.owner !== v.player && !atWar(v.player!, army.owner)) {
    setIntent({ key: `N${army.prov}`, kind: 'invalid', target: army.prov, city: false, px: hit.px, py: hit.py, reason: `We are not at war with ${v.nations[army.owner]?.name ?? army.owner}` }, e,
      `<b>${COMMAND_LABEL.invalid}</b><div class="note bad">We are not at war with ${v.nations[army.owner]?.name ?? army.owner}</div>`);
    return;
  }
  if (sea) {
    const key = `S${Math.round(hit.px / 8)},${Math.round(hit.py / 8)}`;
    if (intent?.key !== key) { setIntent({ key, kind: 'embark', target: 0, city: false, px: hit.px, py: hit.py }, e); seaHover(hit.px, hit.py, e.clientX, e.clientY); }
    else if (store.ui.hoverPreview) store.set({ hoverPreview: { ...store.ui.hoverPreview, x: e.clientX, y: e.clientY } });
    return;
  }
  const target = army ? army.prov : town || id;
  if (!target) { setIntent(null, e); return; }
  const city = !!town;
  const wp = e.shiftKey && sel.some((u) => u.order && (u.order.status === 'Active' || u.order.status === 'Blocked'));
  // within a province the clicked spot matters only to the last leg: re-ask the engine per province (and per town)
  const key = `${wp ? 'W' : 'P'}${target}|${city ? 1 : 0}|${ids.join(',')}`;
  if (intent?.key === key) {
    const moved = Math.hypot(intent.px - hit.px, intent.py - hit.py);
    intent.px = hit.px;
    intent.py = hit.py;
    if (store.ui.hoverPreview) store.set({ hoverPreview: { ...store.ui.hoverPreview, x: e.clientX, y: e.clientY } });
    // the last leg follows the cursor across the province
    if (moved > 0.8 && lastPreview) drawPreview(lastPreview.pv, lastPreview.sel);
    return;
  }
  intent = { key, kind: 'move', target, city, px: hit.px, py: hit.py };
  const seq = ++previewSeq;
  tryCall<RoutePreview>('routePreview', { units: ids, target, city }).then(async (r) => {
    if (seq !== previewSeq || !r.ok || !r.data) return;
    const pv = r.data;
    let kind: CommandKind = pv.kind === 'invalid' || pv.kind === 'none' ? 'invalid' : pv.kind === 'move' ? ((pv.days ?? 0) > 7 ? 'moveFar' : 'move') : pv.kind;
    if (wp && kind !== 'invalid') kind = 'waypoint';
    intent = { key, kind, target, city, px: intent?.px ?? hit.px, py: intent?.py ?? hit.py, reason: pv.reason };
    let odds = '';
    if (pv.kind === 'attack' && sel.length && !sel.some((u) => u.transit) && (pv.path?.length ?? 0) === 1) {
      const cp = await call<{ atk: number; def: number; ratio: number; notes: string[] } | null>('preview', { units: ids, target });
      if (seq !== previewSeq) return;
      if (cp) {
        const word = cp.ratio > 1.5 ? 'Overwhelming' : cp.ratio > 1.15 ? 'Favourable' : cp.ratio > 0.9 ? 'Even' : cp.ratio > 0.6 ? 'Unfavourable' : 'Hopeless';
        odds = `<div class="odds ${cp.ratio > 1.15 ? 'good' : cp.ratio > 0.9 ? 'even' : 'bad'}">${word} odds (${cp.ratio.toFixed(2)}×)</div>${cp.notes.slice(0, 4).map((n) => `<div class="note">${n}</div>`).join('')}`;
      }
    }
    setIntent(intent, lastPointer?.e ?? e, previewCard(kind, pv, odds, sel.length > 1 && new Set(sel.map((u) => u.f)).size > 1));
    drawPreview(pv, sel);
  });
}

function setIntent(i: typeof intent, e: PointerEvent, html?: string) {
  intent = i;
  const canvas = renderer!.canvas;
  canvas.style.cursor = i ? cursorFor(i.kind) : '';
  if (!i) { clearPreview(); return; }
  if (html) store.set({ hoverPreview: { x: e.clientX, y: e.clientY, html } });
}

const MODE_TEXT: Record<string, string> = { r: 'by rail', d: 'by road', o: 'across country', f: 'by ferry' };

/** The hover card for an order before it is given. */
function previewCard(kind: CommandKind, pv: RoutePreview, odds: string, group: boolean) {
  const name = pv.prov ? provName(pv.prov) : '';
  if (kind === 'invalid') return `<b>${name}</b><div class="note bad">${pv.reason ?? 'That cannot be done'}</div>`;
  const lines: string[] = [];
  const days = Math.max(1, Math.ceil(pv.days ?? 0));
  if (pv.kind === 'embark') lines.push(`By sea from ${provName(pv.port ?? 0)}: about ${days} days`);
  else if (pv.kind === 'amphibious') lines.push(`An amphibious assault${pv.defended ? ' on a defended coast' : ''}${pv.days ? ` — about ${days} days` : ''}`);
  else if (pv.kind === 'disembark') lines.push('Land the troops here');
  else if ((pv.path?.length ?? 0) > 0) lines.push(`${days} day${days === 1 ? '' : 's'}${pv.mode && MODE_TEXT[pv.mode] ? ` · first ${MODE_TEXT[pv.mode]}` : ''} · ${pv.path!.length} province${pv.path!.length === 1 ? '' : 's'}`);
  else lines.push('Within the province: straight across country');
  if ((pv.battles ?? 0) > (pv.kind === 'attack' || pv.kind === 'attackCity' ? 1 : 0)) lines.push(`<span class="note bad">Fights through ${pv.battles} defended province${pv.battles === 1 ? '' : 's'} on the way</span>`);
  else if ((pv.hostile ?? 0) > 0) lines.push(`Takes ${pv.hostile} undefended enemy province${pv.hostile === 1 ? '' : 's'} on the way`);
  if (pv.zoc) lines.push('<span class="note">Passes through the enemy\'s zone of control: slow going</span>');
  if (pv.terrain) lines.push(`Terrain: ${pv.terrain}`);
  if (pv.supply != null && pv.kind !== 'attack' && pv.kind !== 'attackCity') lines.push(`Supply there: ${Math.round(pv.supply * 100)}%${pv.supply < 0.3 ? ' — <span class="note bad">out of supply</span>' : ''}`);
  if (pv.access === 'friendly') lines.push('Allied territory');
  const hint = kind === 'waypoint' ? 'Shift+right-click to add this as the next waypoint' : `Right-click to order${group ? ` (${GROUP_TEXT[store.ui.groupMode]})` : ''} · shift+right-click: add a waypoint`;
  return `<b>${COMMAND_LABEL[kind]}${name ? ` — ${name}` : ''}</b>${lines.map((l) => `<div>${l}</div>`).join('')}${odds}<div class="hint">${hint}</div>`;
}

const GROUP_TEXT: Record<string, string> = { group: 'as a group', spread: 'spread across neighbouring provinces', concentrate: 'concentrated on one spot' };

let lastPreview: { pv: RoutePreview; sel: UnitView[] } | null = null;

/** Draw the route an order would take (dashed, from the lead division along the roads, then to the spot). */
function drawPreview(pv: RoutePreview, sel: UnitView[]) {
  clearPreview(false);
  lastPreview = { pv, sel };
  if (!renderer || !pv.path || !sel.length || pv.kind === 'invalid') return;
  const lead = sel.find((u) => !u.transit);
  if (!lead) return;
  const lines: LineSpec[] = [];
  if (!pv.path.length) {
    // within the province: straight across country from where the division stands
    if (!intent || intent.city) return;
    const [sx, sy] = lead.sx >= 0 ? [lead.sx, lead.sy] : seat(lead.prov);
    lines.push({ pts: [sx, sy, intent.px, intent.py], width: 5, kind: K.order, color: [1, 0.9, 0.35, 1] });
    previewNet = networkLayer(lines, netMat, 7);
    renderer.scene.add(previewNet);
    renderer.invalidate();
    return;
  }
  const col: [number, number, number, number] = pv.kind === 'attack' || pv.kind === 'attackCity' ? [1, 0.4, 0.25, 1] : [1, 0.9, 0.35, 1];
  let cur = lead.prov;
  for (const nx of pv.path) {
    lines.push({ pts: route(cur, nx).pts, width: 8, kind: K.order, color: col });
    cur = nx;
  }
  if (intent && !intent.city && intent.target === cur) {
    const [sx, sy] = seat(cur);
    if (Math.hypot(intent.px - sx, intent.py - sy) > 1) lines.push({ pts: [sx, sy, intent.px, intent.py], width: 5, kind: K.order, color: col });
  }
  previewNet = networkLayer(lines, netMat, 7);
  renderer.scene.add(previewNet);
  renderer.invalidate();
}

/** Take the hover preview away (route, card and cursor). */
function clearPreview(all = true) {
  if (previewNet && renderer) {
    renderer.scene.remove(previewNet);
    (previewNet.children[0] as THREE.Mesh | undefined)?.geometry.dispose();
    previewNet = null;
    renderer.invalidate();
  }
  if (all) {
    intent = null;
    lastPreview = null;
    previewSeq++;
    if (renderer) renderer.canvas.style.cursor = '';
    if (store.ui.hoverPreview) store.set({ hoverPreview: null });
  }
}

/** The right-click itself: carry out what the cursor said. */
function commandAt(e: MouseEvent, hit: NonNullable<ReturnType<MapRenderer['pick']>>, id: number, town: number, sea: boolean) {
  const v = store.v!;
  const canvas = renderer!.canvas;
  const sel = myCommandable();
  const army = units?.pickModel(e.clientX, e.clientY, canvas) ?? null;
  const ids = sel.map((u) => u.id);
  if (army && army.owner === v.player && !army.units.some((u) => ids.includes(u))) { formationMenu(e, army.prov, army.formation, army.units); return; }
  if (army && army.owner !== v.player) {
    if (!atWar(v.player!, army.owner)) { store.toast(`Cannot attack: we are not at war with ${v.nations[army.owner]?.name ?? army.owner}.`, 'bad'); return; }
    orderTo(army.prov);
    return;
  }
  if (sea) { seaMoveTo(hit.px, hit.py); return; }
  const target = town || id;
  if (!target) return;
  const key = intent?.key ?? '';
  if (intent && intent.kind === 'invalid' && key.includes(`${target}|${town ? 1 : 0}|`)) { store.toast(intent.reason ?? 'That cannot be done.', 'bad'); return; }
  if (e.shiftKey) { addWaypoint(target, town ? null : [hit.px, hit.py], !!town); return; }
  const embarked = sel.some((u) => u.transit);
  if (embarked) { orderTo(target); return; }
  if (town) {
    const hostile = atWar(v.player!, v.prov[town]?.[1] ?? '');
    orderTo(town, hostile ? {} : { city: true });
    return;
  }
  const forces = new Set(sel.map((u) => (u.f > 0 ? u.f : -u.id)));
  if (forces.size > 1) orderGroup(target, [hit.px, hit.py]);
  else orderTo(target, { at: [hit.px, hit.py] });
}

/** Numbered markers at the selection's waypoints (right-click one to take it out). */
function placeWaypoints() {
  const v = store.v;
  if (!v || !renderer || !overlayEl) return;
  const sel = store.ui.screen === 'game' ? myCommandable() : [];
  const seen = new Set<number>();
  const pts: { x: number; y: number; n: number; idx: number; city: boolean }[] = [];
  for (const u of sel) {
    const o = u.order;
    if (!o || seen.has(o.id) || !(o.status === 'Active' || o.status === 'Blocked') || o.route.length < 1) continue;
    seen.add(o.id);
    o.route.forEach(([prov, x, y, city], i) => {
      const [sx, sy] = x >= 0 ? [x, y] : seat(prov);
      pts.push({ x: sx, y: sy, n: i + 1, idx: i, city });
    });
  }
  while (waypointEls.length < pts.length) {
    const el = document.createElement('div');
    el.className = 'waypoint';
    el.addEventListener('pointerdown', (ev) => ev.stopPropagation());
    el.addEventListener('contextmenu', (ev) => { ev.preventDefault(); ev.stopPropagation(); removeWaypoint(Number(el.dataset.idx)); });
    overlayEl.appendChild(el);
    waypointEls.push(el);
  }
  const camX = renderer.rig.target.x;
  waypointEls.forEach((el, i) => {
    const p = pts[i];
    if (!p) { el.style.display = 'none'; return; }
    let [wx, wz] = pxToWorld(p.x, p.y);
    wx = nearestCopy(wx, camX);
    const pr = renderer!.project(new THREE.Vector3(wx, 0.02, wz));
    el.style.display = pr.visible ? '' : 'none';
    el.style.transform = `translate(${Math.round(pr.x)}px, ${Math.round(pr.y)}px) translate(-50%, -100%)`;
    const txt = String(p.n);
    if (el.textContent !== txt) el.textContent = txt;
    el.dataset.idx = String(p.idx);
    el.dataset.tip = `Waypoint ${p.n}${p.city ? ' (into the town)' : ''}\nRight-click to take it out`;
  });
}

let seaSeq = 0, seaKey = '';
/** Over the sea with troops selected: the voyage there — days, troopships, dangers. */
async function seaHover(px: number, py: number, x: number, y: number) {
  const sel = selectedUnitObjs().filter((u) => u.owner === store.v?.player);
  if (!sel.length) return;
  const key = `${Math.round(px / 8)}|${Math.round(py / 8)}|${sel.map((u) => u.id).join(',')}`;
  if (key === seaKey) { if (store.ui.hoverPreview) store.set({ hoverPreview: { ...store.ui.hoverPreview, x, y } }); return; }
  seaKey = key;
  const seq = ++seaSeq;
  const q = await call<SeaQuote>('seaQuote', { units: sel.map((u) => u.id), x: px, y: py });
  if (seq !== seaSeq) return;
  const html = q.error
    ? `<b>At sea</b><div class="note bad">${q.error}</div>`
    : `<b>${sel.some((u) => u.transit) ? 'New course' : 'Put to sea'}</b><div>About ${Math.max(1, Math.ceil(q.days))} days${sel.some((u) => u.transit) ? '' : ` · ${q.free} troopship flotillas free`}</div>${q.threats.map((t) => `<div class="note bad">Enemy warships on the way: ${t.fleet} (${store.v?.nations[t.owner]?.name ?? t.owner})</div>`).join('')}<div class="hint">Right-click to sail and hold here — troops cannot stay at sea for long</div>`;
  store.set({ hoverPreview: { x, y, html } });
}

let hoverSeq = 0;
async function updateHoverPreview(x: number, y: number) {
  const v = store.v;
  const id = store.ui.hoverProv;
  const seq = ++hoverSeq;
  store.ui.hoverPreview = null;
  if (!v || store.ui.screen !== 'game' || !id) return;
  const r = store.ui.roads;
  if (r.build && r.mode === 'route' && r.from && id !== r.from) {
    const q = await call<RouteQuote>('roadQuote', { from: r.from, to: id, level: r.build.level, rail: r.build.kind === 'rail' });
    if (seq !== hoverSeq) return;
    store.set({
      hoverPreview: {
        x, y,
        html: q.error
          ? `<b>${provName(id)}</b><div class="note bad">${q.error}</div>`
          : `<b>To ${provName(id)}</b><div>${Math.round(q.km).toLocaleString('en')} km · ${money(q.cost)} · ${q.months} months</div><div class="hint">Click to plan the route</div>`,
      },
    });
    return;
  }
  if (r.build) return;
  const rr = reach;
  if (!rr) {
    // nothing selected: what the place is
    const cat = store.cat;
    const row = v.prov[id];
    if (!row || !cat) return;
    const [owner, controller, popK, dev, ind, fort, , port, airf] = row;
    const own = v.nations[owner], ctl = v.nations[controller];
    const known = (n: number, label: string) => (n < 0 ? `${label} ?` : n > 0 ? `${label} ${n}` : '');
    const infra = [known(ind, 'industry'), known(fort, 'forts'), known(port, 'harbour'), known(airf, 'airfield')].filter(Boolean).join(' · ');
    const ours = v.units.filter((u) => u.prov === id && u.owner === v.player).length;
    const theirs = v.units.filter((u) => u.prov === id && u.owner !== v.player).length;
    const terr = TERRAIN_NAME[cat.provinces[id]?.terrain ?? 'P'] ?? '';
    const lv = v.intel && v.intel.length === v.prov.length ? v.intel.charCodeAt(id) - 48 : 3;
    const intelTxt = lv >= 3 ? '' : lv === 2 ? 'Intelligence: estimated' : lv === 1 ? 'Intelligence: outdated' : 'Intelligence: unknown';
    store.set({
      hoverPreview: {
        x, y,
        html: `<b>${provName(id)}</b><div>${own?.name ?? owner}${controller !== owner ? ` — occupied by ${ctl?.name ?? controller}` : ''}</div><div>${terr} · ${Number(popK).toLocaleString('en')}k people · development ${dev}</div>${infra ? `<div>${infra}</div>` : ''}${ours || theirs ? `<div>${ours ? `${ours} of our divisions` : ''}${ours && theirs ? ' · ' : ''}${theirs ? `${theirs} foreign division${theirs === 1 ? '' : 's'} seen` : ''}</div>` : ''}${intelTxt ? `<div class="note">${intelTxt}</div>` : ''}`,
      },
    });
    return;
  }
  if (!rr.attack.includes(id)) {
    const m = rr.move.find((mv) => mv[0] === id);
    if (!m) return;
    const how = m[3] === 'r' ? 'by rail' : m[3] === 'o' ? 'across country (assault)' : m[3] === 'f' ? 'by ferry' : 'by road';
    store.set({ hoverPreview: { x, y, html: `<b>${provName(id)}</b><div>${Math.max(1, Math.ceil(m[1]))} days ${how}</div><div class="hint">Right-click to march</div>` } });
    return;
  }
  const sel = myReady();
  const pv = await call<{ atk: number; def: number; ratio: number; notes: string[] } | null>('preview', { units: sel.map((u) => u.id), target: id });
  if (seq !== hoverSeq || !pv) return;
  const odds = pv.ratio > 1.5 ? 'Overwhelming' : pv.ratio > 1.15 ? 'Favourable' : pv.ratio > 0.9 ? 'Even' : pv.ratio > 0.6 ? 'Unfavourable' : 'Hopeless';
  const cls = pv.ratio > 1.15 ? 'good' : pv.ratio > 0.9 ? 'even' : 'bad';
  store.set({
    hoverPreview: {
      x, y,
      html: `<b>Attack ${provName(id)}</b><div class="odds ${cls}">${odds} (${pv.ratio.toFixed(2)}×)</div><div>Our attack ${pv.atk.toFixed(1)} vs defence ${pv.def.toFixed(1)}</div>${pv.notes.map((n) => `<div class="note">${n}</div>`).join('')}<div class="hint">Right-click to attack — the battle is fought day by day</div>`,
    },
  });
}

/** Where a province's seat lies in map pixels (for panels that want to focus it). */
export function seatWorld(id: number) {
  return provWorld(id);
}

export { worldToPx };
export type { MapData };
