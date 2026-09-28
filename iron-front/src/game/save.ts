import type { GameState, Province } from './types';
import { touchMods } from './util';
import { touchUnits } from './query';

const KEY = 'iron-front-save-v1';
const DYNAMIC: (keyof Province)[] = ['owner', 'controller', 'cores', 'claims', 'colony', 'pop', 'dev', 'ind', 'infra', 'fort', 'vp'];

export function serialize(g: GameState): string {
  const provinces = g.provinces.map((p) => {
    const o: Record<string, unknown> = {};
    for (const k of DYNAMIC) o[k] = p[k];
    return o;
  });
  const { lastBattles: _lb, ...rest } = g;
  return JSON.stringify({ ...rest, provinces });
}

export function deserialize(json: string, template: GameState): GameState {
  const data = JSON.parse(json);
  const provinces = template.provinces.map((p, i) => ({ ...p, ...(data.provinces[i] ?? {}) }));
  const g = { ...data, provinces } as GameState;
  touchMods();
  touchUnits();
  return g;
}

export function saveToStorage(g: GameState, slot = 'auto') {
  try {
    localStorage.setItem(`${KEY}:${slot}`, serialize(g));
    localStorage.setItem(`${KEY}:meta:${slot}`, JSON.stringify({ date: g.date, player: g.player, turn: g.turn, saved: Date.now() }));
    return true;
  } catch {
    return false;
  }
}

export function loadFromStorage(template: GameState, slot = 'auto'): GameState | null {
  try {
    const s = localStorage.getItem(`${KEY}:${slot}`);
    return s ? deserialize(s, template) : null;
  } catch {
    return null;
  }
}

export function saveMeta(slot = 'auto'): { date: { y: number; m: number }; player: string; turn: number; saved: number } | null {
  try {
    const s = localStorage.getItem(`${KEY}:meta:${slot}`);
    return s ? JSON.parse(s) : null;
  } catch {
    return null;
  }
}
