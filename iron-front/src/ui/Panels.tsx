import { useMemo, useState } from 'preact/hooks';
import { store, useStore, atWar, sameFaction, warAllies, provName, unitDef, type RoadView } from '../app/store';
import { act, applyView, buildRoad, focusProvince, roadQuote, selectUnits, setRoadBuild, setRoadView, toggleRoads } from '../app/controller';
import { call, tryCall } from '../engine';
import type { BuildOption, NationDetail, Tag, View, WarView } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { HelpModal } from './Menu';
import { barrels, fmtDate, men, money, moneySigned, plural, signed } from './fmt';
import { TYPE_CODE } from '../render/units';

function PanelShell({ title, icon, children, wide }: { title: string; icon: string; children: any; wide?: boolean }) {
  return (
    <div class={`side-panel panel-glass ${wide ? 'wide' : ''}`}>
      <div class="sp-head">
        <Icon name={icon} size={20} />
        <span>{title}</span>
        <button class="close" onClick={() => (store.ui.panel === 'roads' ? toggleRoads(false) : store.set({ panel: null }))}>
          <Icon name="close" size={16} />
        </button>
      </div>
      <div class="sp-body">{children}</div>
    </div>
  );
}

function KV({ k, v, bad, tip }: { k: string; v: string; bad?: boolean; tip?: string }) {
  return (
    <div class="kv" data-tip={tip}>
      <span>{k}</span>
      <b class={bad ? 'bad' : ''}>{v}</b>
    </div>
  );
}

const IDE_COL = ['#4a86c8', '#9a7ac0', '#c8453a', '#6a5a3a'];

// ---- politics ------------------------------------------------------------------------------------

function PoliticsPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const n = v.nations[v.player!];
  const ideologies = s.cat!.ideologies;
  const faction = v.factions.find((f) => f.id === n.faction);
  return (
    <PanelShell title="Politics" icon="politics">
      <div class="card">
        <div class="card-title">{s.cat!.govNames[me.gov]}</div>
        <div class="ide-bar">
          {me.pop.map((p, i) => <i style={{ width: `${p}%`, background: IDE_COL[i] }} data-tip={`${ideologies[i]}: ${p.toFixed(1)}%`} />)}
        </div>
        <div class="ide-legend">
          {me.pop.map((p, i) => (
            <span>
              <b style={{ background: IDE_COL[i] }} />
              {ideologies[i]} {p.toFixed(0)}%
            </span>
          ))}
        </div>
        <div class="muted small">If stability falls below 20% while another ideology is popular, revolution may follow.</div>
      </div>
      <div class="two-col">
        <Meter label="Stability" value={me.stability} target={me.acc.stabilityTarget} rows={me.stabRows} />
        <Meter label="War support" value={me.warSupport} target={me.acc.warSupportTarget} rows={me.wsRows} />
      </div>
      <div class="section-title">Laws <span class="muted">· {me.pp.toFixed(0)} political power</span></div>
      {s.cat!.lawCategories.map((cat) => (
        <div class="law-cat">
          <div class="law-cat-name" data-tip={cat.desc}>
            {cat.name}
          </div>
          <div class="law-options">
            {me.lawList.filter((l) => l.cat === cat.id).map((l) => (
              <button
                class={`law ${l.active ? 'active' : ''}`}
                disabled={!l.active && !!l.err}
                onClick={() => !l.active && act('law', { id: l.id }, `${l.name} enacted.`)}
                data-tip={`${l.name}\n${l.desc}\n${l.fx.join('\n')}${l.active ? '\n✓ In force' : `\nCost: ${l.cost} political power${l.err ? `\n⚠ ${l.err}` : ''}`}`}
              >
                {l.name}
              </button>
            ))}
          </div>
        </div>
      ))}
      <div class="section-title">National situation</div>
      {me.modifiers.length === 0 && <div class="muted small">Nothing out of the ordinary.</div>}
      {me.modifiers.map((m) => (
        <div class="modifier">
          {m.name}
          <span class="muted">{m.months < 0 ? 'lasting' : plural(m.months, 'month')}</span>
        </div>
      ))}
      <div class="section-title">Alliances</div>
      <div class="small">{faction ? <>Member of the <b>{faction.name}</b>: {faction.members.map((t) => v.nations[t]?.name).join(', ')}</> : 'No alliance.'}</div>
      {me.reparations.map((r) => (
        <div class="small bad">
          Paying {Math.round(r.share * 100)}% of revenue to {v.nations[r.to]?.name}{r.months > 0 ? ` for ${Math.ceil(r.months / 12)} more years` : ''}
        </div>
      ))}
      {me.guarantees.length > 0 && <div class="small">We guarantee: {me.guarantees.map((t) => v.nations[t]?.name).join(', ')}</div>}
      {me.wargoals.length > 0 && <div class="small">War goals against: {me.wargoals.map((t) => v.nations[t]?.name).join(', ')}</div>}
    </PanelShell>
  );
}

function Meter({ label, value, target, rows }: { label: string; value: number; target: number; rows: [string, number][] }) {
  return (
    <div class="card meter" data-tip={[`${label} → ${target.toFixed(0)}%`, ...rows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n')}>
      <div class="meter-l">{label}</div>
      <div class="meter-v">{value.toFixed(0)}%</div>
      <div class="bar">
        <i style={{ width: `${value}%`, background: value > 60 ? '#8fcf6b' : value > 30 ? '#e6c14a' : '#e0553b' }} />
        <em style={{ left: `${target}%` }} />
      </div>
      <div class="muted small">trending to {target.toFixed(0)}%</div>
    </div>
  );
}

// ---- economy -------------------------------------------------------------------------------------

function EconomyPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const a = me.acc;
  return (
    <PanelShell title="Economy" icon="economy">
      <div class="kv-grid">
        <KV k="Gross domestic product / year" v={money(a.gdp)} />
        <KV k="Government revenue / month" v={money(a.revenue)} />
        <KV k="Taxes" v={`+${money(a.tax)}`} />
        {a.tariffs > 0 && <KV k="Customs duties" v={`+${money(a.tariffs)}`} />}
        {a.oilIncome > 0 && <KV k="Oil sales" v={`+${money(a.oilIncome)}`} />}
        {a.goldIncome > 0 && <KV k="Gold" v={`+${money(a.goldIncome)}`} />}
        {a.repIn > 0 && <KV k="Reparations received" v={`+${money(a.repIn)}`} />}
        <KV k="Civil administration" v={`−${money(a.civil)}`} />
        <KV k="Army" v={`−${money(a.army)}`} />
        {a.navy > 0 && <KV k="Navy" v={`−${money(a.navy)}`} />}
        {a.air > 0 && <KV k="Air force" v={`−${money(a.air)}`} />}
        {a.construction > 0 && <KV k="Construction" v={`−${money(a.construction)}`} />}
        {a.production > 0 && <KV k="Military production" v={`−${money(a.production)}`} />}
        {a.interest > 0 && <KV k="Interest" v={`−${money(a.interest)}`} bad />}
        {a.repOut > 0 && <KV k="Reparations paid" v={`−${money(a.repOut)}`} bad />}
        {a.oilImports > 0 && <KV k="Oil imports" v={`−${money(a.oilImports)}`} />}
        <KV k="Net / month" v={moneySigned(a.net)} bad={a.net < 0} />
        <KV k="Treasury" v={money(me.treasury)} bad={me.treasury < 0} />
        <KV k="National debt" v={money(me.debt)} bad={me.debt > a.gdp * 0.6} tip={`${((me.debt / Math.max(1, a.gdp)) * 100).toFixed(0)}% of GDP`} />
        <KV k="Price level (1900 = 1)" v={`×${(v.cpi * me.priceLevel).toFixed(2)}`} bad={me.priceLevel > 1.1} tip={`World prices ×${v.cpi.toFixed(2)}${me.priceLevel > 1.01 ? `, our currency ×${me.priceLevel.toFixed(2)} (inflation)` : ''}`} />
        <KV k="Inflation / year" v={`${(a.inflation * 100).toFixed(1)}%`} bad={a.inflation > 0.1} />
        <KV k="Research / month" v={a.research.toFixed(1)} />
      </div>
      <div class="seg">
        <button class="btn small" disabled={!!me.bondErr} onClick={() => act('bonds', {}, 'War bonds sold.')} data-tip={me.bondErr ?? `Borrow ${money(me.bondSize)}`}>
          Borrow {money(me.bondSize)}
        </button>
        <button class="btn small" disabled={me.debt <= 0 || me.treasury <= 0} onClick={() => act('repay', {}, 'Debt repaid.')}>
          Repay debt
        </button>
      </div>
      {a.note && <div class="small bad">{a.note}</div>}
      <div class="section-title">Oil</div>
      <div class="kv-grid">
        <KV k="Produced / month" v={barrels(a.oilProd)} />
        <KV k="Consumed / month" v={barrels(a.oilUse)} />
        <KV k="World price" v={`$${v.oilPrice.toFixed(2)} / bbl`} />
      </div>
      {a.oilShortage && <div class="small bad">Oil shortage — tanks, lorries, ships and aircraft are crippled.</div>}
      <div class="section-title">Construction <span class="muted">· {me.constructions.length}/{me.slots} projects at a time</span></div>
      {me.constructions.length === 0 && <div class="muted small">Nothing under construction. Choose a province to build factories, forts or infrastructure.</div>}
      {me.constructions.map((c) => (
        <div class="queue-row" onClick={() => focusProvince(c.prov)}>
          <span>{c.kind === 'Factory' ? 'Factory' : c.kind === 'Fort' ? 'Fortifications' : 'Development'}</span>
          <span class="muted">{provName(c.prov)}</span>
          <span class="bar small"><i style={{ width: `${(1 - c.months / c.total) * 100}%` }} /></span>
          <span class="muted">{Math.ceil(c.months)}mo</span>
        </div>
      ))}
      {me.roadProjects.length > 0 && <div class="section-title">Roads and railways</div>}
      {me.roadProjects.map((r) => (
        <div class="queue-row">
          <span>{r.rail ? (r.level === 2 ? 'Double track' : 'Railway') : s.cat!.roadNames[r.level]}</span>
          <span class="muted">{provName(r.a)} – {provName(r.b)}</span>
          <span class="bar small"><i style={{ width: `${(r.done / Math.max(1, r.total)) * 100}%` }} /></span>
        </div>
      ))}
    </PanelShell>
  );
}

// ---- military ---------------------------------------------------------------------------------------

function MilitaryPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const mine = v.units.filter((u) => u.owner === v.player);
  const byType: Record<string, number> = {};
  for (const u of mine) byType[u.type] = (byType[u.type] ?? 0) + 1;
  const stacks = new Map<number, number[]>();
  for (const u of mine) {
    if (u.transit) continue;
    const l = stacks.get(u.prov) ?? [];
    l.push(u.id);
    stacks.set(u.prov, l);
  }
  const shipNames = ['Battleships', 'Cruisers', 'Submarines', 'Carriers'];
  const airNames = ['Fighter wings', 'Bomber wings'];
  const build = (b: BuildOption) => {
    const ud = unitDef(b.id);
    const desc = ud?.desc ?? s.cat!.ships.find((x) => x.id === b.id)?.desc ?? s.cat!.air.find((x) => x.id === b.id)?.desc ?? '';
    return (
      <button
        class="build-btn"
        disabled={!!b.err}
        onClick={() => act('build', { kind: b.id }, `${b.name} ordered (${plural(b.months, 'month')}).`)}
        data-tip={`${b.name}\n${desc}\nCost ${money(b.cost)}${b.men ? ` · ${men(b.men)} men` : ''} · ${plural(b.months, 'month')}${ud ? `\nAttack ${ud.atk} · Defence ${ud.def} · ${ud.speed} km/day` : ''}${b.err ? `\n⚠ ${b.err}` : ''}`}
      >
        <span class="bb-name">{b.kind === 'land' && <span class="unit-chip">{TYPE_CODE[b.id] ?? ud?.short}</span>} {b.name}</span>
        <span class="bb-cost">{money(b.cost)}</span>
      </button>
    );
  };
  return (
    <PanelShell title="Military" icon="military">
      <div class="kv-grid">
        <KV k="Divisions" v={String(mine.length)} />
        <KV k="Men under arms" v={men(mine.reduce((a, u) => a + (unitDef(u.type)?.men ?? 12000) * (u.str / 100), 0))} />
        <KV k="Manpower available" v={men(me.manpower)} />
        <KV k="Industrial capacity / month" v={money(me.acc.capacity)} tip="How much equipment the factories can turn out each month" />
      </div>
      <div class="res-row">
        {Object.entries(byType).map(([t, c]) => (
          <span class="res-pill">
            {unitDef(t)?.name ?? t} <b>{c}</b>
          </span>
        ))}
      </div>
      <div class="section-title">Raise divisions <span class="muted">(at the capital, or from a province's panel)</span></div>
      <div class="build-grid">{me.build.filter((b) => b.kind === 'land').map(build)}</div>
      <div class="section-title">Navy <span class="muted">· {me.navy.map((c, i) => `${c} ${shipNames[i].toLowerCase()}`).join(', ')}</span></div>
      <div class="build-grid">{me.build.filter((b) => b.kind === 'ship').map(build)}</div>
      <div class="section-title">Air force <span class="muted">· {me.air.map((c, i) => `${c} ${airNames[i].toLowerCase()}`).join(', ')}</span></div>
      <div class="build-grid">{me.build.filter((b) => b.kind === 'air').map(build)}</div>
      <div class="section-title">In production</div>
      {me.production.length === 0 && <div class="muted small">Nothing in production.</div>}
      {me.production.map((it, i) => (
        <div class="queue-row">
          <span>{it.name}</span>
          <span class="muted">{it.prov > 0 ? provName(it.prov) : ''}</span>
          <span class="bar small"><i style={{ width: `${(1 - it.months / it.total) * 100}%` }} /></span>
          <span class="muted">{Math.ceil(it.months)}mo</span>
          <button class="btn tiny ghost" onClick={() => act('cancelBuild', { index: i })} data-tip="Cancel">
            ✕
          </button>
        </div>
      ))}
      <div class="section-title">Our armies</div>
      {[...stacks].sort((a, b) => b[1].length - a[1].length).map(([prov, ids]) => (
        <div class="queue-row clickable" onClick={() => { selectUnits(ids); focusProvince(prov); }}>
          <span>{provName(prov)}</span>
          <span class="muted">{plural(ids.length, 'division')}</span>
        </div>
      ))}
    </PanelShell>
  );
}

// ---- research --------------------------------------------------------------------------------------

function ResearchPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const cur = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const byId = new Map(me.techs.map((t) => [t.id, t]));
  return (
    <PanelShell title="Research" icon="research" wide>
      <div class="card research-cur">
        {cur ? (
          <>
            <div class="card-title">{cur.name}</div>
            <div class="bar"><i style={{ width: `${Math.min(100, (me.researchProgress / Math.max(1, me.researchCost)) * 100)}%` }} /></div>
            <div class="muted small">
              {Math.round(me.researchProgress)} / {Math.round(me.researchCost)} · +{me.acc.research.toFixed(1)} a month · about{' '}
              {Math.ceil((me.researchCost - me.researchProgress) / Math.max(0.1, me.acc.research))} months
            </div>
          </>
        ) : (
          <div class="bad">Nothing is being researched — choose a technology below.</div>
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

const ACTIONS: { id: string; label: string; tip: string }[] = [
  { id: 'Improve', label: 'Improve relations', tip: '+15 relations' },
  { id: 'Alliance', label: 'Propose alliance', tip: 'Invite them into our alliance, or ask to join theirs' },
  { id: 'Guarantee', label: 'Guarantee independence', tip: 'We will join any war declared on them' },
  { id: 'Access', label: 'Request military access', tip: 'Our armies may move through their territory' },
  { id: 'Nap', label: 'Non-aggression pact', tip: 'Neither side may attack for five years' },
  { id: 'Justify', label: 'Justify war goal', tip: 'Build a pretext over some months, so we can attack without disgrace' },
  { id: 'Denounce', label: 'Denounce', tip: '−25 relations, +3 war support' },
  { id: 'RevokeGuarantee', label: 'Revoke guarantee', tip: 'End our guarantee of their independence' },
  { id: 'LeaveFaction', label: 'Leave alliance', tip: 'Quit the alliance we share with them' },
];

function DiplomacyPanel() {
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
  }, [v, me]);
  const rank = (t: Tag) => (atWar(me, t) ? 1000 : 0) + (sameFaction(me, t) ? 500 : 0) + (neighbours.has(t) ? 200 : 0) + (v.nations[t].major ? 100 : 0) + Math.abs(v.rel?.[t] ?? 0);
  const list = Object.values(v.nations).filter((n) => n.alive && n.tag !== me && (!q || n.name.toLowerCase().includes(q.toLowerCase()))).sort((a, b) => rank(b.tag) - rank(a.tag));
  return (
    <PanelShell title="Diplomacy" icon="diplomacy" wide>
      <div class="diplo">
        <div class="diplo-list">
          <input class="search" placeholder="Search nations…" value={q} onInput={(e) => setQ((e.target as HTMLInputElement).value)} />
          {list.map((n) => {
            const rel = v.rel?.[n.tag] ?? 0;
            const war = atWar(me, n.tag);
            const ally = sameFaction(me, n.tag) || warAllies(me).has(n.tag);
            return (
              <button class={`dl-row ${target === n.tag ? 'active' : ''}`} onClick={() => store.set({ diploTarget: n.tag })}>
                <img class="flag xs" src={flagURL(n.flag)} />
                <span class="dl-name">{n.name}</span>
                {war && <span class="tag bad">war</span>}
                {ally && <span class="tag good">ally</span>}
                <span class={`dl-rel ${rel >= 0 ? 'pos' : 'neg'}`}>{signed(rel, 0)}</span>
              </button>
            );
          })}
        </div>
        <div class="diplo-detail">{target ? <NationPanel tag={target} /> : <div class="muted">Choose a nation.</div>}</div>
      </div>
    </PanelShell>
  );
}

function NationPanel({ tag }: { tag: Tag }) {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const n = v.nations[tag];
  const d = useMemo(() => call<NationDetail>('nation', { tag }), [tag, v]);
  const [msg, setMsg] = useState('');
  const doAct = (a: string) => {
    const res = tryCall<{ ok: boolean; msg: string; view: View }>('diplo', { target: tag, action: a });
    if (res.data?.view) applyView(res.data.view);
    const text = res.data?.msg ?? res.error ?? '';
    setMsg(text);
    store.toast(text, res.data?.ok ? 'good' : 'bad');
  };
  const warErr = d.actions.War;
  const myWars = v.wars.filter((w) => {
    const a = w.attackers.includes(me) ? 'A' : w.defenders.includes(me) ? 'D' : null;
    const b = w.attackers.includes(tag) ? 'A' : w.defenders.includes(tag) ? 'D' : null;
    return a && b && a !== b;
  });
  return (
    <div class="nd">
      <div class="nd-head">
        <img class="flag big" src={flagURL(n.flag, 90, 60)} />
        <div>
          <div class="nd-name">{n.name}</div>
          <div class="muted">{s.cat!.govNames[d.gov]}</div>
          <div class={d.relation >= 0 ? 'good' : 'bad'}>
            {d.relWord} ({signed(d.relation, 0)})
          </div>
        </div>
        <button class="btn tiny ghost" onClick={() => d.capital && focusProvince(d.capital, 50)}>
          Locate
        </button>
      </div>
      <div class="kv-grid">
        <KV k="Provinces" v={String(d.provinces)} />
        <KV k="Factories" v={String(d.factories)} />
        <KV k="GDP / year" v={money(d.gdp)} />
        <KV k="Divisions" v={d.divisions < 0 ? '? (no intelligence)' : String(d.divisions)} />
        <KV k="Men under arms" v={d.men < 0 ? '?' : men(d.men)} />
        <KV k="Stability" v={`${d.stability}%`} />
      </div>
      <div class="small">{d.faction ? `Member of the ${d.faction.name}` : 'In no alliance'}</div>
      {d.guaranteedByUs && <div class="small good">We guarantee their independence.</div>}
      {d.guaranteesUs && <div class="small good">They guarantee our independence.</div>}
      {v.me?.justify?.target === tag && <div class="small">Justifying a war goal: {plural(v.me.justify.months, 'month')} left</div>}
      {d.justified && !d.atWar && <div class="small bad">We have a war goal against them.</div>}
      <div class="nd-actions">
        {ACTIONS.map((a) => {
          const err = d.actions[a.id];
          if ((a.id === 'RevokeGuarantee' || a.id === 'LeaveFaction') && err) return null;
          return (
            <button class="btn small" disabled={!!err} onClick={() => doAct(a.id)} data-tip={`${a.tip}\nCost: ${s.cat!.diploCost[a.id] ?? 0} political power${err ? `\n⚠ ${err}` : ''}`}>
              {a.label}
            </button>
          );
        })}
      </div>
      <div class="nd-intel" data-tip="Intelligence networks reveal their armies, their strength and their plans">
        <span>Intelligence</span>
        {s.cat!.intelLevels.map((l, i) => (
          <button class={`btn tiny ${d.intelLevel === i ? 'primary' : ''}`} onClick={() => act('intel', { target: tag, level: i })}>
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
          Declare war{d.justified ? '' : ' (no war goal!)'}
        </button>
      )}
      {myWars.map((w) => (
        <button class="btn wide" onClick={() => store.set({ panel: 'wars', peaceWar: w.id })}>
          Negotiate peace — {w.name}
        </button>
      ))}
      {msg && <div class="small muted">{msg}</div>}
    </div>
  );
}

// ---- wars and peace ------------------------------------------------------------------------------

function WarsPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const mine = v.wars.filter((w) => w.attackers.includes(me) || w.defenders.includes(me));
  const others = v.wars.filter((w) => !mine.includes(w));
  const peace = s.ui.peaceWar ? v.wars.find((w) => w.id === s.ui.peaceWar) : null;
  return (
    <PanelShell title="Wars" icon="wars" wide>
      {mine.length === 0 && <div class="muted">We are at peace.</div>}
      {mine.map((w) => <WarCard w={w} />)}
      {others.length > 0 && <div class="section-title">Wars elsewhere</div>}
      {others.map((w) => <WarCard w={w} compact />)}
      {peace && <PeaceDialog war={peace} />}
    </PanelShell>
  );
}

function WarCard({ w, compact }: { w: WarView; compact?: boolean }) {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const side = w.attackers.includes(me) ? 'A' : w.defenders.includes(me) ? 'D' : null;
  const my = side === 'D' ? -w.score : w.score;
  const leader = side === 'A' ? w.leaderA : side === 'D' ? w.leaderD : null;
  return (
    <div class="card war-card">
      <div class="card-title">
        {w.name} <span class="muted small">since {fmtDate(w.started)}</span>
        {w.total && <span class="tag bad">total war</span>}
      </div>
      <div class="war-sides">
        <div class="ws">{w.attackers.map((t) => v.nations[t] && <img class="flag xs" src={flagURL(v.nations[t].flag)} data-tip={v.nations[t].name} />)}</div>
        <span class="vs">vs</span>
        <div class="ws">{w.defenders.map((t) => v.nations[t] && <img class="flag xs" src={flagURL(v.nations[t].flag)} data-tip={v.nations[t].name} />)}</div>
      </div>
      <div class="warscore" data-tip="War score: occupied territory and battles won">
        <i style={{ left: '50%', width: `${Math.abs(my) / 2}%`, transform: my < 0 ? 'translateX(-100%)' : '', background: my >= 0 ? '#8fcf6b' : '#e0553b' }} />
        <span>{side ? `${signed(my, 0)} for us` : signed(w.score, 0)}</span>
      </div>
      {!compact && side && (
        <div class="war-actions">
          {w.total ? (
            <div class="muted small">A total war — it ends only with a capitulation.</div>
          ) : leader === me ? (
            <button class="btn small" onClick={() => store.set({ peaceWar: w.id })}>
              Negotiate peace
            </button>
          ) : (
            <div class="muted small">{v.nations[leader!]?.name} leads our side and will make the peace.</div>
          )}
        </div>
      )}
    </div>
  );
}

interface PeaceQuote {
  done: boolean;
  cost: number;
  accept: boolean;
  enemyLeader: Tag;
  occupied: { id: number; owner: Tag; vp: number }[];
  score: number;
  view?: View;
}

function PeaceDialog({ war }: { war: WarView }) {
  const s = useStore();
  const v = s.v!;
  const [picked, setPicked] = useState<Set<number>>(new Set());
  const [rep, setRep] = useState(0);
  const q = useMemo(() => call<PeaceQuote>('peaceQuote', { war: war.id, cede: [...picked], rep }), [war.id, picked, rep, v]);
  const lead = v.nations[q.enemyLeader];
  return (
    <div class="modal-back" onClick={() => store.set({ peaceWar: null })}>
      <div class="modal peace-modal" onClick={(e) => e.stopPropagation()}>
        <div class="modal-title">Peace conference — {war.name}</div>
        <div class="small">
          War score {signed(q.score, 0)} · our demands weigh {q.cost} ·{' '}
          {q.accept ? <b class="good">{lead?.name} will accept</b> : <b class="bad">{lead?.name} will refuse</b>}
        </div>
        <div class="section-title">Annex occupied provinces</div>
        <div class="peace-provs">
          {q.occupied.length === 0 && <div class="muted small">We occupy none of their territory.</div>}
          {q.occupied.map((p) => (
            <label class="check">
              <input
                type="checkbox"
                checked={picked.has(p.id)}
                onChange={() => {
                  const n = new Set(picked);
                  n.has(p.id) ? n.delete(p.id) : n.add(p.id);
                  setPicked(n);
                }}
              />
              {provName(p.id)} <span class="muted">({v.nations[p.owner]?.name}, {p.vp} VP)</span>
            </label>
          ))}
        </div>
        <div class="section-title">Reparations for ten years</div>
        <div class="seg">
          {[0, 5, 10, 15, 20].map((x) => (
            <button class={`btn small ${rep === x ? 'primary' : ''}`} onClick={() => setRep(x)}>
              {x ? `${x}% of revenue` : 'None'}
            </button>
          ))}
        </div>
        <div class="modal-actions">
          <button class="btn ghost" onClick={() => store.set({ peaceWar: null })}>
            Cancel
          </button>
          <button
            class="btn primary"
            onClick={() => {
              const r = call<PeaceQuote>('peace', { war: war.id, cede: [...picked], rep });
              if (r.done) {
                applyView(r.view);
                store.toast('Peace is signed.', 'good');
                store.set({ peaceWar: null });
              } else store.toast(`${lead?.name} rejects our terms.`, 'bad');
            }}
          >
            {q.cost ? 'Send our terms' : 'Offer white peace'}
          </button>
        </div>
      </div>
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

function LedgerPanel() {
  const s = useStore();
  const v = s.v!;
  const rows = useMemo(() => call<LedgerRow[]>('ledger'), [v]);
  return (
    <PanelShell title="The World" icon="ledger" wide>
      <table class="ledger">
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
                  <img class="flag xs" src={flagURL(n.flag)} /> {n.name}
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
    </PanelShell>
  );
}

function LogPanel() {
  const s = useStore();
  const v = s.v!;
  const [filter, setFilter] = useState<'all' | 'mine'>('mine');
  const items = v.log.filter((l) => filter === 'all' || !l.tags || (v.player && l.tags.includes(v.player))).slice(-200).reverse();
  return (
    <PanelShell title="Log" icon="log">
      <div class="seg">
        <button class={`btn small ${filter === 'mine' ? 'primary' : ''}`} onClick={() => setFilter('mine')}>
          Our nation
        </button>
        <button class={`btn small ${filter === 'all' ? 'primary' : ''}`} onClick={() => setFilter('all')}>
          The world
        </button>
      </div>
      {items.map((l) => (
        <div class={`log-row ${l.kind.toLowerCase()}`} onClick={() => l.prov && focusProvince(l.prov)}>
          <span class="muted">{fmtDate(l.date)}</span> {l.text}
        </div>
      ))}
    </PanelShell>
  );
}

// ---- roads and railways ------------------------------------------------------------------------------

const VIEWS: { id: RoadView; label: string; tip: string }[] = [
  { id: 'network', label: 'Network', tip: 'Railways (dark, with sleepers) and roads by class' },
  { id: 'people', label: 'Travellers', tip: 'How many people use each link' },
  { id: 'trade', label: 'Trade', tip: 'The value of goods carried' },
  { id: 'wealth', label: 'Wealth', tip: 'The wealth the traffic brings the provinces it links' },
  { id: 'military', label: 'Military', tip: 'Troop movements' },
];

const BUILD: { kind: 'road' | 'rail'; level: number; label: string; tip: string }[] = [
  { kind: 'road', level: 1, label: 'Dirt track', tip: 'Cheap and quick to build; slow going, and mud in the wet season' },
  { kind: 'road', level: 2, label: 'Paved road', tip: 'All-weather road: marching troops and lorries move well' },
  { kind: 'road', level: 3, label: 'Highway', tip: 'Motorway for lorries and armour: the fastest road, and dear' },
  { kind: 'rail', level: 1, label: 'Railway', tip: 'Single track: troops travel ~300 km a day behind the front; trade and industry follow' },
  { kind: 'rail', level: 2, label: 'Double track', tip: 'Double the capacity of a line: needs a single track first' },
];

function RoadsPanel() {
  const s = useStore();
  const r = s.ui.roads;
  const me = s.v!.me!;
  const q = roadQuote();
  return (
    <PanelShell title="Roads & Railways" icon="rail">
      <div class="small muted">
        The network carries troops, trade and people. In peacetime armies must keep to roads and railways; only in a war zone may they cross open
        country. Trains are fastest — well behind the front.
      </div>
      <div class="section-title">View</div>
      <div class="seg wrap">
        {VIEWS.map((vw) => (
          <button class={`btn small ${r.view === vw.id ? 'primary' : ''}`} onClick={() => setRoadView(vw.id)} data-tip={vw.tip}>
            {vw.label}
          </button>
        ))}
      </div>
      <div class="road-legend small">
        {r.view === 'network' ? (
          <>
            <span><i class="lg rail" /> Railway</span>
            <span><i class="lg hw" /> Highway</span>
            <span><i class="lg rd" /> Paved road</span>
            <span><i class="lg tr" /> Dirt track</span>
          </>
        ) : (
          <span class="muted">Thicker and brighter lines carry more.</span>
        )}
      </div>
      <div class="section-title">Build</div>
      <div class="build-grid">
        {BUILD.map((b) => (
          <button class={`build-btn ${r.build?.kind === b.kind && r.build.level === b.level ? 'active' : ''}`} onClick={() => setRoadBuild(r.build?.kind === b.kind && r.build.level === b.level ? null : b)} data-tip={b.tip}>
            <span class="bb-name"><Icon name={b.kind === 'rail' ? 'rail' : 'build'} size={14} /> {b.label}</span>
          </button>
        ))}
      </div>
      {r.build && (
        <div class="card">
          {!r.from && <div class="small">Click the province the new line starts from.</div>}
          {r.from > 0 && !r.to && <div class="small">From <b>{provName(r.from)}</b> — now click where it should lead. Right-click to cancel.</div>}
          {r.from > 0 && r.to > 0 && q && (
            <>
              <div class="small">
                <b>{provName(r.from)}</b> → <b>{provName(r.to)}</b>
              </div>
              {q.error ? (
                <div class="small bad">{q.error}</div>
              ) : (
                <>
                  <KV k="Length" v={`${Math.round(q.km).toLocaleString('en')} km`} />
                  <KV k="Cost" v={money(q.cost)} bad={q.cost > me.treasury} tip={`About ${money(q.cost / Math.max(1, q.km))} per km`} />
                  <KV k="Time" v={plural(q.months, 'month')} />
                  <div class="small muted">Through {(q.path ?? []).map(provName).join(' → ')}</div>
                  <button class="btn primary wide" onClick={() => buildRoad()}>
                    Begin construction
                  </button>
                </>
              )}
            </>
          )}
        </div>
      )}
      {me.roadProjects.length > 0 && <div class="section-title">Under construction</div>}
      {me.roadProjects.map((p) => (
        <div class="queue-row">
          <span>{p.rail ? (p.level === 2 ? 'Double track' : 'Railway') : s.cat!.roadNames[p.level]}</span>
          <span class="muted">{provName(p.a)} – {provName(p.b)}</span>
          <span class="bar small"><i style={{ width: `${(p.done / Math.max(1, p.total)) * 100}%` }} /></span>
        </div>
      ))}
    </PanelShell>
  );
}

export function Panels() {
  const s = useStore();
  if (!s.v?.me) return null;
  switch (s.ui.panel) {
    case 'politics':
      return <PoliticsPanel />;
    case 'economy':
      return <EconomyPanel />;
    case 'military':
      return <MilitaryPanel />;
    case 'research':
      return <ResearchPanel />;
    case 'diplomacy':
      return <DiplomacyPanel />;
    case 'wars':
      return <WarsPanel />;
    case 'ledger':
      return <LedgerPanel />;
    case 'log':
      return <LogPanel />;
    case 'roads':
      return <RoadsPanel />;
    case 'help':
      return <HelpModal onClose={() => store.set({ panel: null })} />;
    default:
      return null;
  }
}
