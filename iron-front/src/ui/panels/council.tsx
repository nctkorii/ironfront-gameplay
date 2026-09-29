// The council chamber: the country's own institutions (a president and two houses of Congress, a cabinet answerable
// to the Commons, a Kaiser with a Bundesrat and a Reichstag, a Tsar and his ministers, a Politburo…), who sits in
// them and what they favour; the policies the government can lay before them, with how each institution would vote;
// and, once a year, the session itself.
import { useState } from 'preact/hooks';
import { store, useStore } from '../../app/store';
import { applyUpdate } from '../../app/controller';
import { tryCall } from '../../engine';
import type { CouncilMember, CouncilView, Update } from '../../types';
import { Icon } from '../icons';
import { fmtMonth } from '../fmt';
import { Bar, PanelShell, useCall } from '../common';
import { portraitUrl } from '../portrait';

const IDEO = ['Liberal', 'Conservative', 'Socialist', 'Nationalist'];
const IDEO_COL = ['#d9b64a', '#4a6fb0', '#b8322a', '#5a4a3a'];
const RULE: Record<string, string> = { Decide: 'decides', Majority: 'must approve (majority)', Veto: 'may veto (two-thirds overrides)', Advise: 'advises' };

export function CouncilPanel() {
  const s = useStore();
  const v = s.v!;
  const [enact, setEnact] = useState<string[]>([]);
  const [repeal, setRepeal] = useState<string[]>([]);
  const [override, setOverride] = useState<CouncilView | null>(null);
  const loaded = useCall<CouncilView>('council', { enact, repeal }, [v.day, enact.join(), repeal.join()]);
  const c = override ?? loaded;
  const [results, setResults] = useState<{ policy: string; repeal: boolean; passed: boolean; why: string | null }[] | null>(null);
  if (!c) return <PanelShell title="Council" icon="politics" wide>The members are assembling…</PanelShell>;
  const pol = (id: string) => s.cat!.policies.find((p) => p.id === id)!;
  const toggle = (id: string, enacted: boolean) => {
    setOverride(null);
    if (enacted) setRepeal(repeal.includes(id) ? repeal.filter((x) => x !== id) : [...repeal, id]);
    else setEnact(enact.includes(id) ? enact.filter((x) => x !== id) : [...enact, id]);
  };
  const lobby = async (policy: string, body: number) => {
    const res = await tryCall<CouncilView>('lobby', { policy, body, enact, repeal });
    if (!res.ok) { store.toast(res.error ?? 'They will not be moved.', 'bad'); return; }
    setOverride(res.data);
    store.toast('Our whips go to work.', 'info');
  };
  const convene = async () => {
    const res = await tryCall<{ results: typeof results; council: CouncilView; view: Update }>('convene', { enact, repeal });
    if (!res.ok) { store.toast(res.error ?? 'The session cannot open.', 'bad'); return; }
    applyUpdate(res.data.view);
    setResults(res.data.results);
    setOverride(res.data.council);
    setEnact([]);
    setRepeal([]);
  };
  const agenda = [...enact, ...repeal];
  const cats = [...new Set(s.cat!.policies.map((p) => p.cat))];
  return (
    <PanelShell title="The Government's Councils" icon="politics" wide sub={c.session ? 'In session — lay your measures before them' : `Next session: ${fmtMonth(c.nextSession)}`}>
      <div class="council">
        <div class="cn-bodies">
          {c.bodies.map((b, bi) => (
            <div class={`cn-body ${b.proposes ? 'proposes' : ''}`}>
              <div class="cn-bname" data-tip={b.desc}>{b.name}</div>
              <div class="cn-rule">{RULE[b.rule] ?? b.rule}{b.seats ? ` · ${b.seats} seats` : ''}{b.proposes ? ' · sets the agenda' : ''}</div>
              {b.seatShares && (
                <div class="cn-seats" data-tip={b.seatShares.map((x, i) => `${IDEO[i]} ${x}%`).join('\n')}>
                  {b.seatShares.map((x, i) => <i style={{ width: `${x}%`, background: IDEO_COL[i] }} />)}
                </div>
              )}
              <div class="cn-members">
                {b.members.map((m) => <Member m={m} bi={bi} />)}
              </div>
            </div>
          ))}
        </div>
        <div class="cn-policies">
          <div class="cn-agenda">
            <b>Agenda</b> {agenda.length}/{c.maxAgenda}
            {agenda.map((id) => <span class="chip on" onClick={() => toggle(id, repeal.includes(id))}>{repeal.includes(id) ? 'Repeal: ' : ''}{pol(id).name} ×</span>)}
            <button class="btn primary small" disabled={!c.session || !agenda.length || !!c.agendaErr} onClick={convene} data-tip={!c.session ? `The councils sit once a year (next: ${fmtMonth(c.nextSession)})` : c.agendaErr ?? 'Open the session: each measure goes before the institutions'}>
              Convene the session
            </button>
            {c.agendaErr && agenda.length > 0 && <span class="note bad">{c.agendaErr}</span>}
          </div>
          {results && (
            <div class="cn-results">
              {results.map((r) => <div class={r.passed ? 'good' : 'bad'}>{pol(r.policy).name} {r.repeal ? 'repealed' : ''} — {r.passed ? 'passed' : `failed: ${r.why}`}</div>)}
            </div>
          )}
          {cats.map((cat) => (
            <div class="cn-cat">
              <div class="cn-cat-name">{cat}</div>
              {c.available.filter((a) => pol(a.id).cat === cat).map((a) => {
                const p = pol(a.id);
                const chosen = enact.includes(a.id) || repeal.includes(a.id);
                return (
                  <div class={`cn-policy ${a.enacted ? 'enacted' : ''} ${chosen ? 'chosen' : ''}`}>
                    <div class="cp-top">
                      <button class="cp-toggle" disabled={!!a.err && !a.enacted} onClick={() => toggle(a.id, a.enacted)} data-tip={a.err ?? (a.enacted ? 'Put its repeal on the agenda' : `Put it on the agenda (${p.pp} political power)`)}>
                        <Icon name={chosen ? 'check' : a.enacted ? 'laws' : 'plus'} size={14} />
                      </button>
                      <span class="cp-name" data-tip={`${p.desc}\n${p.fx.join(', ')}`}>{p.name}{a.enacted ? ' (law)' : ''}</span>
                      <span class={`cp-pred ${a.prediction.pass ? 'good' : 'bad'}`} data-tip={a.prediction.votes.map((x) => `${x.body}: ${x.yes}% for${x.rule === 'Advise' ? ' (advisory)' : x.pass ? '' : ' — fails'}\n  ${x.why.join('\n  ')}`).join('\n')}>
                        {a.prediction.pass ? 'would pass' : a.prediction.why ?? 'would fail'}
                      </span>
                    </div>
                    <div class="cp-fx">{p.fx.join(' · ')}</div>
                    <div class="cp-votes">
                      {a.prediction.votes.map((x, bi) => (
                        <span class={`cp-vote ${x.rule === 'Advise' ? 'adv' : x.pass ? 'yes' : 'no'}`} data-tip={`${x.body} (${RULE[x.rule]}): ${x.yes}% in favour\n${x.why.join('\n')}\nClick to lobby them (${c.lobbyCost} political power)`} onClick={() => lobby(a.id, bi)}>
                          <Bar value={x.yes} tone={x.yes > 50 ? 'var(--ok)' : 'var(--alarm)'} />
                        </span>
                      ))}
                    </div>
                  </div>
                );
              })}
            </div>
          ))}
        </div>
      </div>
    </PanelShell>
  );
}

function Member({ m }: { m: CouncilMember; bi: number }) {
  const s = store;
  const v = s.v!;
  return (
    <div class="cn-member" data-tip={`${m.name} — ${m.office}\n${IDEO[m.ideology]} · age ${m.age}\nInfluence ${m.influence} · loyalty ${m.loyalty}\n${m.traits.map((t) => s.cat?.councilTraits[t] ?? t).join(', ')}\nChampions: ${m.favours.map((f) => s.cat?.policies.find((p) => p.id === f)?.name ?? f).join(', ') || '—'}\nOpposes: ${m.opposes.map((f) => s.cat?.policies.find((p) => p.id === f)?.name ?? f).join(', ') || '—'}${m.rivals.length ? `\nRivals: ${m.rivals.length}` : ''}`}>
      <img src={portraitUrl('cn:' + m.id + m.name, v.player!, { civil: !/Chief|Army|General|Staff|Military/.test(m.office), year: v.date.y })} alt="" />
      <div class="cm-name">{m.name}</div>
      <div class="cm-office">{m.office}</div>
      <div class="cm-bars">
        <span style={{ background: IDEO_COL[m.ideology] }} class="cm-ideo" />
        <Bar value={m.influence} tone="var(--brass)" />
        <Bar value={m.loyalty} />
      </div>
    </div>
  );
}
