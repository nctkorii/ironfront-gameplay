import { useStore } from '../app/store';
import { resolvePending } from '../app/controller';
import { Icon } from './icons';
import { fmtMonth } from './fmt';
import { flagURL } from './flags';

const PIC: Record<string, [string, string]> = {
  war: ['wars', '#8e2f28'],
  politics: ['politics', '#5a4a7a'],
  economy: ['money', '#3f6a45'],
  diplomacy: ['diplomacy', '#35609a'],
  revolution: ['flag', '#a8322a'],
  disaster: ['help', '#7a5a3a'],
  science: ['research', '#2e7a98'],
  navy: ['navy', '#2f4a76'],
  industry: ['industry', '#6a5a4a'],
  peace: ['stability', '#4a7a5a'],
};

export function EventModal() {
  const s = useStore();
  const v = s.v!;
  const p = v.pending[0];
  if (!p || s.ui.screen !== 'game') return null;
  const picKey = p.pic ?? (p.kind === 'PeaceOffer' ? 'peace' : p.kind === 'CallToArms' ? 'war' : p.eventId === 'disaster' ? 'disaster' : 'politics');
  const [icon, color] = PIC[picKey] ?? PIC.politics;
  const subject = p.subject ? v.nations[p.subject] : null;
  return (
    <div class="modal-back event-back">
      <div class="modal event-modal">
        <div class="ev-pic" style={{ '--c': color } as any}>
          <div class="ev-emblem">
            <Icon name={icon} size={54} />
          </div>
          <div class="ev-date">{fmtMonth(v.date)}</div>
          {subject && <img class="flag ev-flag" src={flagURL(subject.flag, 90, 60)} />}
        </div>
        <div class="ev-body">
          <div class="ev-kind">{p.news ? 'News from abroad' : p.kind === 'Event' ? 'Decision' : p.kind === 'PeaceOffer' ? 'Diplomacy' : p.kind === 'CallToArms' ? 'Alliance' : 'Report'}</div>
          <div class="modal-title">{p.title}</div>
          <div class="ev-desc">{p.desc.split('\n').map((para) => (para.trim() ? <p>{para}</p> : null))}</div>
          <div class="ev-options">
            {p.options.map((o, i) => (
              <button class={`btn ev-opt ${i === 0 ? 'primary' : ''}`} onClick={() => resolvePending(p.id, i)} data-tip={o.tooltip ?? undefined}>
                {o.label}
                {o.tooltip && <span class="ev-tip">{o.tooltip}</span>}
              </button>
            ))}
          </div>
          {v.pending.length > 1 && <div class="ev-more">+{v.pending.length - 1} more waiting</div>}
        </div>
      </div>
    </div>
  );
}
