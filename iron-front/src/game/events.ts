import type { GameState, Tag } from './types';
import { log, monthIndex, nowIndex, rand } from './util';

export type EventPic = 'war' | 'politics' | 'economy' | 'diplomacy' | 'revolution' | 'disaster' | 'science' | 'navy' | 'crown' | 'peace';

export interface EventOption {
  label: string;
  tooltip?: string;
  effect?: (g: GameState, tag: Tag) => void;
  /** AI weight; the historical choice should carry the highest weight */
  ai?: number;
}

export interface EventDef {
  id: string;
  title: string;
  desc: string | ((g: GameState, tag: Tag) => string);
  pic?: EventPic;
  who?: Tag[] | ((g: GameState) => Tag[]);
  date?: [number, number];
  until?: [number, number];
  /** 'global': fires once in the whole game; 'nation': once per nation; 'repeat': any number of times (with cooldown) */
  scope?: 'global' | 'nation' | 'repeat';
  cooldown?: number;
  /** probability per month once the trigger holds (default 1) */
  chance?: number;
  trigger?: (g: GameState, tag: Tag) => boolean;
  options: EventOption[];
  /** Also tell the player about it when it fires for another nation */
  news?: boolean;
  /** Only fired explicitly via triggerEvent (peace treaties, ultimatums) */
  manual?: boolean;
  /** AI picks options randomly by weight even with historical AI on */
  aiRandom?: boolean;
}

export const EVENTS: EventDef[] = [];
export const EVENT_BY_ID: Record<string, EventDef> = {};

export function registerEvents(list: EventDef[]) {
  for (const e of list) {
    EVENTS.push(e);
    EVENT_BY_ID[e.id] = e;
  }
}

function firedKey(e: EventDef, tag: Tag) {
  return e.scope === 'global' || !e.scope ? e.id : `${e.id}:${tag}`;
}

export function eventText(g: GameState, e: EventDef, tag: Tag) {
  return typeof e.desc === 'function' ? e.desc(g, tag) : e.desc;
}

export function runEvents(g: GameState) {
  const now = nowIndex(g);
  for (const e of EVENTS) {
    if (e.manual) continue;
    if (e.date && now < monthIndex({ y: e.date[0], m: e.date[1] })) continue;
    if (e.until && now > monthIndex({ y: e.until[0], m: e.until[1] })) continue;
    if ((e.scope ?? 'global') === 'global' && g.firedEvents[e.id] != null) continue;
    const who = typeof e.who === 'function' ? e.who(g) : e.who ?? Object.keys(g.nations);
    for (const tag of who) {
      const n = g.nations[tag];
      if (!n?.alive) continue;
      const key = firedKey(e, tag);
      const last = g.firedEvents[key];
      if (last != null) {
        if (e.scope !== 'repeat') continue;
        if (now - last < (e.cooldown ?? 24)) continue;
      }
      if (e.trigger && !e.trigger(g, tag)) continue;
      if (e.chance != null && rand(g) > e.chance) continue;
      fireEvent(g, e, tag);
      if ((e.scope ?? 'global') === 'global') break;
    }
  }
}

export function fireEvent(g: GameState, e: EventDef, tag: Tag) {
  g.firedEvents[firedKey(e, tag)] = nowIndex(g);
  if (tag === g.player) {
    g.pending.push({
      id: g.nextPendingId++,
      kind: 'event',
      eventId: e.id,
      title: e.title,
      desc: eventText(g, e, tag),
      options: e.options.map((o) => ({ label: o.label, tooltip: o.tooltip })),
      data: { tag, pic: e.pic },
    });
    return;
  }
  // AI picks: with historical AI the most historical option always wins, otherwise weighted
  if (g.settings.historicalAI && !e.aiRandom) {
    let best = 0;
    e.options.forEach((o, i) => {
      if ((o.ai ?? (i === 0 ? 10 : 1)) > (e.options[best].ai ?? (best === 0 ? 10 : 1))) best = i;
    });
    applyAiOption(g, e, tag, best);
    return;
  }
  let total = 0;
  const weights = e.options.map((o, i) => {
    const w = o.ai ?? (i === 0 ? 10 : 1);
    total += w;
    return w;
  });
  let r = rand(g) * total;
  let idx = 0;
  for (; idx < weights.length - 1; idx++) {
    r -= weights[idx];
    if (r <= 0) break;
  }
  applyAiOption(g, e, tag, idx);
}

function applyAiOption(g: GameState, e: EventDef, tag: Tag, idx: number) {
  const opt = e.options[idx];
  opt.effect?.(g, tag);
  if (e.news) {
    log(g, `${e.title}: ${g.nations[tag].name} — ${opt.label}`, 'event', { tags: [tag] });
    g.pending.push({
      id: g.nextPendingId++, kind: 'notice', title: e.title,
      desc: `${eventText(g, e, tag)}\n\n${g.nations[tag].name} chose: “${opt.label}”`,
      options: [{ label: 'Interesting' }], data: { pic: e.pic, news: true, tag },
    });
  } else if (g.nations[tag].major) log(g, `${g.nations[tag].name}: ${e.title}`, 'event', { tags: [tag] });
}

/** Fire a specific event right now (used by chained events). */
export function triggerEvent(g: GameState, id: string, tag: Tag) {
  const e = EVENT_BY_ID[id];
  if (!e || !g.nations[tag]?.alive) return;
  fireEvent(g, e, tag);
}

export function resolveEventOption(g: GameState, eventId: string, tag: Tag, option: number) {
  const e = EVENT_BY_ID[eventId];
  if (!e) return;
  e.options[option]?.effect?.(g, tag);
  log(g, `${e.title}: ${e.options[option]?.label}`, 'event', { tags: [tag] });
}
