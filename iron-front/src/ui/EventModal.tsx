// Decisions and news: a telegram for matters of state, a newspaper front page for news from abroad.
import { store, useStore } from '../app/store';
import { resolvePending } from '../app/controller';
import { openNegotiation } from './panels/negotiation';
import { Icon } from './icons';
import { fmtDay } from './fmt';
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
  trade: ['trade', '#6a5a2a'],
  crown: ['star', '#7a6a2a'],
};

export function EventModal() {
  const s = useStore();
  const v = s.v!;
  // decisions and reports wait as tokens on the left edge; the window opens for the one the player clicks
  const p = s.ui.openPending != null ? v.pending.find((x) => x.id === s.ui.openPending) : null;
  if (!p || s.ui.screen !== 'game') return null;
  // proposals are answered at the negotiating table, the council's session in its chamber
  if (p.kind === 'Proposal' && s.ui.panel === 'diplomacy') return null;
  if (p.kind === 'Council' && s.ui.panel === 'council') return null;
  const proposal = p.kind === 'Proposal' ? v.proposals?.find((x) => x.id === p.ref) : null;
  const picKey = p.pic ?? (p.kind === 'PeaceOffer' ? 'peace' : p.kind === 'CallToArms' ? 'war' : p.kind === 'TradeOffer' ? 'trade' : p.kind === 'Election' ? 'politics' : 'politics');
  const [icon, color] = PIC[picKey] ?? PIC.politics;
  const subject = p.subject ? v.nations[p.subject] : null;
  const news = p.news;
  const kind = news ? 'News from abroad' : p.kind === 'Event' ? 'Most secret — decision required' : p.kind === 'PeaceOffer' || p.kind === 'Proposal' ? 'Diplomatic cable' : p.kind === 'CallToArms' ? 'Call to arms' : p.kind === 'TradeOffer' ? 'Trade proposal' : p.kind === 'Election' ? 'Election results' : p.kind === 'Council' ? 'The councils assemble' : 'Report';
  return (
    <div class="modal-back event-back" onClick={(e) => { if (e.target === e.currentTarget) store.set({ openPending: null }); }}>
      <div class={`modal ${news ? 'newspaper' : 'telegram'} event-modal`}>
        {news ? (
          <div class="np-mast">
            <div class="np-name">The World Dispatch</div>
            <div class="np-date">{fmtDay(v.date)} · Late edition</div>
          </div>
        ) : (
          <div class="tg-top" style={{ '--c': color } as any}>
            <span class="tg-emblem"><Icon name={icon} size={30} /></span>
            <span class="tg-kind">{kind}</span>
            <span class="tg-date">{fmtDay(v.date)}</span>
            {subject && <img class="flag tg-flag" src={flagURL(subject.flag, 60, 40)} alt="" />}
          </div>
        )}
        <div class="ev-title">{p.title}</div>
        <div class="ev-desc">{p.desc.split('\n').map((para) => (para.trim() ? <p>{para}</p> : null))}</div>
        {proposal && (
          <div class="ev-options">
            <button class="btn ev-opt primary" onClick={() => resolvePending(p.id, 0)}><span class="ev-opt-label">Accept</span></button>
            <button class="btn ev-opt" onClick={() => resolvePending(p.id, 1)}><span class="ev-opt-label">Reject</span></button>
            <button class="btn ev-opt" onClick={() => openNegotiation(proposal.from, proposal.id)}><span class="ev-opt-label">Review at the table…</span><span class="ev-tip">See how it weighs, or answer with a counter-proposal</span></button>
          </div>
        )}
        {p.kind === 'Council' && (
          <div class="ev-options">
            <button class="btn ev-opt primary" onClick={() => store.set({ panel: 'council' })}><span class="ev-opt-label">{p.options[0]?.label}</span></button>
            <button class="btn ev-opt" onClick={() => resolvePending(p.id, 1)}><span class="ev-opt-label">{p.options[1]?.label ?? 'Postpone'}</span></button>
          </div>
        )}
        <div class="ev-options" style={{ display: proposal || p.kind === 'Council' ? 'none' : undefined }}>
          {p.options.map((o, i) => (
            <button class={`btn ev-opt ${i === 0 ? 'primary' : ''}`} onClick={() => resolvePending(p.id, i)} data-tip={o.tooltip ?? undefined}>
              <span class="ev-opt-label">{o.label}</span>
              {o.tooltip && <span class="ev-tip">{o.tooltip}</span>}
            </button>
          ))}
        </div>
        {v.pending.length > 1 && <div class="ev-more">+{v.pending.length - 1} more waiting on the left</div>}
      </div>
    </div>
  );
}
