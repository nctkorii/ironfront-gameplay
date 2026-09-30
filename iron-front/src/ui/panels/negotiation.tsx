// The negotiating table. Every agreement is a proposal the other government reviews: pick a country (right), put
// clauses on the table from the categories (left) — what we give, what both sides sign, what they give — and see how
// they are likely to answer and why (what rests on their private deliberations stays hidden without political
// intelligence from our agents). Proposals addressed to us are reviewed here too: accept, reject or counter.
import { useEffect, useMemo, useState } from 'preact/hooks';
import { store, useStore, provName, type DraftItem } from '../../app/store';
import { act, applyUpdate } from '../../app/controller';
import { call, tryCall } from '../../engine';
import type { AssessmentView, DealOption, DealOptions, NationDetail, ProposalView, Tag, Update } from '../../types';
import { flagURL } from '../flags';
import { Icon } from '../icons';
import { money, plural, signed } from '../fmt';
import { PagedList, useCall } from '../common';

const CATEGORIES: { id: string; label: string; kinds: string[] }[] = [
  { id: 'relations', label: 'Relations & treaties', kinds: ['Goodwill', 'NonAggression', 'Alliance', 'Guarantee', 'MilitaryAccess', 'IntelSharing'] },
  { id: 'economy', label: 'Money', kinds: ['Payment', 'Tribute'] },
  { id: 'influence', label: 'Influence', kinds: ['Sphere', 'JoinCoalition', 'Subject'] },
  { id: 'war', label: 'War & peace', kinds: ['Ceasefire', 'Armistice', 'WhitePeace', 'Surrender'] },
  { id: 'territory', label: 'Territory', kinds: ['CedeProvince', 'Restore', 'Release'] },
  { id: 'settlement', label: 'Settlement terms', kinds: ['Reparations', 'Demilitarize', 'Occupation', 'GovernmentChange', 'Annex'] },
];

const UNILATERAL: { id: string; label: string; tip: string }[] = [
  { id: 'Justify', label: 'Justify a war goal', tip: 'Build a pretext over some months, so we can attack without disgrace' },
  { id: 'War', label: 'Declare war', tip: 'Without a war goal: stability and reputation suffer' },
  { id: 'Denounce', label: 'Denounce', tip: '−25 relations, +3 war support' },
  { id: 'RevokeGuarantee', label: 'Revoke our guarantee', tip: 'End our guarantee of their independence' },
  { id: 'RevokeIntel', label: 'Stop sharing troop positions', tip: 'Our divisions disappear from their maps' },
  { id: 'LeaveFaction', label: 'Leave our alliance', tip: 'Quit the alliance we share with them' },
];

function relWord(r: number) {
  return r >= 75 ? 'Allied' : r >= 40 ? 'Friendly' : r >= 10 ? 'Cordial' : r > -10 ? 'Neutral' : r > -40 ? 'Cool' : r > -75 ? 'Hostile' : 'Enemies';
}

function toDraft(o: DealOption | ProposalView['items'][number], me: Tag): DraftItem {
  const giver = (o as DealOption).giver ?? ((o as any).giver === me ? 'me' : 'them');
  return { kind: o.kind, giver: giver === 'me' || giver === me ? 'me' : 'them', prov: o.prov, tag: o.tag, value: o.value, months: o.months, provs: o.provs, text: o.text, mutual: o.mutual };
}

export function NegotiationPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const neg = s.ui.negotiation;
  const [filter, setFilter] = useState<'all' | 'near' | 'war' | 'majors' | 'friends'>('all');
  const [cat, setCat] = useState('relations');
  const [search, setSearch] = useState('');
  const partner = neg.partner ?? s.ui.diploTarget ?? null;
  const review = neg.review ? v.proposals?.find((p) => p.id === neg.review) ?? null : null;
  const reviewPartner = review ? (review.from === me ? review.to : review.from) : null;
  const who = reviewPartner ?? partner;
  const opts = useCall<DealOptions>(who ? 'dealOptions' : null, { partner: who }, [who, v.day, v.proposals?.length]);
  const detail = useCall<NationDetail>(who ? 'nation' : null, { tag: who }, [who, v.day]);
  const set = (p: Partial<typeof neg>) => store.set({ negotiation: { ...neg, ...p } });
  // reviewing a proposal: its clauses go on the table
  useEffect(() => {
    if (review) store.set({ negotiation: { ...neg, partner: reviewPartner, items: review.items.map((i) => toDraft(i, me)), type: review.type } });
  }, [review?.id]);
  const items = neg.items;
  const [assess, setAssess] = useState<{ error: string | null; itemErrors: (string | null)[]; assessment: AssessmentView } | null>(null);
  const payload = useMemo(() => ({ partner: who, type: neg.type, items: items.map((i) => ({ kind: i.kind, giver: i.giver, receiver: i.giver === 'me' ? 'them' : 'me', prov: i.prov, tag: i.tag, value: i.value, months: i.months, provs: i.provs })) }), [who, items, neg.type]);
  useEffect(() => {
    if (!who || !items.length || (review && review.from !== me)) { setAssess(null); return; }
    let live = true;
    const t = setTimeout(() => call<any>('dealEvaluate', payload).then((r) => live && setAssess(r)), 120);
    return () => { live = false; clearTimeout(t); };
  }, [JSON.stringify(payload), review?.id]);

  const nations = Object.values(v.nations).filter((n) => n.alive && n.tag !== me && (!search || n.name.toLowerCase().includes(search.toLowerCase())));
  const neighbours = useMemo(() => {
    const out = new Set<Tag>();
    const map = store.map!;
    for (let id = 1; id < v.prov.length; id++) {
      if (v.prov[id]?.[0] !== me) continue;
      for (const nb of map.provinces[id]?.neighbors ?? []) { const o = v.prov[nb]?.[0]; if (o && o !== me) out.add(o); }
    }
    return out;
  }, [v.turn]);
  const atWarWith = (t: Tag) => v.wars.some((w) => (w.attackers.includes(me) && w.defenders.includes(t)) || (w.defenders.includes(me) && w.attackers.includes(t)));
  const list = nations.filter((n) => filter === 'all' || (filter === 'near' && neighbours.has(n.tag)) || (filter === 'war' && atWarWith(n.tag)) || (filter === 'majors' && n.major) || (filter === 'friends' && (v.rel?.[n.tag] ?? 0) >= 40))
    .sort((a, b) => Number(atWarWith(b.tag)) - Number(atWarWith(a.tag)) || Number(b.major) - Number(a.major) || (v.rel?.[b.tag] ?? 0) - (v.rel?.[a.tag] ?? 0));
  const pendingFrom = (t: Tag) => (v.proposals ?? []).filter((p) => p.from === t && p.to === me && p.status === 'Pending').length;

  const add = (o: DealOption) => {
    if (o.err) return;
    const key = (i: DraftItem) => `${i.kind}|${i.giver}|${i.prov}|${i.tag}`;
    const d = toDraft(o, me);
    if (items.some((i) => key(i) === key(d))) return;
    set({ items: [...items, d], review: review && review.from !== me ? neg.review : null });
  };
  const remove = (k: number) => set({ items: items.filter((_, i) => i !== k) });
  const setValue = (k: number, value: number) => set({ items: items.map((it, i) => (i === k ? { ...it, value } : it)) });

  const send = async () => {
    const res = await tryCall<{ status: string; counter: ProposalView | null; view: Update }>(review && review.to === me ? 'proposalAnswer' : 'propose', { ...payload, answer: 'counter', id: review?.id });
    if (!res.ok) { store.toast(res.error ?? 'They will not even consider it.', 'bad'); return; }
    applyUpdate(res.data.view);
    const st = res.data.status;
    if (res.data.counter) { store.toast(`${v.nations[who!]?.name} makes a counter-proposal.`, 'info'); set({ review: res.data.counter.id, items: [] }); return; }
    store.toast(st === 'Accepted' ? `${v.nations[who!]?.name} accepts. The treaty is signed.` : st === 'Pending' ? 'Proposal sent.' : `${v.nations[who!]?.name} rejects the proposal.`, st === 'Accepted' ? 'good' : st === 'Pending' ? 'info' : 'bad');
    if (st === 'Accepted') set({ items: [], review: null });
  };
  const answer = async (a: 'accept' | 'reject') => {
    if (!review) return;
    const res = await tryCall<{ view: Update }>('proposalAnswer', { id: review.id, answer: a });
    if (!res.ok) { store.toast(res.error ?? 'No longer possible.', 'bad'); return; }
    applyUpdate(res.data.view);
    store.toast(a === 'accept' ? 'Signed.' : 'Rejected.', a === 'accept' ? 'good' : 'info');
    set({ review: null, items: [] });
  };

  const n = who ? v.nations[who] : null;
  const war = opts?.war;
  const giveMe = items.map((it, k) => ({ it, k })).filter((x) => !x.it.mutual && x.it.giver === 'me');
  const common = items.map((it, k) => ({ it, k })).filter((x) => x.it.mutual);
  const giveThem = items.map((it, k) => ({ it, k })).filter((x) => !x.it.mutual && x.it.giver === 'them');
  const reviewingIncoming = !!review && review.to === me;
  const catOpts = (opts?.options ?? []).filter((o) => CATEGORIES.find((c) => c.id === cat)?.kinds.includes(o.kind));

  const row = ({ it, k }: { it: DraftItem; k: number }) => (
    <div class={`deal-item ${assess?.itemErrors?.[k] ? 'bad' : ''}`} data-tip={assess?.itemErrors?.[k] ?? undefined}>
      <span class="di-text">{it.text}</span>
      {(it.kind === 'Payment') && <input type="number" class="di-num" value={Math.round(it.value)} step={100000} onChange={(e) => setValue(k, +(e.target as HTMLInputElement).value)} />}
      {(it.kind === 'Tribute' || it.kind === 'Reparations') && <select class="di-num" value={it.value} onChange={(e) => setValue(k, +(e.target as HTMLSelectElement).value)}>{[0.03, 0.05, 0.08, 0.1, 0.15, 0.2, 0.3].map((x) => <option value={x}>{Math.round(x * 100)}%</option>)}</select>}
      {(it.kind === 'Ceasefire') && <select class="di-num" value={it.value} onChange={(e) => setValue(k, +(e.target as HTMLSelectElement).value)}>{[14, 30, 60, 90].map((x) => <option value={x}>{x} days</option>)}</select>}
      {!reviewingIncoming && <button class="di-x" onClick={() => remove(k)} aria-label="Remove">×</button>}
    </div>
  );

  return (
    <div class="negotiation">
      <div class="ng-head">
        <span class="dh-icon"><Icon name="diplomacy" size={22} /></span>
        <div class="dh-titles">
          <span class="dh-title">{review ? review.title : 'Diplomacy'}</span>
          <span class="dh-sub">{n ? `${n.name} · ${s.cat?.govNames[n.gov] ?? n.gov} · relations ${signed(v.rel?.[n.tag] ?? 0, 0)} (${relWord(v.rel?.[n.tag] ?? 0)})` : 'Choose a country to negotiate with'}</span>
        </div>
        <button class="dh-close" onClick={() => store.set({ panel: null, negotiation: { partner: null, items: [], review: null, type: 'Treaty' } })} aria-label="Close"><Icon name="close" size={16} /></button>
      </div>
      <div class="ng-body">
        {/* clause categories */}
        <div class="ng-left">
          <div class="ng-cats">
            {CATEGORIES.map((c) => (
              <button class={`ng-cat ${cat === c.id ? 'on' : ''}`} onClick={() => setCat(c.id)}>{c.label}</button>
            ))}
          </div>
          <div class="ng-options">
            {!who && <div class="muted">Pick a country on the right.</div>}
            {who && !opts && <div class="muted">Consulting the Foreign Office…</div>}
            {catOpts.length === 0 && opts && <div class="muted small">Nothing of this kind can be put to {n?.name} now.</div>}
            {catOpts.map((o) => (
              <button class={`ng-opt ${o.err ? 'off' : ''} ${o.giver}`} disabled={!!o.err || reviewingIncoming} onClick={() => add(o)} data-tip={o.err ? `Not possible: ${o.err}` : `Add to the table: ${o.text}`}>
                <span class="ng-side">{o.mutual ? '⇄' : o.giver === 'me' ? '→' : '←'}</span>
                <span>{o.text}</span>
                {o.err && <span class="ng-err">{o.err}</span>}
              </button>
            ))}
          </div>
        </div>
        {/* the table */}
        <div class="ng-table">
          <div class="ng-parties">
            <div class="ng-party"><img src={flagURL(v.nations[me].flag, 60, 40)} alt="" /><b>{v.nations[me].name}</b></div>
            {war && <div class="ng-war" data-tip="War score from our side: occupation and battles">⚔ {war.name} · score {signed(war.score, 0)}{war.armistice ? ' · armistice' : war.ceasefire ? ` · ceasefire ${war.ceasefire}d` : ''}</div>}
            {n && <div class="ng-party"><img src={flagURL(n.flag, 60, 40)} alt="" /><b>{n.name}</b></div>}
          </div>
          <div class="ng-cols">
            <div class="ng-col"><div class="ng-col-h">{reviewingIncoming ? 'They ask of us' : 'We give'}</div>{giveMe.map(row)}</div>
            <div class="ng-col common"><div class="ng-col-h">Common</div>{common.map(row)}</div>
            <div class="ng-col"><div class="ng-col-h">{reviewingIncoming ? 'They offer' : 'They give'}</div>{giveThem.map(row)}</div>
          </div>
          {assess && !reviewingIncoming && <Acceptance a={assess.assessment} err={assess.error} name={n?.name ?? ''} />}
          {reviewingIncoming && <div class="ng-review-note">Review the proposal of {v.nations[review!.from]?.name}. Change the clauses and send it back as a counter-proposal, or answer as it stands.</div>}
          <div class="ng-actions">
            {reviewingIncoming ? (
              <>
                <button class="btn primary" onClick={() => answer('accept')}>Accept</button>
                <button class="btn" onClick={() => answer('reject')}>Reject</button>
                <button class="btn" onClick={() => set({ review: null })} data-tip="Edit the clauses on the table and propose them instead">Counter…</button>
              </>
            ) : (
              <>
                <button class="btn primary" disabled={!who || !items.length || !!assess?.error} onClick={send} data-tip={assess?.error ?? 'Send the proposal'}>Propose</button>
                <button class="btn" disabled={!items.length} onClick={() => set({ items: [] })}>Clear</button>
                <button class="btn ghost" onClick={() => store.set({ panel: null })}>Cancel</button>
              </>
            )}
          </div>
          {opts && opts.open.length > 0 && (
            <div class="ng-open">
              <div class="ng-sec">On the table</div>
              {opts.open.map((p) => (
                <button class={`ng-prop ${review?.id === p.id ? 'on' : ''}`} onClick={() => set({ review: p.id })}>
                  <b>{p.title}</b> <span class="muted">({p.items.length} clauses{p.to === me ? ', awaiting our answer' : ', awaiting theirs'})</span>
                </button>
              ))}
            </div>
          )}
          <div class="ng-history">
            <div class="ng-sec">Previously signed</div>
            {opts && opts.treaties.length === 0 && <div class="muted small">No treaties with {n?.name} yet.</div>}
            {opts?.treaties.map((t) => (
              <div class={`ng-treaty ${t.broken ? 'broken' : ''}`} data-tip={t.items.join('\n')}>
                <span class="t-date">{t.date.m}/{t.date.y}</span>
                <span class="t-name">{t.name}</span>
                {t.broken && <span class="t-broken">broken</span>}
              </div>
            ))}
          </div>
          {n && detail && (
            <div class="ng-unilateral">
              <div class="ng-sec">Without asking them</div>
              {UNILATERAL.map((a) => {
                const err = detail.actions[a.id];
                // cancellations only where there is something to cancel
                if (err === undefined || (err && !['Justify', 'War', 'Denounce'].includes(a.id))) return null;
                return (
                  <button class={`btn small ${a.id === 'War' ? 'danger' : 'ghost'}`} disabled={!!err} onClick={() => a.id !== 'War' || confirm(`Declare war on ${n.name}?`) ? act('unilateral', { target: n.tag, action: a.id }) : null} data-tip={`${a.tip}${err ? `\n⚠ ${err}` : ''}`}>{a.label}</button>
                );
              })}
            </div>
          )}
        </div>
        {/* the countries */}
        <div class="ng-right">
          <input class="ng-search" placeholder="Search…" value={search} onInput={(e) => setSearch((e.target as HTMLInputElement).value)} />
          <div class="ng-filters">
            {(['all', 'near', 'war', 'majors', 'friends'] as const).map((f) => (
              <button class={`chip ${filter === f ? 'on' : ''}`} onClick={() => setFilter(f)}>{{ all: 'All', near: 'Neighbours', war: 'At war', majors: 'Powers', friends: 'Friends' }[f]}</button>
            ))}
          </div>
          <PagedList class="ng-countries">
            {list.map((c) => {
              const r = v.rel?.[c.tag] ?? 0;
              const pend = pendingFrom(c.tag);
              return (
                <button class={`ng-country ${who === c.tag ? 'on' : ''}`} onClick={() => store.set({ negotiation: { partner: c.tag, items: [], review: null, type: 'Treaty' }, diploTarget: c.tag })}>
                  <img src={flagURL(c.flag, 36, 24)} alt="" />
                  <span class="nc-name">{c.name}</span>
                  {atWarWith(c.tag) && <span class="nc-badge war" data-tip="At war">⚔</span>}
                  {c.overlord && <span class="nc-badge" data-tip={`${c.subject} of ${v.nations[c.overlord]?.name}`}>◐</span>}
                  {pend > 0 && <span class="nc-badge pend" data-tip={`${plural(pend, 'proposal')} awaiting our answer`}>{pend}</span>}
                  <span class={`nc-rel ${r >= 10 ? 'pos' : r <= -10 ? 'neg' : ''}`}>{signed(r, 0)}</span>
                </button>
              );
            })}
          </PagedList>
          {detail && n && (
            <div class="ng-dossier">
              <div class="kv"><span>Army</span><b>{detail.divisions >= 0 ? `${detail.divisions} divisions` : 'unknown'}</b></div>
              <div class="kv"><span>Output</span><b>{money(detail.gdp)}/yr</b></div>
              <div class="kv"><span>Aggressive expansion</span><b class={detail.infamy >= 50 ? 'bad' : ''}>{detail.infamy}</b></div>
              {detail.overlord && <div class="kv"><span>Subject of</span><b>{v.nations[detail.overlord]?.name}</b></div>}
              {detail.subjects.length > 0 && <div class="kv"><span>Subjects</span><b>{detail.subjects.map((x) => v.nations[x.tag]?.name).join(', ')}</b></div>}
              {detail.coalition && <div class="kv"><span>Coalition against them</span><b>{detail.coalition.length} nations</b></div>}
              <div class="kv"><span>Their intentions</span><b class={detail.polIntel ? 'good' : ''}>{detail.polIntel ? 'known (agents)' : 'hidden'}</b></div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

/** How they will answer, and why (hidden considerations shown as such). */
function Acceptance({ a, err, name }: { a: AssessmentView; err: string | null; name: string }) {
  const tone = a.accept === true || (a.accept === null && a.known >= 25) ? 'good' : a.accept === false || a.known < -15 ? 'bad' : 'even';
  return (
    <div class={`acceptance ${tone}`}>
      {err && <div class="note bad">{err}</div>}
      <div class="acc-top">
        <span class={`acc-stamp ${tone}`}>{a.verdict}</span>
        <span class="acc-score" data-tip="The sum of their considerations: they accept at zero or above">{a.score != null ? signed(a.score, 0) : `${signed(a.known, 0)} + ?`}</span>
      </div>
      <div class="acc-factors">
        {a.factors.map((f) => (
          <div class={`acc-f ${f.value == null ? 'hidden' : f.value >= 0 ? 'pos' : 'neg'}`} data-tip={f.private && f.value == null ? `${name}'s private deliberations: without political intelligence (an agent placed in their government) we cannot tell how this weighs.` : undefined}>
            <span>{f.label}</span>
            <b>{f.value == null ? '?' : signed(f.value, 0)}</b>
          </div>
        ))}
        {a.hidden > 0 && <div class="acc-note">{plural(a.hidden, 'consideration')} hidden — send an agent for political intelligence to see their true position.</div>}
      </div>
    </div>
  );
}

export function openNegotiation(tag: Tag | null, review: number | null = null) {
  store.set({ panel: 'diplomacy', negotiation: { partner: tag, items: [], review, type: 'Treaty' }, diploTarget: tag });
}

export { provName };
