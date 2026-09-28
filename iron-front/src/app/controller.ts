// Glue between the simulation, the 3D renderer and the UI.
import * as THREE from 'three';
import { store, type MapMode } from './store';
import { loadMap } from '../map/loadMap';
import { MapRenderer } from '../render/MapRenderer';
import { PropLayer } from '../render/props';
import { UnitLayer } from '../render/units';
import { LabelLayer } from '../render/labels';
import { PROVINCES } from '../data/provinces';
import { createGame } from '../game/setup';
import { initEconomy } from '../game/economy';
import { endTurn, monthsPerTurnFor } from '../game/turn';
import { resolveEventOption } from '../game/events';
import type { GameState, Tag, Unit } from '../game/types';
import { atWar, canEnter, friendly, hostileUnitsIn, sameFaction, warAllies, unitsIn } from '../game/query';
import { canTransport, findPath, landLinks, maxMoves, moveUnits, orderTransport, previewCombat, stepCost, transportTurns } from '../game/military';
import { endWar, joinWar, leaveFaction, type PeaceTerms } from '../game/diplomacy';
import { getRel, fmtDate, touchMods } from '../game/util';
import { loadFromStorage, saveToStorage } from '../game/save';
import { pxToWorld } from '../map/projection';

let renderer: MapRenderer | null = null;
let props: PropLayer | null = null;
let units: UnitLayer | null = null;
let labels: LabelLayer | null = null;
let template: GameState | null = null;
let provNames: HTMLDivElement | null = null;

export function getRenderer() {
  return renderer;
}

const hex = (h: string): [number, number, number] => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
const TERRAIN_COL: Record<string, string> = { P: '#a9b86a', F: '#4f7a3a', H: '#a39360', M: '#8a7d6b', D: '#dcc48c', J: '#3a8a4a', S: '#6f8f7c', T: '#c6d0d4' };
const GOV_COL: Record<string, string> = { absolute_monarchy: '#8a5fb0', constitutional_monarchy: '#c9a24a', republic: '#4a7fc8', communist: '#b8322a', fascist: '#4f4336' };
const RES_COL: Record<string, string> = { coal: '#3f3f45', iron: '#a0523a', oil: '#161616', gold: '#e8c24a' };

// a renderer owns the canvas' WebGL context; never boot twice (e.g. after hot reloads)
if (import.meta.hot) import.meta.hot.accept(() => location.reload());

export async function boot(canvas: HTMLCanvasElement, overlay: HTMLDivElement) {
  const w = window as any;
  if (w.__ironBooted) return;
  w.__ironBooted = true;
  const map = await loadMap((stage) => store.set({ loadingStage: stage }));
  store.map = map;
  store.set({ loadingStage: 'Raising the armies' });
  await new Promise((r) => setTimeout(r, 20));
  renderer = new MapRenderer(canvas, map);
  if (import.meta.env.DEV) (window as any).__iron = { get renderer() { return renderer; }, store };
  template = createGame(map, 'GER');
  initEconomy(template);
  props = new PropLayer(map, (id) => PROVINCES[id - 1]?.terrain ?? 'P');
  renderer.scene.add(props.group);
  labels = new LabelLayer(renderer);
  units = new UnitLayer(renderer, overlay, {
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
    if (store.ui.screen === 'menu') {
      renderer!.rig.goalTarget.x += dt * 1.5;
      if (renderer!.rig.goalTarget.x > 60) renderer!.rig.goalTarget.x = -60;
    }
  });
  bindInput(canvas);
  store.g = template;
  syncAll(true);
  renderer.rig.flyTo(12, -46, 95);
  renderer.rig.target.copy(renderer.rig.goalTarget);
  renderer.rig.height = 140;
  renderer.start();
  store.set({ screen: 'menu' });
}

// ---- game lifecycle ---------------------------------------------------------------

export function previewNation(tag: Tag) {
  store.set({ pickNation: tag });
  if (!template) return;
  const n = template.nations[tag];
  if (n?.capital) focusProvince(n.capital, 70);
}

export function newGame(tag: Tag, historicalAI = true) {
  if (!store.map) return;
  const g = createGame(store.map, tag);
  g.settings.historicalAI = historicalAI;
  initEconomy(g);
  g.monthsPerTurn = monthsPerTurnFor(g);
  store.g = g;
  store.set({ screen: 'game', selectedProv: 0, selectedUnits: [], panel: null, mapMode: 'political' });
  syncAll(true);
  focusProvince(g.nations[tag].capital, 45);
  g.pending.unshift({
    id: g.nextPendingId++, kind: 'notice', title: `${g.nations[tag].name}, January 1900`,
    desc: `A new century dawns. The great powers race to build factories, railways and dreadnoughts while nationalism sweeps the continents.\n\nGuide ${g.nations[tag].name} through the Belle Époque, the Great War, the uneasy peace and the Second World War. Left-click to select provinces and armies, right-click to move or attack, and press End Turn when you are ready.`,
    options: [{ label: 'To work!' }], data: { pic: 'crown' },
  });
  store.bump();
  saveToStorage(g);
}

export function continueGame() {
  if (!template) return false;
  const g = loadFromStorage(template);
  if (!g) return false;
  store.g = g;
  store.set({ screen: 'game', selectedProv: 0, selectedUnits: [], panel: null });
  syncAll(true);
  focusProvince(g.nations[g.player].capital, 45);
  return true;
}

export function toMenu() {
  if (template) store.g = template;
  store.set({ screen: 'menu', panel: null, selectedProv: 0, selectedUnits: [] });
  syncAll(true);
  renderer?.rig.flyTo(12, -46, 95);
}

export function toSelect() {
  if (template) store.g = template;
  store.set({ screen: 'select', panel: null, selectedProv: 0, selectedUnits: [] });
  syncAll(true);
  previewNation(store.ui.pickNation ?? 'GER');
}

export function saveGame() {
  if (store.g && store.ui.screen === 'game') {
    const ok = saveToStorage(store.g);
    store.toast(ok ? 'Game saved.' : 'Could not save the game.', ok ? 'good' : 'bad');
  }
}

export async function doEndTurn() {
  const g = store.g;
  if (!g || store.ui.processing || g.gameOver) return;
  if (g.pending.length) {
    store.toast('Decide on the pending matters first.', 'bad');
    return;
  }
  store.set({ processing: true, hoverPreview: null });
  await new Promise((r) => setTimeout(r, 30));
  const logStart = g.log.length;
  endTurn(g);
  store.set({ selectedUnits: store.ui.selectedUnits.filter((id) => g.units[id]) });
  syncAll();
  // battle flashes for fights the player can see
  for (const b of g.lastBattles ?? []) {
    const p = g.provinces[b.prov];
    units?.battle(renderer!.worldOf(p.px, p.py), b.won);
  }
  saveToStorage(g);
  store.set({ processing: false });
  const fresh = g.log.slice(logStart);
  const important = fresh.filter((l) => l.kind === 'war' && l.tags?.includes(g.player));
  for (const l of important.slice(-2)) store.toast(l.text, 'bad');
}

// ---- pending decisions ------------------------------------------------------------------

export function resolvePending(id: number, option: number) {
  const g = store.g;
  if (!g) return;
  const p = g.pending.find((x) => x.id === id);
  if (!p) return;
  g.pending = g.pending.filter((x) => x.id !== id);
  if (p.kind === 'event' && p.eventId) resolveEventOption(g, p.eventId, g.player, option);
  else if (p.kind === 'call_to_arms') {
    const war = g.wars.find((w) => w.id === p.data.war);
    if (option === 0 && war) joinWar(g, war, g.player, p.data.side);
    else {
      const ally = p.data.ally as Tag;
      if (g.nations[g.player].faction && g.nations[g.player].faction === g.nations[ally]?.faction) leaveFaction(g, g.player);
    }
  } else if (p.kind === 'peace_offer') {
    const war = g.wars.find((w) => w.id === p.data.war);
    if (option === 0 && war) endWar(g, war, p.data.terms as PeaceTerms, (p.data.terms as PeaceTerms).cede.length ? 'peace' : 'white');
  }
  g.monthsPerTurn = monthsPerTurnFor(g);
  touchMods();
  syncAll();
  store.bump();
}

// ---- selection & orders --------------------------------------------------------------------

function onStackClick(ids: number[], owner: Tag, prov: number, ev: MouseEvent) {
  const g = store.g;
  if (!g || store.ui.screen !== 'game') return;
  if (owner !== g.player) {
    selectProvince(prov);
    return;
  }
  let sel = ids;
  if (ev.shiftKey) sel = [...new Set([...store.ui.selectedUnits, ...ids])];
  store.set({ selectedUnits: sel, selectedProv: prov });
  syncMap();
  syncUnits();
}

export function selectUnits(ids: number[]) {
  store.set({ selectedUnits: ids });
  syncMap();
  syncUnits();
}

export function selectProvince(id: number) {
  const g = store.g;
  store.set({ selectedProv: id, selectedUnits: [] });
  renderer?.setSelected(id);
  if (g && store.ui.screen === 'select' && id) {
    const owner = g.provinces[id].owner;
    if (owner) previewNation(owner);
  }
  syncMap();
  syncUnits();
}

export function selectedUnitObjs(): Unit[] {
  const g = store.g;
  if (!g) return [];
  return store.ui.selectedUnits.map((id) => g.units[id]).filter(Boolean);
}

export function orderTo(target: number) {
  const g = store.g;
  if (!g || store.ui.screen !== 'game') return;
  const sel = selectedUnitObjs().filter((u) => u.owner === g.player && !u.transit);
  if (!sel.length || !target) return;
  const byProv = new Map<number, Unit[]>();
  for (const u of sel) {
    let l = byProv.get(u.prov);
    if (!l) byProv.set(u.prov, (l = []));
    l.push(u);
  }
  let msg = '';
  for (const [from, grp] of byProv) {
    if (from === target) continue;
    const path = findPath(g, g.player, from, target);
    if (!path) {
      // overseas?
      const err = canTransport(g, g.player, from, target);
      if (!err) {
        const t = transportTurns(g, from, target);
        orderTransport(g, grp, target);
        msg = `Troops embark for ${g.provinces[target].name} (${t} turn${t > 1 ? 's' : ''} at sea).`;
      } else msg = g.provinces[from].coastal && g.provinces[target].coastal ? err : 'No route there.';
      continue;
    }
    const ready = grp.filter((u) => u.moves > 0);
    if (!ready.length) {
      for (const u of grp) u.path = path.slice();
      msg = 'Orders queued for next turn.';
      continue;
    }
    const res = moveUnits(g, ready, target);
    if (res.battle) {
      const b = res.battle;
      units?.battle(renderer!.worldOf(g.provinces[b.prov].px, g.provinces[b.prov].py), b.won);
      store.toast(`${b.won ? 'Victory' : 'Repulsed'} at ${g.provinces[b.prov].name}: we lost ${Math.round(b.atkLoss)}, they lost ${Math.round(b.defLoss)}.`, b.won ? 'good' : 'bad');
    } else if (!res.moved && res.reason) msg = res.reason;
    else if (ready.some((u) => u.path.length)) msg = 'Marching — the rest of the route continues next turn.';
  }
  if (msg) store.toast(msg);
  store.set({ selectedUnits: store.ui.selectedUnits.filter((id) => g.units[id]) });
  syncAll();
}

export function disbandSelected() {
  const g = store.g;
  if (!g) return;
  for (const u of selectedUnitObjs()) if (u.owner === g.player) delete g.units[u.id];
  store.set({ selectedUnits: [] });
  syncAll();
}

export function focusProvince(id: number, height?: number) {
  const g = store.g;
  if (!g || !renderer || !id) return;
  const p = g.provinces[id];
  const [x, z] = pxToWorld(p.px, p.py);
  renderer.rig.flyTo(x, z + 2, height ?? Math.min(renderer.rig.goalHeight, 45));
}

export function setMapMode(m: MapMode) {
  store.set({ mapMode: m });
  syncMap();
}

// ---- rendering sync -------------------------------------------------------------------------

export function syncAll(force = false) {
  syncMap();
  syncUnits();
  const g = store.g;
  if (!g) return;
  props?.updateCities(g, force);
  labels?.update(g, force);
}

function reachable(g: GameState, sel: Unit[]): { move: Set<number>; attack: Set<number> } {
  const move = new Set<number>(), attack = new Set<number>();
  if (!sel.length) return { move, attack };
  const from = sel[0].prov;
  const budget = Math.min(...sel.map((u) => u.moves));
  if (budget <= 0) return { move, attack };
  const best = new Map<number, number>([[from, budget]]);
  const queue = [from];
  while (queue.length) {
    const id = queue.shift()!;
    const left = best.get(id)!;
    for (const nb of landLinks(g.provinces[id])) {
      const q = g.provinces[nb];
      const mode = canEnter(g, g.player, q);
      if (!mode) continue;
      const cost = Math.max(...sel.map((u) => stepCost(u, q)));
      const full = sel.every((u) => u.moves >= maxMoves(u)) && id === from;
      if (left < cost && !full) continue;
      if (mode === 'attack') {
        if (id === from || !hostileUnitsIn(g, g.player, nb).length) attack.add(nb);
        continue;
      }
      const rem = Math.max(0, left - cost);
      if ((best.get(nb) ?? -1) >= rem) continue;
      best.set(nb, rem);
      move.add(nb);
      if (rem > 0) queue.push(nb);
    }
  }
  move.delete(from);
  return { move, attack };
}

export function syncMap() {
  const g = store.g;
  if (!g || !renderer) return;
  const A = renderer.provAData, B = renderer.provBData;
  const mode = store.ui.mapMode;
  const player = g.player;
  const inGame = store.ui.screen === 'game';
  const sel = inGame ? selectedUnitObjs().filter((u) => u.owner === player && !u.transit) : [];
  const { move, attack } = reachable(g, sel);
  const allies = inGame ? warAllies(g, player) : new Set<Tag>();
  const nationCol = new Map<Tag, [number, number, number]>();
  const col = (tag: Tag) => {
    let c = nationCol.get(tag);
    if (!c) nationCol.set(tag, (c = hex(g.nations[tag]?.color ?? '#808080')));
    return c;
  };
  const ownerIdx = new Map<Tag, number>();
  let nextIdx = 1;
  for (const p of g.provinces) {
    if (!p.id) continue;
    const i = p.id * 4;
    let c: [number, number, number];
    switch (mode) {
      case 'diplomatic': {
        if (p.owner === player) c = [230, 196, 90];
        else if (atWar(g, player, p.owner)) c = [196, 58, 48];
        else if (sameFaction(g, player, p.owner) || allies.has(p.owner)) c = [86, 170, 92];
        else {
          const r = getRel(g, player, p.owner) / 100;
          c = r >= 0 ? [Math.round(200 - 110 * r), Math.round(196 - 20 * r), Math.round(170 + 40 * r)] : [Math.round(200 + 20 * -r), Math.round(196 - 90 * -r), Math.round(170 - 90 * -r)];
        }
        break;
      }
      case 'industry': {
        const t = Math.min(1, p.ind / 10);
        c = p.ind ? [Math.round(90 + 165 * t), Math.round(80 + 110 * t * t), Math.round(60 - 20 * t)] : [70, 72, 78];
        break;
      }
      case 'terrain':
        c = hex(TERRAIN_COL[p.terrain]);
        break;
      case 'government':
        c = hex(GOV_COL[g.nations[p.owner]?.gov ?? 'republic']);
        break;
      case 'resources':
        c = p.res && g.date.y >= p.resYear ? hex(RES_COL[p.res]) : p.res ? [150, 150, 150] : [205, 200, 188];
        break;
      default:
        c = col(p.owner);
    }
    A[i] = c[0];
    A[i + 1] = c[1];
    A[i + 2] = c[2];
    let flags = 0;
    if (p.controller !== p.owner && (mode === 'political' || mode === 'diplomatic')) flags |= 1;
    if (move.has(p.id)) flags |= 2;
    if (attack.has(p.id)) flags |= 4;
    A[i + 3] = flags;
    const cc = col(p.controller);
    B[i] = cc[0];
    B[i + 1] = cc[1];
    B[i + 2] = cc[2];
    let oi = ownerIdx.get(p.owner);
    if (oi == null) ownerIdx.set(p.owner, (oi = nextIdx++ % 255 || 1));
    B[i + 3] = oi;
  }
  renderer.uploadProvinces();
  renderer.setSelected(store.ui.selectedProv);
  g.flags.mapDirty = 0;
}

export function syncUnits() {
  const g = store.g;
  if (!g || !units) return;
  units.sync(g, new Set(store.ui.selectedUnits));
}

function updateProvinceNames() {
  const g = store.g;
  if (!g || !renderer || !provNames) return;
  const h = renderer.rig.height;
  if (h > 38) {
    if (provNames.childElementCount) provNames.replaceChildren();
    return;
  }
  const want: { id: number; x: number; y: number }[] = [];
  const cam = renderer.rig.target;
  for (const p of g.provinces) {
    if (!p.id || !p.area) continue;
    const [wx, wz] = pxToWorld(p.px, p.py);
    if (Math.abs(wx - cam.x) > h * 1.4 || Math.abs(wz - cam.y) > h * 1.1) continue;
    const s = renderer.project(new THREE.Vector3(wx, 0, wz + 0.25));
    if (!s.visible) continue;
    want.push({ id: p.id, x: s.x, y: s.y });
    if (want.length > 140) break;
  }
  const kids = provNames.children;
  while (kids.length < want.length) provNames.appendChild(document.createElement('div'));
  while (kids.length > want.length) provNames.lastChild!.remove();
  want.forEach((w, i) => {
    const el = kids[i] as HTMLDivElement;
    const name = g.provinces[w.id].name;
    if (el.textContent !== name) el.textContent = name;
    el.style.transform = `translate(${Math.round(w.x)}px, ${Math.round(w.y)}px) translate(-50%, 0)`;
    el.style.opacity = String(Math.min(1, (38 - h) / 10));
  });
}

// ---- input -------------------------------------------------------------------------------------

function bindInput(canvas: HTMLCanvasElement) {
  let down: { x: number; y: number; button: number; world: THREE.Vector3 | null; moved: boolean } | null = null;
  const keys = new Set<string>();
  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  canvas.addEventListener('pointerdown', (e) => {
    const hit = renderer!.pick(e.clientX, e.clientY);
    down = { x: e.clientX, y: e.clientY, button: e.button, world: hit?.world ?? null, moved: false };
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', (e) => {
    if (down && (Math.abs(e.clientX - down.x) + Math.abs(e.clientY - down.y) > 5)) down.moved = true;
    if (down && down.moved && (down.button === 0 || down.button === 1) && down.world) {
      const hit = renderer!.pick(e.clientX, e.clientY);
      if (hit) {
        const rig = renderer!.rig;
        rig.goalTarget.x += down.world.x - hit.world.x;
        rig.goalTarget.y += down.world.z - hit.world.z;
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
      if (store.ui.screen === 'game' || store.ui.screen === 'select') selectProvince(id);
    } else if (d.button === 2 && store.ui.screen === 'game') {
      if (store.ui.selectedUnits.length) orderTo(id);
    }
  });
  canvas.addEventListener('dblclick', (e) => {
    const g = store.g;
    if (!g || store.ui.screen !== 'game') return;
    const hit = renderer!.pick(e.clientX, e.clientY);
    if (!hit?.prov) return;
    const mine = unitsIn(g, hit.prov).filter((u) => u.owner === g.player).map((u) => u.id);
    if (mine.length) selectUnits(mine);
  });
  canvas.addEventListener(
    'wheel',
    (e) => {
      e.preventDefault();
      const rig = renderer!.rig;
      const before = renderer!.pick(e.clientX, e.clientY);
      const factor = Math.exp(e.deltaY * 0.0015);
      const oldH = rig.goalHeight;
      rig.goalHeight = THREE.MathUtils.clamp(rig.goalHeight * factor, rig.min, rig.max);
      if (before && store.ui.screen !== 'menu') {
        const k = 1 - rig.goalHeight / oldH;
        rig.goalTarget.x += (before.world.x - rig.goalTarget.x) * k;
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
      if (store.ui.panel) store.set({ panel: null });
      else selectProvince(0);
    }
    if (e.key === 'Enter') doEndTurn();
    const modes: MapMode[] = ['political', 'diplomatic', 'industry', 'terrain', 'government', 'resources'];
    const n = parseInt(e.key, 10);
    if (n >= 1 && n <= modes.length) setMapMode(modes[n - 1]);
    if (e.key.toLowerCase() === 'c' && store.g) focusProvince(store.g.nations[store.g.player].capital, 40);
  });
  window.addEventListener('keyup', (e) => keys.delete(e.key.toLowerCase()));
  renderer!.onFrame((dt) => {
    const rig = renderer!.rig;
    const sp = rig.height * 1.2 * dt;
    let dx = 0, dz = 0;
    if (keys.has('w') || keys.has('arrowup')) dz -= sp;
    if (keys.has('s') || keys.has('arrowdown')) dz += sp;
    if (keys.has('a') || keys.has('arrowleft')) dx -= sp;
    if (keys.has('d') || keys.has('arrowright')) dx += sp;
    if (dx || dz) {
      rig.goalTarget.x += dx;
      rig.goalTarget.y += dz;
      rig.clampGoal();
    }
  });
}

function updateHoverPreview(x: number, y: number) {
  const g = store.g;
  const id = store.ui.hoverProv;
  if (!g || store.ui.screen !== 'game' || !id) {
    if (store.ui.hoverPreview) store.ui.hoverPreview = null;
    return;
  }
  const sel = selectedUnitObjs().filter((u) => u.owner === g.player && !u.transit && u.moves > 0);
  const p = g.provinces[id];
  if (!sel.length || !landLinks(g.provinces[sel[0].prov]).includes(id) || !hostileUnitsIn(g, g.player, id).length) {
    store.ui.hoverPreview = null;
    return;
  }
  const pv = previewCombat(g, sel.filter((u) => u.prov === sel[0].prov), id);
  const odds = pv.ratio > 1.5 ? 'Overwhelming' : pv.ratio > 1.15 ? 'Favourable' : pv.ratio > 0.9 ? 'Even' : pv.ratio > 0.6 ? 'Unfavourable' : 'Hopeless';
  const cls = pv.ratio > 1.15 ? 'good' : pv.ratio > 0.9 ? 'even' : 'bad';
  store.ui.hoverPreview = {
    x, y,
    html: `<b>Attack ${p.name}</b><div class="odds ${cls}">${odds} (${pv.ratio.toFixed(2)}×)</div><div>Our attack ${pv.atk.toFixed(1)} vs defence ${pv.def.toFixed(1)}</div>${pv.notes.map((n) => `<div class="note">${n}</div>`).join('')}<div class="hint">Right-click to attack</div>`,
  };
}

export function isFriendly(tag: Tag) {
  const g = store.g;
  return !!g && friendly(g, g.player, tag);
}

export { fmtDate };
