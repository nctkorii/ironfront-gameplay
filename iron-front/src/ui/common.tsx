// Building blocks shared by the panels: the dossier frame, figures, meters, bars and the async data hook.
import { useEffect, useLayoutEffect, useRef, useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { toggleRoads } from '../app/controller';
import { call } from '../engine';
import { Icon } from './icons';
import { signed } from './fmt';

/** Fetch from the engine whenever `deps` change; `null` while waiting. */
export function useCall<T>(method: string | null, args: object, deps: unknown[]): T | null {
  const [data, setData] = useState<T | null>(null);
  useEffect(() => {
    if (!method) {
      setData(null);
      return;
    }
    let live = true;
    call<T>(method, args)
      .then((d) => live && setData(d))
      .catch((e) => console.error(method, e));
    return () => {
      live = false;
    };
  }, deps);
  return data;
}

/**
 * A panel opened from the command bar: a dossier with a stencilled title. Its contents never scroll: they flow into
 * columns the width of the dossier's own, the dossier widening to take as many as the screen allows; what still does
 * not fit turns over like the leaves of a file (the arrows, the dots or the mouse wheel).
 * `flow={false}` keeps a panel that lays itself out (the research tree, the negotiation table) as it is.
 */
// (the department windows scroll down, as in HOI4: laid out in side-by-side pages, tall blocks that could not be split
// jumped to the next page and left holes; `flow` keeps that layout for anyone who asks for it)
export function PanelShell({ title, icon, children, wide, sub, flow = false }: { title: string; icon: string; children: any; wide?: boolean; sub?: string; flow?: boolean }) {
  useStore();
  const box = useRef<HTMLDivElement>(null);
  const body = useRef<HTMLDivElement>(null);
  const [lay, setLay] = useState({ cols: 1, per: 1, page: 0 });
  const colW = wide ? 768 : 428, gap = 28;
  useLayoutEffect(() => {
    if (!flow) return;
    const measure = () => {
      const b = body.current, d = box.current;
      if (!b || !d) return;
      const left = d.getBoundingClientRect().left;
      // columns side by side up to the screen's right edge (leaving the globe's corner its room)
      const room = window.innerWidth - left - 24 - 34;
      const fit = Math.max(1, Math.floor((room + gap) / (colW + gap)));
      const cols = Math.max(1, Math.round((b.scrollWidth + gap) / (colW + gap)));
      const per = Math.min(fit, cols);
      setLay((l) => (l.cols === cols && l.per === per ? l : { cols, per, page: Math.min(l.page, Math.ceil(cols / per) - 1) }));
    };
    measure();
    const ro = new ResizeObserver(measure);
    if (body.current) {
      ro.observe(body.current);
      for (const c of Array.from(body.current.children)) ro.observe(c);
    }
    window.addEventListener('resize', measure);
    return () => { ro.disconnect(); window.removeEventListener('resize', measure); };
  });
  const pages = Math.max(1, Math.ceil(lay.cols / lay.per));
  const page = Math.min(lay.page, pages - 1);
  useEffect(() => {
    body.current?.scrollTo({ left: page * lay.per * (colW + gap), behavior: 'smooth' });
  }, [page, lay.per]);
  const turn = (d: number) => setLay((l) => ({ ...l, page: Math.max(0, Math.min(pages - 1, l.page + d)) }));
  const width = flow ? lay.per * colW + (lay.per - 1) * gap + 34 : undefined;
  return (
    <div class={`dossier ${wide ? 'wide' : ''} ${flow ? 'paged' : ''}`} ref={box} style={width ? { width: `${width}px` } : undefined}>
      <div class="dossier-head">
        <span class="dh-icon"><Icon name={icon} size={20} /></span>
        <div class="dh-titles">
          <span class="dh-title">{title}</span>
          {sub && <span class="dh-sub">{sub}</span>}
        </div>
        <button class="dh-close" onClick={() => (store.ui.panel === 'roads' ? toggleRoads(false) : store.set({ panel: null }))} aria-label="Close">
          <Icon name="close" size={16} />
        </button>
      </div>
      <div
        class="dossier-body"
        ref={body}
        style={flow ? { columnWidth: `${colW}px`, columnGap: `${gap}px` } : undefined}
        onWheel={flow && pages > 1 ? (e) => { if (Math.abs(e.deltaY) > 8 && !(e.target as HTMLElement).closest('.scroll-own')) { e.preventDefault(); turn(Math.sign(e.deltaY)); } } : undefined}
      >
        {children}
      </div>
      {flow && pages > 1 && (
        <div class="dossier-pager">
          <button disabled={page === 0} onClick={() => turn(-1)} aria-label="Previous page"><Icon name="chevL" size={14} /></button>
          {Array.from({ length: pages }, (_, i) => <button class={`dp-dot ${i === page ? 'on' : ''}`} onClick={() => setLay((l) => ({ ...l, page: i }))} aria-label={`Page ${i + 1}`} />)}
          <button disabled={page === pages - 1} onClick={() => turn(1)} aria-label="Next page"><Icon name="chevR" size={14} /></button>
          <span class="dp-count">{page + 1} / {pages}</span>
        </div>
      )}
    </div>
  );
}

/**
 * A list that turns pages instead of scrolling: its rows run down one column the width of the list, then on into the
 * next, one column shown at a time (the arrows, or the mouse wheel over it).
 */
export function PagedList({ class: cls, children }: { class?: string; children: any }) {
  const ref = useRef<HTMLDivElement>(null);
  const [st, setSt] = useState({ page: 0, pages: 1 });
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    const measure = () => {
      const pages = Math.max(1, Math.round(el.scrollWidth / Math.max(1, el.clientWidth)));
      setSt((s) => (s.pages === pages ? s : { pages, page: Math.min(s.page, pages - 1) }));
    };
    measure();
    const ro = new ResizeObserver(measure);
    ro.observe(el);
    return () => ro.disconnect();
  });
  useEffect(() => { ref.current?.scrollTo({ left: st.page * (ref.current?.clientWidth ?? 0), behavior: 'smooth' }); }, [st.page]);
  const turn = (d: number) => setSt((s) => ({ ...s, page: Math.max(0, Math.min(s.pages - 1, s.page + d)) }));
  return (
    <>
      <div class={`paged-list ${cls ?? ''}`} ref={ref} onWheel={(e) => { if (st.pages > 1 && Math.abs(e.deltaY) > 8) { e.preventDefault(); e.stopPropagation(); turn(Math.sign(e.deltaY)); } }}>
        {children}
      </div>
      {st.pages > 1 && (
        <div class="dossier-pager small">
          <button disabled={st.page === 0} onClick={() => turn(-1)} aria-label="Previous page"><Icon name="chevL" size={12} /></button>
          <span class="dp-count">{st.page + 1} / {st.pages}</span>
          <button disabled={st.page === st.pages - 1} onClick={() => turn(1)} aria-label="Next page"><Icon name="chevR" size={12} /></button>
        </div>
      )}
    </>
  );
}

export function Section({ title, extra, children }: { title: string; extra?: any; children?: any }) {
  return (
    <div class="section">
      <div class="section-title">
        <span>{title}</span>
        {extra && <span class="st-extra">{extra}</span>}
      </div>
      {children}
    </div>
  );
}

/** A labelled figure. */
export function Stat({ label, value, icon, tone, tip, big }: { label: string; value: string; icon?: string; tone?: 'good' | 'bad' | 'warn'; tip?: string; big?: boolean }) {
  return (
    <div class={`stat ${tone ?? ''} ${big ? 'big' : ''}`} data-tip={tip}>
      {icon && <Icon name={icon} size={big ? 22 : 16} />}
      <div class="stat-body">
        <div class="stat-l">{label}</div>
        <div class="stat-v">{value}</div>
      </div>
    </div>
  );
}

export function KV({ k, v, tone, tip }: { k: string; v: string; tone?: 'good' | 'bad'; tip?: string }) {
  return (
    <div class="kv" data-tip={tip}>
      <span>{k}</span>
      <b class={tone ?? ''}>{v}</b>
    </div>
  );
}

export function Bar({ value, max = 100, tone, label }: { value: number; max?: number; tone?: string; label?: string }) {
  const f = Math.max(0, Math.min(1, value / Math.max(1e-9, max)));
  const c = tone ?? (f > 0.66 ? 'var(--ok)' : f > 0.33 ? 'var(--warn)' : 'var(--alarm)');
  return (
    <span class="bar" aria-label={label}>
      <i style={{ width: `${f * 100}%`, background: c }} />
    </span>
  );
}

/** A gauge with the value, where it is heading, and the reasons (in the tooltip). */
export function Meter({ label, value, target, rows, icon }: { label: string; value: number; target: number; rows: [string, number][]; icon: string }) {
  return (
    <div class="meter" data-tip={[`${label} → ${target.toFixed(0)}%`, ...rows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n')}>
      <div class="meter-top">
        <Icon name={icon} size={16} />
        <span class="meter-l">{label}</span>
        <span class="meter-v">{value.toFixed(0)}%</span>
      </div>
      <div class="meter-bar">
        <i style={{ width: `${value}%`, background: value > 60 ? 'var(--ok)' : value > 30 ? 'var(--warn)' : 'var(--alarm)' }} />
        <em style={{ left: `${target}%` }} />
      </div>
      <div class="meter-hint">{target > value + 0.5 ? '▲ rising' : target < value - 0.5 ? '▼ falling' : 'steady'} to {target.toFixed(0)}%</div>
    </div>
  );
}

export function Empty({ children }: { children: any }) {
  return <div class="empty">{children}</div>;
}

export function Tabs<T extends string>({ value, options, onChange }: { value: T; options: { id: T; label: string; icon?: string; tip?: string }[]; onChange: (v: T) => void }) {
  return (
    <div class="tabs">
      {options.map((o) => (
        <button class={`tab ${value === o.id ? 'on' : ''}`} onClick={() => onChange(o.id)} data-tip={o.tip}>
          {o.icon && <Icon name={o.icon} size={15} />}
          {o.label}
        </button>
      ))}
    </div>
  );
}
