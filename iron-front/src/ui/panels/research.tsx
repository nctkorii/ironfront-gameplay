// The research tree: every technology placed by the year it becomes practical, in lanes by field (infantry, armour,
// artillery, aviation, naval, logistics, industry, communications, intelligence, doctrine) across the eras of the
// period. Lines join each to what it needs; the lines into what can be researched now flow, the current project
// glows with its progress. Drag to pan, wheel to zoom; click a technology to research it. Animation runs only while
// the tree is open (and only on the few elements that need it).
import { useEffect, useMemo, useRef, useState } from 'preact/hooks';
import { useStore, unitDef } from '../../app/store';
import { act } from '../../app/controller';
import type { TechView } from '../../types';
import { Icon } from '../icons';
import { PanelShell } from '../common';

const CAT_ICON: Record<string, string> = {
  Industry: 'industry', Infantry: 'army', Artillery: 'target', Armor: 'military', Air: 'air', Naval: 'navy', Doctrine: 'medal',
  Logistics: 'rail', Communications: 'trade', Intelligence: 'locate',
};
const ORDER = ['Infantry', 'Armor', 'Artillery', 'Air', 'Naval', 'Logistics', 'Industry', 'Communications', 'Intelligence', 'Doctrine'];
const X0 = 1888, PX = 38, NODE_W = 168, NODE_H = 42, LANE = 54, HEAD = 34;

interface Placed { t: TechView; x: number; y: number }

export function ResearchTree() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const wrap = useRef<HTMLDivElement>(null);
  const [cam, setCam] = useState({ x: 0, y: 0, k: 0.8 });
  const drag = useRef<{ x: number; y: number; cx: number; cy: number } | null>(null);
  const cats = ORDER.filter((c) => s.cat!.techCategories.some((x) => x.id === c));
  // layout: lanes per field, sub-lanes where technologies of close years would overlap
  const layout = useMemo(() => {
    const placed = new Map<string, Placed>();
    const rows: { cat: string; y: number; h: number }[] = [];
    let y = HEAD;
    for (const c of cats) {
      const techs = me.techs.filter((t) => t.cat === c).sort((a, b) => a.year - b.year);
      const lanes: number[] = [];
      for (const t of techs) {
        const x = (t.year - X0) * PX;
        let lane = lanes.findIndex((end) => end < x - 10);
        if (lane < 0) { lane = lanes.length; lanes.push(0); }
        lanes[lane] = x + NODE_W;
        placed.set(t.id, { t, x, y: y + 8 + lane * LANE });
      }
      const h = Math.max(1, lanes.length) * LANE + 12;
      rows.push({ cat: c, y, h });
      y += h;
    }
    return { placed, rows, height: y + 20, width: (1946 - X0) * PX + NODE_W };
  }, [me.techs.length, cats.join()]);
  // start centred on the present
  useEffect(() => {
    const w = wrap.current?.clientWidth ?? 1000;
    setCam({ x: -((v.date.y - X0) * PX * 0.8 - w * 0.4), y: 0, k: 0.8 });
  }, []);
  const byId = new Map(me.techs.map((t) => [t.id, t]));
  const onWheel = (e: WheelEvent) => {
    e.preventDefault();
    const rect = wrap.current!.getBoundingClientRect();
    const mx = e.clientX - rect.left, my = e.clientY - rect.top;
    const k = Math.max(0.35, Math.min(1.6, cam.k * Math.exp(-e.deltaY * 0.0015)));
    setCam({ k, x: mx - ((mx - cam.x) / cam.k) * k, y: my - ((my - cam.y) / cam.k) * k });
  };
  const eras = s.cat!.eras;
  const cur = me.research ? byId.get(me.research) : null;
  const progress = me.researchCost > 0 ? Math.min(1, me.researchProgress / me.researchCost) : 0;
  const months = cur ? Math.ceil((me.researchCost - me.researchProgress) / Math.max(0.1, me.acc.research)) : 0;
  const unlockName = (u: string | null) => (u ? unitDef(u)?.name ?? s.cat!.ships.find((x) => x.id === u)?.name ?? s.cat!.air.find((x) => x.id === u)?.name ?? u : null);
  const tip = (t: TechView) => {
    const reqs = t.req.map((r) => byId.get(r)?.name ?? r);
    const leads = me.techs.filter((o) => o.req.includes(t.id)).map((o) => o.name);
    return [
      `${t.name} (${t.year})`,
      t.desc,
      t.fx.length ? `Effects: ${t.fx.join(', ')}` : '',
      t.unlock ? `Unlocks: ${unlockName(t.unlock)}` : '',
      t.grants ? `Makes possible: ${t.grants}` : '',
      reqs.length ? `Requires: ${reqs.join(', ')}` : 'Requires nothing',
      leads.length ? `Leads to: ${leads.join(', ')}` : '',
      t.done ? '✓ Researched' : `Cost ${t.cost}${t.year > v.date.y ? ' (ahead of its time: dearer)' : ''} · about ${Math.ceil(t.cost / Math.max(0.1, me.acc.research))} months`,
      !t.done && t.can ? 'Click to research' : '',
    ].filter(Boolean).join('\n');
  };
  const edges: { d: string; cls: string }[] = [];
  for (const p of layout.placed.values()) {
    for (const r of p.t.req) {
      const q = layout.placed.get(r);
      if (!q) continue;
      const x1 = q.x + NODE_W, y1 = q.y + NODE_H / 2, x2 = p.x, y2 = p.y + NODE_H / 2;
      const mx = (x1 + x2) / 2;
      const cls = p.t.done ? 'done' : p.t.id === me.research ? 'current' : p.t.can ? 'open' : q.t.done ? 'half' : 'locked';
      edges.push({ d: `M${x1} ${y1} C${mx} ${y1} ${mx} ${y2} ${x2} ${y2}`, cls });
    }
  }
  const nowX = (v.date.y + (v.date.m - 1) / 12 - X0) * PX;
  return (
    <PanelShell title="Research" icon="research" wide flow={false} sub={`+${me.acc.research.toFixed(1)} a month · ${me.techs.filter((t) => t.done).length} of ${me.techs.length} known`}>
      <div class="rt-status">
        {cur ? (
          <>
            <span class="rt-cur">Researching <b>{cur.name}</b></span>
            <span class="rt-bar"><i style={{ width: `${progress * 100}%` }} /></span>
            <span class="muted">{Math.round(me.researchProgress)} / {Math.round(me.researchCost)} · about {months} month{months === 1 ? '' : 's'}</span>
            <button class="btn small ghost" onClick={() => act('research', { id: null })}>Stop</button>
          </>
        ) : <span class="alarm">Nothing is being researched — choose a glowing technology.</span>}
        <span class="rt-legend"><i class="lg done" />known <i class="lg open" />available <i class="lg locked" />locked</span>
      </div>
      <div class="rt-wrap" ref={wrap} onWheel={onWheel}
        onPointerDown={(e) => { drag.current = { x: e.clientX, y: e.clientY, cx: cam.x, cy: cam.y }; (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId); }}
        onPointerMove={(e) => { const d = drag.current; if (d) setCam({ ...cam, x: d.cx + e.clientX - d.x, y: d.cy + e.clientY - d.y }); }}
        onPointerUp={() => (drag.current = null)}>
        <div class="rt-canvas" style={{ transform: `translate(${cam.x}px, ${cam.y}px) scale(${cam.k})`, width: layout.width, height: layout.height }}>
          <svg class="rt-svg" width={layout.width} height={layout.height}>
            {eras.map((e, i) => {
              const x0 = (Math.max(X0, e.from) - X0) * PX, x1 = ((eras[i + 1]?.from ?? 1946) - X0) * PX;
              return <g><rect x={x0} y={0} width={x1 - x0} height={layout.height} class={`era e${i % 2}`} /><text x={x0 + 8} y={20} class="era-name">{e.name}</text></g>;
            })}
            {layout.rows.map((r) => <rect x={0} y={r.y} width={layout.width} height={r.h} class="lane" />)}
            {Array.from({ length: (1946 - 1890) / 5 + 1 }, (_, i) => 1890 + i * 5).map((y) => <text x={(y - X0) * PX} y={layout.height - 4} class="yr">{y}</text>)}
            <line x1={nowX} x2={nowX} y1={HEAD - 8} y2={layout.height - 16} class="now" />
            {edges.map((e) => <path d={e.d} class={`edge ${e.cls}`} />)}
          </svg>
          {layout.rows.map((r) => (
            <div class="rt-lane-label" style={{ top: r.y + 4 }}>
              <Icon name={CAT_ICON[r.cat] ?? 'research'} size={14} /> {s.cat!.techCategories.find((c) => c.id === r.cat)?.name}
            </div>
          ))}
          {[...layout.placed.values()].map(({ t, x, y }) => {
            const active = me.research === t.id;
            const cls = t.done ? 'done' : active ? 'current' : t.can ? 'open' : 'locked';
            return (
              <button class={`rt-node ${cls}`} style={{ left: x, top: y, width: NODE_W, height: NODE_H }} data-tip={tip(t)}
                onClick={(e) => { e.stopPropagation(); if (!t.done && (t.can || active)) act('research', { id: active ? null : t.id }); }}
                onPointerDown={(e) => e.stopPropagation()}>
                <span class="rn-icon"><Icon name={CAT_ICON[t.cat] ?? 'research'} size={15} /></span>
                <span class="rn-name">{t.name}</span>
                <span class="rn-year">{t.year}</span>
                {(t.unlock || t.grants) && <span class="rn-unlock" data-tip={`Unlocks: ${t.unlock ? unlockName(t.unlock) : t.grants}`}>★</span>}
                {active && <span class="rn-progress" style={{ width: `${progress * 100}%` }} />}
              </button>
            );
          })}
        </div>
      </div>
    </PanelShell>
  );
}
