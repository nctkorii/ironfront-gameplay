import { useEffect, useState } from 'preact/hooks';
import type { GameState, Tag } from '../game/types';
import type { MapData } from '../map/generate';

export type Screen = 'loading' | 'menu' | 'select' | 'game';
export type MapMode = 'political' | 'diplomatic' | 'industry' | 'terrain' | 'government' | 'resources';
export type Panel = null | 'politics' | 'economy' | 'military' | 'research' | 'diplomacy' | 'wars' | 'ledger' | 'log' | 'help';

export interface Toast {
  id: number;
  text: string;
  kind: 'info' | 'good' | 'bad';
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
}

type Listener = () => void;

class Store {
  g: GameState | null = null;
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
    pickNation: 'GER',
    toasts: [],
    processing: false,
    peaceWar: null,
    hoverPreview: null,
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
    setTimeout(() => this.set({ toasts: this.ui.toasts.filter((t) => t.id !== id) }), 3500);
  }
}

export const store = new Store();

/** Re-render the component whenever the store changes. */
export function useStore() {
  const [, setV] = useState(0);
  useEffect(() => store.subscribe(() => setV((v) => v + 1)), []);
  return store;
}
