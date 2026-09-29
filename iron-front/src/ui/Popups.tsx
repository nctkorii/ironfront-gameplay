// Small windows over the map: the order menu at the cursor (merge / transfer / cancel, fleet and air missions) and the
// transfer of divisions between two corps that stand together.
import { useEffect } from 'preact/hooks';
import { store, useStore, provName } from '../app/store';
import { act, applyUpdate } from '../app/controller';
import { tryCall } from '../engine';
import type { FormationDetail, Update } from '../types';
import { Icon } from './icons';
import { Bar, useCall } from './common';
import { natoSvg } from './nato';

export function ContextMenuView() {
  const s = useStore();
  const m = s.ui.menu;
  useEffect(() => {
    if (!m) return;
    const close = (e: KeyboardEvent) => e.key === 'Escape' && store.set({ menu: null });
    window.addEventListener('keydown', close);
    return () => window.removeEventListener('keydown', close);
  }, [m]);
  if (!m) return null;
  const x = Math.min(m.x, window.innerWidth - 300), y = Math.min(m.y, window.innerHeight - 60 - m.items.length * 44);
  return (
    <>
      <div class="menu-back" onPointerDown={() => store.set({ menu: null })} onContextMenu={(e) => { e.preventDefault(); store.set({ menu: null }); }} />
      <div class="order-menu" style={{ left: x, top: y }}>
        <div class="om-title">{m.title}</div>
        {m.items.map((it) => (
          <button class="om-item" disabled={!!it.disabled} onClick={() => { store.set({ menu: null }); it.run(); }} data-tip={it.disabled ?? undefined}>
            <span class="om-label">{it.label}</span>
            {it.hint && <span class="om-hint">{it.disabled ?? it.hint}</span>}
          </button>
        ))}
      </div>
    </>
  );
}

/** Two corps standing together: move divisions from one to the other (a corps holds at most six). */
export function TransferDialog() {
  const s = useStore();
  const t = s.ui.transfer;
  const a = useCall<FormationDetail>(t ? 'formation' : null, { id: t?.a ?? 0 }, [t?.a, s.v?.day, s.version]);
  const b = useCall<FormationDetail>(t ? 'formation' : null, { id: t?.b ?? 0 }, [t?.b, s.v?.day, s.version]);
  if (!t) return null;
  const close = () => store.set({ transfer: null });
  const move = async (ids: number[], into: number) => {
    const res = await tryCall<{ view: Update }>('transfer', { units: ids, into });
    if (!res.ok) { store.toast(res.error ?? 'Cannot transfer', 'bad'); return; }
    applyUpdate(res.data.view);
    store.bump();
  };
  const col = (f: FormationDetail | null, other: FormationDetail | null) => (
    <div class="tr-col">
      <div class="tr-head">{f?.name ?? '…'} <span class="muted">({f?.divisions?.length ?? 0}/6)</span></div>
      {(f?.divisions ?? []).map((d) => (
        <button class="tr-row" disabled={!other} onClick={() => other && move([d.id], other.id)} data-tip={`Move to the ${other?.name}`}>
          <span dangerouslySetInnerHTML={{ __html: natoSvg(d.type) }} />
          <span class="tr-name">{d.name}</span>
          <Bar value={d.str} />
          <Icon name={f === a ? 'march' : 'undo'} size={14} />
        </button>
      ))}
    </div>
  );
  return (
    <div class="modal-back soft">
      <div class="modal transfer">
        <div class="tg-head">Reorganise the corps at {provName(t.prov)}</div>
        <div class="tr-cols">
          {col(a, b)}
          {col(b, a)}
        </div>
        <div class="tr-actions">
          {a && b && <button class="btn" onClick={() => act('merge', { units: (a.divisions ?? []).map((d) => d.id), into: b.id }, 'The two corps are merged.').then(close)}>Merge all into {b.name}</button>}
          <button class="btn primary" onClick={close}>Done</button>
        </div>
      </div>
    </div>
  );
}
