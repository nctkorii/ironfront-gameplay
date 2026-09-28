import { useStore } from '../app/store';
import { resolvePending } from '../app/controller';
import { Icon } from './icons';
import { fmtDateLong } from '../game/util';
import { flagURL } from './flags';

const PIC: Record<string, [string, string]> = {
  war: ['wars', '#a8322a'],
  politics: ['politics', '#6b5aa8'],
  economy: ['economy', '#3f8a55'],
  diplomacy: ['diplomacy', '#3569b0'],
  revolution: ['flag', '#b8322a'],
  disaster: ['help', '#8a6a3a'],
  science: ['research', '#2e8aa8'],
  navy: ['navy', '#2f5a86'],
  crown: ['pp', '#b8952e'],
  peace: ['stability', '#5a8a6a'],
};

export function EventModal() {
  const s = useStore();
  const g = s.g!;
  const p = g.pending[0];
  if (!p || s.ui.screen !== 'game') return null;
  const picKey = p.data?.pic ?? (p.kind === 'peace_offer' ? 'peace' : p.kind === 'call_to_arms' ? 'war' : 'politics');
  const [icon, color] = PIC[picKey] ?? PIC.politics;
  const subject = p.data?.tag && g.nations[p.data.tag];
  return (
    <div class="modal-back event-back">
      <div class="modal event-modal">
        <div class="ev-pic" style={{ '--c': color } as any}>
          <div class="ev-emblem">
            <Icon name={icon} size={54} />
          </div>
          <div class="ev-date">{fmtDateLong(g.date)}</div>
          {subject && p.data?.news && <img class="flag ev-flag" src={flagURL(subject.flag, 90, 60)} />}
        </div>
        <div class="ev-body">
          <div class="ev-kind">{p.data?.news ? 'World news' : p.kind === 'event' ? 'Decision' : p.kind === 'peace_offer' ? 'Diplomacy' : p.kind === 'call_to_arms' ? 'Alliance' : 'Report'}</div>
          <div class="modal-title">{p.title}</div>
          <div class="ev-desc">
            {p.desc.split('\n').map((para) => (para.trim() ? <p>{para}</p> : null))}
          </div>
          <div class="ev-options">
            {p.options.map((o, i) => (
              <button class={`btn ev-opt ${i === 0 ? 'primary' : ''}`} onClick={() => resolvePending(p.id, i)} data-tip={o.tooltip}>
                {o.label}
                {o.tooltip && <span class="ev-tip">{o.tooltip}</span>}
              </button>
            ))}
          </div>
          {g.pending.length > 1 && <div class="ev-more">+{g.pending.length - 1} more waiting</div>}
        </div>
      </div>
    </div>
  );
}
