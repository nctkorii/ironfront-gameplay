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
/** Left to right across a chamber: socialists, liberals, conservatives, nationalists. */
const BENCH_ORDER = [2, 0, 1, 3];

/**
 * The real parties behind the game's four political currents (liberal, conservative, socialist, nationalist), by
 * country and era, and their customary colours where they differ from the generic ones.
 */
function parties(tag: string, y: number, gov: string): { names: string[]; colors: string[] } {
  const c = [...IDEO_COL];
  switch (tag) {
    case 'USA': {
      // the progressive Republicans of McKinley, Roosevelt and Taft are the liberal current until the New Deal made
      // the Democrats the liberal party (1932); the Solid South's Democrats were the conservatives before it
      const newDeal = y >= 1932;
      const rep = 'Republican Party', dem = 'Democratic Party', red = '#c8413a', blue = '#3a6cc4';
      return {
        names: [newDeal ? dem : rep, newDeal ? rep : dem, y < 1901 ? 'Social Democratic Party' : 'Socialist Party', y < 1925 ? 'Progressive Party' : 'America First'],
        colors: [newDeal ? blue : red, newDeal ? red : blue, '#e0a33c', '#6b5a3a'],
      };
    }
    case 'GBR':
      return { names: ['Liberal Party', 'Conservative Party', y < 1906 ? 'Labour Representation Committee' : 'Labour Party', y < 1922 ? 'Irish Parliamentary Party' : 'British Union of Fascists'], colors: ['#e8a33a', '#2f5fa8', '#c8322a', y < 1922 ? '#3f8a4a' : '#333'] };
    case 'FRA':
      return { names: ['Radical Party', y < 1903 ? 'Progressive Republicans' : 'Republican Federation', y < 1905 ? 'Socialists' : 'SFIO (Socialists)', 'Action Française'], colors: c };
    case 'GER':
      if (gov === 'Republic') return { names: ['German Democratic Party (DDP)', 'German National People\'s Party (DNVP)', 'Social Democrats (SPD)', y < 1925 ? 'German Völkisch Freedom Party' : 'National Socialists (NSDAP)'], colors: c };
      return { names: ['National Liberals', 'German Conservatives', 'Social Democrats (SPD)', y < 1920 ? 'Pan-German League' : 'National Socialists (NSDAP)'], colors: c };
    case 'ITA':
      return { names: ['Liberals', y < 1919 ? 'Conservatives' : 'Italian People\'s Party', 'Italian Socialist Party', y < 1921 ? 'Italian Nationalist Association' : 'National Fascist Party'], colors: c };
    case 'AUH':
      return { names: ['German Liberals', 'Christian Social Party', 'Social Democrats', 'German Nationals'], colors: c };
    case 'RUS':
      return { names: ['Constitutional Democrats (Kadets)', 'Octobrists', gov === 'Communist' ? 'Bolsheviks' : 'Social Democrats', 'Union of the Russian People'], colors: c };
    case 'JAP':
      return { names: [y < 1927 ? 'Kenseikai' : 'Rikken Minseitō', 'Rikken Seiyūkai', 'Social Masses Party', y < 1940 ? 'Kokumin Dōmei' : 'Imperial Rule Assistance Association'], colors: c };
    default:
      return { names: ['Liberals', 'Conservatives', 'Socialists', 'Nationalists'], colors: c };
  }
}

/** Seats per party from percentage shares (largest remainder), summing to the chamber's size. */
function apportion(shares: number[], seats: number) {
  const raw = shares.map((s) => (s / 100) * seats);
  const out = raw.map(Math.floor);
  let left = seats - out.reduce((a, b) => a + b, 0);
  const order = raw.map((r, i) => [r - Math.floor(r), i] as const).sort((a, b) => b[0] - a[0]);
  for (let k = 0; left > 0 && order.length; k = (k + 1) % order.length, left--) out[order[k][1]]++;
  return out;
}

/**
 * A chamber drawn as its benches: one dot per seat in concentric arcs, filled left to right from the socialists to
 * the nationalists. The rows hold seats in proportion to their length, as in a real hemicycle.
 */
function Hemicycle({ seats, shares, colors }: { seats: number; shares: number[]; colors: string[] }) {
  const rows = Math.max(2, Math.min(14, Math.round(Math.sqrt(seats / 3.2))));
  const r0 = 0.38;
  const radii = Array.from({ length: rows }, (_, i) => r0 + ((1 - r0) * i) / Math.max(1, rows - 1));
  const total = radii.reduce((a, b) => a + b, 0);
  const perRow = radii.map((r) => Math.floor((seats * r) / total));
  for (let i = rows - 1, left = seats - perRow.reduce((a, b) => a + b, 0); left > 0; i = (i - 1 + rows) % rows, left--) perRow[i]++;
  const dots: { x: number; y: number; a: number }[] = [];
  radii.forEach((r, i) => {
    const n = perRow[i];
    for (let k = 0; k < n; k++) {
      const a = Math.PI * (1 - (n === 1 ? 0.5 : k / (n - 1)));
      dots.push({ x: 100 + Math.cos(a) * r * 92, y: 98 - Math.sin(a) * r * 92, a });
    }
  });
  dots.sort((p, q) => q.a - p.a);
  const bySeat = apportion(shares, dots.length);
  const fill: string[] = [];
  for (const i of BENCH_ORDER) for (let k = 0; k < (bySeat[i] ?? 0); k++) fill.push(colors[i]);
  const rad = Math.max(0.9, Math.min(4.2, 70 / (rows * 1.9) / 2, (Math.PI * 92) / Math.max(1, perRow[rows - 1]) / 2.3));
  return (
    <svg class="cn-hemi" viewBox="0 0 200 104" role="img">
      {dots.map((d, i) => <circle cx={d.x.toFixed(2)} cy={d.y.toFixed(2)} r={rad.toFixed(2)} fill={fill[i] ?? '#666'} />)}
    </svg>
  );
}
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
              {b.seatShares && b.seats >= 20 ? (
                <Chamber seats={b.seats} shares={b.seatShares} members={b.members} />
              ) : (
                <>
                  {b.seatShares && (
                    <div class="cn-seats" data-tip={b.seatShares.map((x, i) => `${partyNames().names[i]} ${x}%`).join('\n')}>
                      {b.seatShares.map((x, i) => <i style={{ width: `${x}%`, background: partyNames().colors[i] }} />)}
                    </div>
                  )}
                  <div class="cn-members">
                    {b.members.map((m) => <Member m={m} bi={bi} />)}
                  </div>
                </>
              )}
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

function partyNames() {
  const v = store.v!;
  const n = v.nations[v.player!];
  return parties(v.player!, v.date.y, n?.gov ?? '');
}

/** A legislature: the hemicycle of its seats and, beside it, each party's strength and its leader in the house. */
function Chamber({ seats, shares, members }: { seats: number; shares: number[]; members: CouncilMember[] }) {
  const p = partyNames();
  const bySeat = apportion(shares, seats);
  const majority = Math.floor(seats / 2) + 1;
  return (
    <div class="cn-chamber">
      <Hemicycle seats={seats} shares={shares} colors={p.colors} />
      <div class="cn-majority">{majority} for a majority</div>
      <div class="cn-legend">
        {BENCH_ORDER.filter((i) => bySeat[i] > 0).map((i) => {
          const leader = members.find((m) => m.ideology === i);
          return (
            <div class="cn-party" data-tip={leader ? `${p.names[i]}\nLed in the house by ${leader.name}\nInfluence ${leader.influence} · loyalty ${leader.loyalty}` : p.names[i]}>
              <span class="cn-swatch" style={{ background: p.colors[i] }} />
              <span class="cn-pname">{p.names[i]}</span>
              <b>{bySeat[i]}</b>
            </div>
          );
        })}
      </div>
    </div>
  );
}

function Member({ m }: { m: CouncilMember; bi: number }) {
  const s = store;
  const v = s.v!;
  return (
    <div class="cn-member" data-tip={`${m.name} — ${m.office}\n${partyNames().names[m.ideology] ?? IDEO[m.ideology]} · age ${m.age}\nInfluence ${m.influence} · loyalty ${m.loyalty}\n${m.traits.map((t) => s.cat?.councilTraits[t] ?? t).join(', ')}\nChampions: ${m.favours.map((f) => s.cat?.policies.find((p) => p.id === f)?.name ?? f).join(', ') || '—'}\nOpposes: ${m.opposes.map((f) => s.cat?.policies.find((p) => p.id === f)?.name ?? f).join(', ') || '—'}${m.rivals.length ? `\nRivals: ${m.rivals.length}` : ''}`}>
      <img src={portraitUrl('cn:' + m.id + m.name, v.player!, { civil: !/Chief|Army|General|Staff|Military/.test(m.office), year: v.date.y })} alt="" />
      <div class="cm-name">{m.name}</div>
      <div class="cm-office">{m.office}</div>
      <div class="cm-bars">
        <span style={{ background: partyNames().colors[m.ideology] ?? IDEO_COL[m.ideology] }} class="cm-ideo" />
        <Bar value={m.influence} tone="var(--brass)" />
        <Bar value={m.loyalty} />
      </div>
    </div>
  );
}
