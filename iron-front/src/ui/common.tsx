// Building blocks shared by the panels: the dossier frame, figures, meters, bars and the async data hook.
import { useEffect, useState } from 'preact/hooks';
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

/** A panel opened from the command rail: a dossier with a stencilled title. */
export function PanelShell({ title, icon, children, wide, sub }: { title: string; icon: string; children: any; wide?: boolean; sub?: string }) {
  useStore();
  return (
    <div class={`dossier ${wide ? 'wide' : ''}`}>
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
      <div class="dossier-body">{children}</div>
    </div>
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
