// Research, Diplomacy, the World ledger, the Log, Roads & Railways, and Settings.
import { useMemo, useState } from 'preact/hooks';
import { store, useStore, atWar, sameFaction, warAllies, provName, unitDef, type RoadView } from '../../app/store';
import { act, applyUpdate, buildRoad, clearDraw, focusProvince, getRenderer, setRoadBuild, setRoadCurve, setRoadMode, setRoadView, undoDrawPoint } from '../../app/controller';
import { tryCall } from '../../engine';
import type { NationDetail, Tag, View } from '../../types';
import { flagURL } from '../flags';
import { Icon } from '../icons';
import { fmtDate, fmtDay, men, money, plural, signed } from '../fmt';
import { Bar, Empty, KV, PanelShell, Section, Stat, Tabs, useCall } from '../common';
import { NET_COLORS } from '../../render/network';
import type { Quality } from '../../render/MapRenderer';
import { LangSwitch } from '../Menu';

// ---- research --------------------------------------------------------------------------------------

export function ResearchPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const cur = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const byId = new Map(me.techs.map((t) => [t.id, t]));
  return (
    <PanelShell title="Research" icon="research" wide flow={false} sub={`+${me.acc.research.toFixed(1)} a month`}>
      <div class="research-cur">
        {cur ? (
          <>
            <div class="rc-name">{cur.name} <span class="muted">({cur.year})</span></div>
            <Bar value={me.researchProgress} max={Math.max(1, me.researchCost)} tone="var(--brass)" />
            <div class="muted small">
              {Math.round(me.researchProgress)} / {Math.round(me.researchCost)} · about {Math.ceil((me.researchCost - me.researchProgress) / Math.max(0.1, me.acc.research))} months
            </div>
          </>
        ) : (
          <div class="alarm">Nothing is being researched — choose a technology below.</div>
        )}
      </div>
      <div class="tech-cols">
        {s.cat!.techCategories.map((c) => (
          <div class="tech-col">
            <div class="tech-col-name">{c.name}</div>
            {me.techs.filter((t) => t.cat === c.id).map((t) => {
              const active = me.research === t.id;
              const ahead = t.year > v.date.y;
              return (
                <button
                  class={`tech ${t.done ? 'done' : active ? 'active' : t.can ? 'avail' : 'locked'} ${ahead && !t.done ? 'ahead' : ''}`}
                  disabled={t.done || (!t.can && !active)}
                  onClick={() => act('research', { id: active ? null : t.id })}
                  data-tip={`${t.name} (${t.year})\n${t.desc}\n${t.fx.join('\n')}${t.unlock ? `\nUnlocks ${unitDef(t.unlock)?.name ?? s.cat!.ships.find((x) => x.id === t.unlock)?.name ?? s.cat!.air.find((x) => x.id === t.unlock)?.name ?? t.unlock}` : ''}${t.done ? '\n✓ Researched' : `\nCost ${t.cost}${ahead ? ' (ahead of its time)' : ''}`}${t.req.length ? `\nRequires: ${t.req.map((r) => byId.get(r)?.name ?? r).join(', ')}` : ''}`}
                >
                  <span class="tech-name">{t.name}</span>
                  <span class="tech-year">{t.year}</span>
                </button>
              );
            })}
          </div>
        ))}
      </div>
    </PanelShell>
  );
}

// ---- diplomacy ---------------------------------------------------------------------------------------

const ACTIONS: { id: string; label: string; tip: string; icon: string }[] = [
  { id: 'Improve', label: 'Improve relations', tip: '+15 relations', icon: 'diplomacy' },
  { id: 'Alliance', label: 'Propose alliance', tip: 'Invite them into our alliance, or ask to join theirs', icon: 'flag' },
  { id: 'Guarantee', label: 'Guarantee independence', tip: 'We will join any war declared on them', icon: 'stability' },
  { id: 'Access', label: 'Request military access', tip: 'Our armies may move through their territory', icon: 'road' },
  { id: 'Nap', label: 'Non-aggression pact', tip: 'Neither side may attack for five years', icon: 'laws' },
  { id: 'RequestIntel', label: 'Ask to share troop positions', tip: 'Allies only: they show us where their divisions stand', icon: 'locate' },
  { id: 'ShareIntel', label: 'Share our troop positions', tip: 'Allies only: they will see where our divisions stand', icon: 'locate' },
  { id: 'RevokeIntel', label: 'Stop sharing troop positions', tip: 'Our divisions disappear from their maps', icon: 'close' },
  { id: 'Justify', label: 'Justify war goal', tip: 'Build a pretext over some months, so we can attack without disgrace', icon: 'target' },
  { id: 'Denounce', label: 'Denounce', tip: '−25 relations, +3 war support', icon: 'warSupport' },
  { id: 'RevokeGuarantee', label: 'Revoke guarantee', tip: 'End our guarantee of their independence', icon: 'close' },
  { id: 'LeaveFaction', label: 'Leave alliance', tip: 'Quit the alliance we share with them', icon: 'close' },
];

export function DiplomacyPanel() {
  const s = useStore();
  const v = s.v!;
  const [q, setQ] = useState('');
  const me = v.player!;
  const target = s.ui.diploTarget && v.nations[s.ui.diploTarget]?.alive && s.ui.diploTarget !== me ? s.ui.diploTarget : null;
  const neighbours = useMemo(() => {
    const set = new Set<Tag>();
    const geo = store.map!.provinces;
    for (let id = 1; id < v.prov.length; id++) if (v.prov[id]?.[0] === me) for (const nb of geo[id]!.neighbors) set.add(v.prov[nb]![0]);
    return set;
  }, [v.turn, me]);
  const rank = (t: Tag) => (atWar(me, t) ? 1000 : 0) + (sameFaction(me, t) ? 500 : 0) + (neighbours.has(t) ? 200 : 0) + (v.nations[t].major ? 100 : 0) + Math.abs(v.rel?.[t] ?? 0);
  const list = Object.values(v.nations).filter((n) => n.alive && n.tag !== me && (!q || n.name.toLowerCase().includes(q.toLowerCase()))).sort((a, b) => rank(b.tag) - rank(a.tag));
  return (
    <PanelShell title="Diplomacy" icon="diplomacy" wide flow={false}>
      <div class="diplo">
        <div class="diplo-list">
          <input class="search" placeholder="Search nations…" value={q} onInput={(e) => setQ((e.target as HTMLInputElement).value)} />
          {list.map((n) => {
            const rel = v.rel?.[n.tag] ?? 0;
            const war = atWar(me, n.tag);
            const ally = sameFaction(me, n.tag) || warAllies(me).has(n.tag);
            return (
              <button class={`dl-row ${target === n.tag ? 'on' : ''}`} onClick={() => store.set({ diploTarget: n.tag })}>
                <img class="flag xs" src={flagURL(n.flag)} alt="" />
                <span class="dl-name">{n.name}</span>
                {war && <span class="stamp red small">war</span>}
                {ally && <span class="stamp green small">ally</span>}
                <span class={`dl-rel ${rel >= 0 ? 'pos' : 'neg'}`}>{signed(rel, 0)}</span>
              </button>
            );
          })}
        </div>
        <div class="diplo-detail">{target ? <NationDossier tag={target} /> : <Empty>Choose a nation.</Empty>}</div>
      </div>
    </PanelShell>
  );
}

function NationDossier({ tag }: { tag: Tag }) {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const n = v.nations[tag];
  const [bump, setBump] = useState(0);
  const d = useCall<NationDetail>('nation', { tag }, [tag, v.turn, bump]);
  const [msg, setMsg] = useState('');
  if (!d) return <Empty>Opening the file…</Empty>;
  const doAct = async (a: string) => {
    const res = await tryCall<{ ok: boolean; msg: string; view: View }>('diplo', { target: tag, action: a });
    if (res.data?.view) applyUpdate(res.data.view);
    const text = res.data?.msg ?? res.error ?? '';
    setMsg(text);
    store.toast(text, res.data?.ok ? 'good' : 'bad');
    setBump((b) => b + 1);
  };
  const warErr = d.actions.War;
  const myWars = v.wars.filter((w) => {
    const a = w.attackers.includes(me) ? 'A' : w.defenders.includes(me) ? 'D' : null;
    const b = w.attackers.includes(tag) ? 'A' : w.defenders.includes(tag) ? 'D' : null;
    return a && b && a !== b;
  });
  return (
    <div class="nation-doc">
      <div class="nd-head">
        <img class="flag big" src={flagURL(n.flag, 90, 60)} alt="" />
        <div>
          <div class="nd-name">{n.name}</div>
          <div class="muted">{s.cat!.govNames[d.gov]}</div>
          <div class={d.relation >= 0 ? 'good' : 'alarm'}>
            {d.relWord} ({signed(d.relation, 0)})
          </div>
        </div>
        <button class="btn tiny ghost" onClick={() => d.capital && focusProvince(d.capital, 40)}>
          <Icon name="locate" size={13} /> Locate
        </button>
      </div>
      <div class="stat-grid">
        <Stat label="Provinces" value={String(d.provinces)} icon="flag" />
        <Stat label="Factories" value={String(d.factories)} icon="factory" />
        <Stat label="GDP / year" value={money(d.gdp)} icon="industry" />
        <Stat label="Divisions" value={d.divisions < 0 ? '?' : String(d.divisions)} icon="army" tip={d.divisions < 0 ? 'Our spies know too little' : undefined} />
        <Stat label="Men under arms" value={d.men < 0 ? '?' : men(d.men)} icon="manpower" />
        <Stat label="Stability" value={`${d.stability}%`} icon="stability" />
      </div>
      <div class="small">{d.faction ? `Member of the ${d.faction.name}` : 'In no alliance'}</div>
      {d.guaranteedByUs && <div class="small good">We guarantee their independence.</div>}
      {d.guaranteesUs && <div class="small good">They guarantee our independence.</div>}
      {v.me?.justify?.target === tag && <div class="small">Justifying a war goal: {plural(v.me.justify.months, 'month')} left</div>}
      {d.justified && !d.atWar && <div class="small alarm">We have a war goal against them.</div>}
      <div class="nd-actions">
        {ACTIONS.map((a) => {
          const err = d.actions[a.id];
          if ((a.id === 'RevokeGuarantee' || a.id === 'LeaveFaction' || a.id === 'RevokeIntel') && err) return null;
          return (
            <button class="btn small" disabled={!!err} onClick={() => doAct(a.id)} data-tip={`${a.tip}\nCost: ${s.cat!.diploCost[a.id] ?? 0} political power${err ? `\n⚠ ${err}` : ''}`}>
              <Icon name={a.icon} size={14} /> {a.label}
            </button>
          );
        })}
      </div>
      <div class="nd-intel" data-tip="Spy networks estimate their strength and plans. Troop positions are only ever seen where allies share them, or at the front.">
        <span>Spies</span>
        {s.cat!.intelLevels.map((l, i) => (
          <button class={`segb ${d.intelLevel === i ? 'on' : ''}`} onClick={() => act('intel', { target: tag, level: i })}>
            {l}
          </button>
        ))}
        <span class="muted">network {d.intel.toFixed(0)}%</span>
      </div>
      {!d.atWar && (
        <button
          class="btn danger wide"
          disabled={!!warErr}
          onClick={() => {
            if (!d.justified && !confirm(`Attack ${n.name} without a war goal? Stability −10, war support −5, and the world will remember.`)) return;
            doAct('War');
          }}
          data-tip={warErr ?? (d.justified ? 'We have a war goal.' : 'No war goal: −10 stability, −5 war support, and relations suffer everywhere.')}
        >
          <Icon name="wars" size={15} /> Declare war{d.justified ? '' : ' (no war goal!)'}
        </button>
      )}
      {myWars.map((w) => (
        <button class="btn wide" onClick={() => store.set({ panel: 'wars', peaceWar: w.id })}>
          Negotiate peace — {w.name}
        </button>
      ))}
      <button class="btn wide ghost" onClick={() => store.set({ panel: 'trade', diploTarget: tag })}>
        <Icon name="trade" size={15} /> Trade with {n.name}
      </button>
      {msg && <div class="small muted">{msg}</div>}
    </div>
  );
}

// ---- world ledger and log ---------------------------------------------------------------------------------

interface LedgerRow {
  tag: Tag;
  score: number;
  provinces: number;
  divisions: number;
  men: number;
  gdp: number;
  navy: number;
  techs: number;
  factories: number;
}

export function LedgerPanel() {
  const s = useStore();
  const v = s.v!;
  const rows = useCall<LedgerRow[]>('ledger', {}, [v.turn]);
  return (
    <PanelShell title="The Powers of the World" icon="ledger" wide sub={fmtDay(v.date)}>
      {!rows && <Empty>Counting…</Empty>}
      {rows && (
        <table class="table">
          <thead>
            <tr>
              <th>#</th>
              <th>Nation</th>
              <th data-tip="Land, wealth, industry and technology">Score</th>
              <th>Provinces</th>
              <th>GDP</th>
              <th>Factories</th>
              <th>Divisions</th>
              <th>Navy</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r, i) => {
              const n = v.nations[r.tag];
              return (
                <tr class={r.tag === v.player ? 'me' : ''} onClick={() => store.set({ panel: 'diplomacy', diploTarget: r.tag })}>
                  <td>{i + 1}</td>
                  <td>
                    <img class="flag xs" src={flagURL(n.flag)} alt="" /> {n.name}
                  </td>
                  <td>{r.score}</td>
                  <td>{r.provinces}</td>
                  <td>{money(r.gdp)}</td>
                  <td>{r.factories}</td>
                  <td>{r.divisions}</td>
                  <td>{r.navy}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    </PanelShell>
  );
}

export function LogPanel() {
  const s = useStore();
  const v = s.v!;
  const [filter, setFilter] = useState<'mine' | 'all'>('mine');
  const items = v.log.filter((l) => filter === 'all' || !l.tags || (v.player && l.tags.includes(v.player))).slice(-200).reverse();
  return (
    <PanelShell title="Log" icon="log">
      <Tabs value={filter} onChange={setFilter} options={[{ id: 'mine', label: 'Our nation' }, { id: 'all', label: 'The world' }]} />
      {items.map((l) => (
        <div class={`log-row k-${l.kind.toLowerCase()}`} onClick={() => l.prov && focusProvince(l.prov)}>
          <span class="lr-date">{fmtDate(l.date)}</span> {l.text}
        </div>
      ))}
    </PanelShell>
  );
}

// ---- roads and railways ------------------------------------------------------------------------------

const VIEWS: { id: RoadView; label: string; tip: string; icon: string }[] = [
  { id: 'network', label: 'Network', tip: 'Railways and roads by class', icon: 'route' },
  { id: 'people', label: 'Travellers', tip: 'How many people use each link', icon: 'manpower' },
  { id: 'trade', label: 'Trade', tip: 'The value of goods carried', icon: 'trade' },
  { id: 'wealth', label: 'Wealth', tip: 'The wealth the traffic brings the provinces it links', icon: 'money' },
  { id: 'military', label: 'Military', tip: 'Troop movements', icon: 'army' },
];

const BUILD: { kind: 'road' | 'rail'; level: number; label: string; tip: string; color: [number, number, number] }[] = [
  { kind: 'road', level: 1, label: 'Dirt track', tip: 'Cheap and quick to build; slow going, and mud in the wet season', color: NET_COLORS.track },
  { kind: 'road', level: 2, label: 'Paved road', tip: 'All-weather road: marching troops and lorries move well', color: NET_COLORS.road },
  { kind: 'road', level: 3, label: 'Highway', tip: 'Motorway for lorries and armour: the fastest road, and dear', color: NET_COLORS.highway },
  { kind: 'rail', level: 1, label: 'Railway', tip: 'Single track: troops travel ~300 km a day behind the front; trade and industry follow', color: NET_COLORS.rail },
  { kind: 'rail', level: 2, label: 'Double track', tip: 'Double the capacity of a line', color: NET_COLORS.rail2 },
];

const rgb = (c: [number, number, number]) => `rgb(${Math.round(c[0] * 255)}, ${Math.round(c[1] * 255)}, ${Math.round(c[2] * 255)})`;

export function RoadsPanel() {
  const s = useStore();
  const r = s.ui.roads;
  const me = s.v!.me!;
  const q = r.quote;
  return (
    <PanelShell title="Roads & Railways" icon="rail" sub="the transport network">
      <Tabs value={r.view} onChange={(x) => setRoadView(x)} options={VIEWS.map((vw) => ({ id: vw.id, label: vw.label, icon: vw.icon, tip: vw.tip }))} />
      {r.view === 'network' ? (
        <div class="net-legend">
          {BUILD.map((b) => (
            <span class="nl-item"><i class={`nl-swatch k-${b.kind}`} style={{ '--c': rgb(b.color) } as any} />{b.label}</span>
          ))}
          <span class="nl-item"><i class="nl-swatch k-ferry" style={{ '--c': rgb(NET_COLORS.ferry) } as any} />Ferry</span>
          <span class="nl-item"><i class="nl-swatch k-building" />Under construction</span>
        </div>
      ) : (
        <div class="small muted">Thicker, brighter lines carry more; the pulses show the flow.</div>
      )}
      <div class="small muted">Divisions travel only along roads, railways and ferries. Trains are fastest — well behind the front.</div>
      <Section title="Build">
        <div class="road-types">
          {BUILD.map((b) => {
            const on = r.build?.kind === b.kind && r.build.level === b.level;
            return (
              <button class={`road-type ${on ? 'on' : ''}`} onClick={() => setRoadBuild(on ? null : { kind: b.kind, level: b.level })} data-tip={b.tip}>
                <i class={`nl-swatch k-${b.kind}`} style={{ '--c': rgb(b.color) } as any} />
                {b.label}
              </button>
            );
          })}
        </div>
        {r.build && (
          <>
            <div class="road-modes">
              <button class={`segb ${r.mode === 'route' ? 'on' : ''}`} onClick={() => setRoadMode('route')} data-tip="Click a town, then another: the engineers survey the best way through our land">
                <Icon name="route" size={15} /> Town to town
              </button>
              <button class={`segb ${r.mode === 'draw' ? 'on' : ''}`} onClick={() => setRoadMode('draw')} data-tip="Draw the line yourself: click to lay each stretch">
                <Icon name="build" size={15} /> Draw freely
              </button>
              {r.mode === 'draw' && (
                <button class={`segb ${r.curve ? 'on' : ''}`} onClick={() => setRoadCurve(!r.curve)} data-tip="Curves: each stretch bends on smoothly from the last, towards the mouse. Off: straight stretches">
                  <Icon name={r.curve ? 'curve' : 'line'} size={15} /> {r.curve ? 'Curves' : 'Straight'}
                </button>
              )}
            </div>
            <div class="instruct">
              {r.mode === 'route' && !r.from && 'Click the town where the line starts.'}
              {r.mode === 'route' && r.from > 0 && !r.to && <>From <b>{provName(r.from)}</b> — now click where it should lead. Right-click to cancel.</>}
              {r.mode === 'draw' && !r.draw && 'Click a town to start the line.'}
              {r.mode === 'draw' && r.draw && <>Move the mouse and click to lay each stretch{r.curve ? ' — it curves on from the last one' : ''}. Backspace undoes, Esc clears; end the line at a town.</>}
            </div>
            {q && (
              <div class={`quote ${q.error ? 'bad' : 'good'}`}>
                {q.error ? (
                  <div class="q-answer">{q.error}</div>
                ) : (
                  <>
                    <KV k="Length" v={`${Math.round(q.km).toLocaleString('en')} km`} />
                    <KV k="Cost" v={money(q.cost)} tone={q.cost > me.treasury ? 'bad' : undefined} tip={`About ${money(q.cost / Math.max(1, q.km))} per km`} />
                    <KV k="Time" v={plural(q.months, 'month')} />
                    <div class="small muted">Through {(q.path ?? []).map(provName).join(' → ')}</div>
                  </>
                )}
                <div class="btn-row">
                  <button class="btn primary" disabled={!!q.error} onClick={() => buildRoad()}>
                    <Icon name="check" size={15} /> Begin construction
                  </button>
                  {r.mode === 'draw' && <button class="btn ghost" onClick={() => undoDrawPoint()}><Icon name="undo" size={14} /> Undo</button>}
                  <button class="btn ghost" onClick={() => clearDraw()}>Clear</button>
                </div>
              </div>
            )}
          </>
        )}
      </Section>
      {me.roadProjects.length > 0 && (
        <Section title="Under construction">
          {me.roadProjects.map((p) => (
            <div class="queue-row clickable" onClick={() => focusProvince(p.a, 20)}>
              <Icon name={p.rail ? 'rail' : 'road'} size={15} />
              <span>{p.rail ? (p.level === 2 ? 'Double track' : 'Railway') : s.cat!.roadNames[p.level]}</span>
              <span class="muted">{provName(p.a)} – {provName(p.b)}</span>
              <Bar value={p.done / Math.max(1, p.total)} max={1} tone="var(--brass)" />
            </div>
          ))}
        </Section>
      )}
    </PanelShell>
  );
}

// ---- settings --------------------------------------------------------------------------------------------

export function SettingsPanel() {
  const s = useStore();
  const r = getRenderer();
  const [, setTick] = useState(0);
  const q = r?.quality ?? 'medium';
  const set = (x: Quality) => {
    r?.setQuality(x);
    setTick((t) => t + 1);
  };
  void s;
  return (
    <PanelShell title="Settings" icon="settings">
      <Section title="Graphics quality">
        <div class="seg">
          {(['low', 'medium', 'high'] as Quality[]).map((x) => (
            <button class={`segb ${q === x ? 'on' : ''}`} onClick={() => set(x)}>{x[0].toUpperCase() + x.slice(1)}</button>
          ))}
        </div>
        <div class="small muted">
          Low: native resolution, no anti-aliasing (antialiasing needs a reload). Medium: up to 1.5× resolution. High: full resolution and real-time shadows.
          The resolution also lowers itself automatically if frames run slow.
        </div>
        <KV k="Frames per second" v={String(r?.fps ?? 0)} />
      </Section>
      <Section title="Day and night">
        <div class="seg">
          {[true, false].map((on) => (
            <button class={`segb ${(r?.dayNight ?? true) === on ? 'on' : ''}`} onClick={() => { r?.setDayNight(on); setTick((t) => t + 1); }}>{on ? 'On' : 'Off'}</button>
          ))}
        </div>
        <div class="small muted">The night sweeps across the map with the hours of each day, the towns lit in the dark. It fades out at the fastest speeds.</div>
      </Section>
      <Section title="Language">
        <LangSwitch />
        <div class="small muted">Changing the language reloads the page: save the game first.</div>
      </Section>
    </PanelShell>
  );
}

export { men };
