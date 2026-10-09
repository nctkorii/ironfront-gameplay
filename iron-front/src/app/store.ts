import { useEffect, useState } from 'preact/hooks';
import type { BattleView, BuildOptionsView, Catalog, RouteQuote, Tag, View } from '../types';
import type { MapData } from '../map/world';

export type Screen = 'loading' | 'menu' | 'select' | 'game';
export type MapMode = 'political' | 'diplomatic' | 'industry' | 'terrain' | 'government' | 'resources' | 'supply';
export type Panel = null | 'politics' | 'laws' | 'government' | 'economy' | 'trade' | 'military' | 'research' | 'diplomacy' | 'wars' | 'ledger' | 'log' | 'roads' | 'battle' | 'settings' | 'help'
  | 'spies' | 'council' | 'forces' | 'occupation' | 'bench';

/** A clause being drafted in the negotiation screen. */
export interface DraftItem {
  kind: string;
  giver: 'me' | 'them';
  prov: number;
  tag: Tag | null;
  value: number;
  months: number;
  provs: number[];
  text: string;
  mutual: boolean;
}

/** A small menu at the cursor (orders for fleets and air wings, the merge choice). */
export interface ContextMenu {
  x: number;
  y: number;
  title: string;
  items: { label: string; hint?: string; disabled?: string | null; run: () => void }[];
}
/** What the road network view shows. */
export type RoadView = 'network' | 'people' | 'trade' | 'wealth' | 'military';

export interface Toast {
  id: number;
  text: string;
  kind: 'info' | 'good' | 'bad';
}

export interface PlanDraft {
  units: number[];
  front: number[];
  /** The whole border with this nation (null = the front drawn by hand). */
  enemy: string | null;
  landing: boolean;
  /** The objectives in turn (the first is taken first). */
  objectives: number[];
  fallback: number[];
  mode: 'front' | 'fallback';
  edit: number;
  candidates: number[];
  coasts: number[];
  enemies: { tag: string; name: string; count: number }[];
  axis: number[];
  legs: number[][];
  port: number;
  shown: number[];
  error: string | null;
}

export interface UIState {
  screen: Screen;
  loadingStage: string;
  selectedProv: number;
  hoverProv: number;
  selectedUnits: number[];
  mapMode: MapMode;
  panel: Panel;
  diploTarget: Tag | null;
  pickNation: Tag | null;
  toasts: Toast[];
  processing: boolean;
  peaceWar: number | null;
  hoverPreview: null | { x: number; y: number; html: string };
  error: string | null;
  /**
   * The roads tool: open, what it shows, what is being built and how — by route (click two towns, the engineers pick
   * the way) or by drawing (click points; with curves on, each stretch bends on from the last towards the mouse).
   */
  roads: {
    on: boolean;
    view: RoadView;
    build: null | { kind: 'road' | 'rail'; level: number };
    mode: 'route' | 'draw';
    curve: boolean;
    from: number;
    to: number;
    quote: RouteQuote | null;
    draw: null | { pts: [number, number][]; cursor: [number, number] | null };
  };
  /** The clock: 0 = paused, 1–5 = speed; `last` is the speed to resume at. */
  clock: { speed: number; last: number };
  /** The battle open in the battle panel. */
  battle: BattleView | null;
  /** Other things that can be selected on the map: a town (by province), a fleet, an air wing. */
  selectedCity: number;
  selectedFleet: number;
  selectedWing: number;
  /** The formation shown in the army panel, and how far down the chain it is opened (division, then brigade). */
  armyFocus: { formation: number; division: number; brigade: number; battalion: number };
  menu: ContextMenu | null;
  /** Two corps standing together whose divisions the player is reorganising. */
  transfer: { a: number; b: number; prov: number } | null;
  /** The negotiation table: partner, the clauses on it, and a proposal under review. */
  negotiation: { partner: Tag | null; items: DraftItem[]; review: number | null; type: string };
  /** The nation's full report (opened from the flag, top left). */
  profile: boolean;
  /** The list slid out beside the globe (bottom right). */
  dock: null | 'factions' | 'land' | 'sea' | 'air' | 'wars' | 'modes' | 'plans';
  /**
   * Battle plan mode: drawing a front along the enemy border (or taking the whole border with one nation, or choosing
   * enemy coast for a landing), the objectives in turn, and a fallback line, for divisions. `edit` is the plan being
   * redrawn (0 = a new plan); `candidates`, `coasts` and `enemies` are what the engine offers; `mode` is what a click
   * draws; `error`, `axis`, `legs`, `port` and `shown` (the front as the engine reads it) its verdict on the draft so far.
   */
  planDraft: null | PlanDraft;
  /** The battle plan open in the plan panel (0 = none). */
  planOpen: number;
  /** The pending decision or report opened from its notification token (the event window shows only on demand). */
  openPending: number | null;
  /** Reports that came in since they were last read, as tokens down the left edge. */
  notes: Note[];
  /** Build mode: the rest of the interface hidden, the builder's tray along the bottom. */
  build: null | { prov: number; item: string | null };
  /** How several formations selected together move to one place. */
  groupMode: 'group' | 'spread' | 'concentrate';
  buildOptions: BuildOptionsView | null;
}

/** A dispatch waiting as a token on the left edge: left-click to read it, right-click to put it away. */
export interface Note {
  id: number;
  kind: string;
  text: string;
  prov: number;
  date: { y: number; m: number; d?: number };
  open?: boolean;
}

type Listener = () => void;

class Store {
  /** The engine's latest view of the game (the running campaign, or the 1900 start on the menus). */
  v: View | null = null;
  cat: Catalog | null = null;
  map: MapData | null = null;
  version = 0;
  ui: UIState = {
    screen: 'loading',
    loadingStage: 'Preparing the world',
    selectedProv: 0,
    hoverProv: 0,
    selectedUnits: [],
    mapMode: 'political',
    panel: null,
    diploTarget: null,
    pickNation: 'CHI',
    toasts: [],
    processing: false,
    peaceWar: null,
    hoverPreview: null,
    error: null,
    roads: { on: false, view: 'network', build: null, mode: 'route', curve: true, from: 0, to: 0, quote: null, draw: null },
    clock: { speed: 0, last: 2 },
    battle: null,
    selectedCity: 0,
    selectedFleet: 0,
    selectedWing: 0,
    armyFocus: { formation: 0, division: 0, brigade: -1, battalion: -1 },
    menu: null,
    transfer: null,
    negotiation: { partner: null, items: [], review: null, type: 'Treaty' },
    profile: false,
    dock: null,
    openPending: null,
    notes: [],
    build: null,
    buildOptions: null,
    groupMode: 'group',
    planDraft: null,
    planOpen: 0,
  };
  private subs = new Set<Listener>();
  private toastId = 1;

  subscribe(fn: Listener) {
    this.subs.add(fn);
    return () => this.subs.delete(fn);
  }

  set(p: Partial<UIState>) {
    this.ui = { ...this.ui, ...p };
    this.bump();
  }

  bump() {
    this.version++;
    for (const s of this.subs) s();
  }

  toast(text: string, kind: Toast['kind'] = 'info') {
    const id = this.toastId++;
    this.set({ toasts: [...this.ui.toasts, { id, text, kind }].slice(-4) });
    setTimeout(() => this.set({ toasts: this.ui.toasts.filter((t) => t.id !== id) }), 3800);
  }
}

export const store = new Store();

/** Re-render the component whenever the store changes. */
export function useStore() {
  const [, setV] = useState(0);
  useEffect(() => store.subscribe(() => setV((v) => v + 1)), []);
  return store;
}

// ---- small lookups over the view ----------------------------------------------------------------

export const nation = (tag: Tag | null | undefined) => (tag ? store.v?.nations[tag] : undefined);
export const formation = (id: number) => (id ? store.v?.formations?.find((f) => f.id === id) : undefined);
export const leader = (id: string | null | undefined) => (id ? store.v?.leaders?.[id] ?? null : null);
export const provName = (id: number) => store.cat?.provinces[id]?.name ?? `#${id}`;
export const unitDef = (id: string) => store.cat?.units.find((u) => u.id === id);

export function atWar(a: Tag, b: Tag) {
  const v = store.v;
  if (!v || a === b) return false;
  return v.wars.some((w) => (w.attackers.includes(a) && w.defenders.includes(b)) || (w.attackers.includes(b) && w.defenders.includes(a)));
}

export function sameFaction(a: Tag, b: Tag) {
  const na = nation(a), nb = nation(b);
  return !!na?.faction && na.faction === nb?.faction;
}

export function warAllies(tag: Tag): Set<Tag> {
  const s = new Set<Tag>();
  for (const w of store.v?.wars ?? []) {
    if (w.attackers.includes(tag)) w.attackers.forEach((t) => s.add(t));
    if (w.defenders.includes(tag)) w.defenders.forEach((t) => s.add(t));
  }
  s.delete(tag);
  return s;
}
