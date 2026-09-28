import { useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { focusProvince, selectUnits, syncAll } from '../app/controller';
import type { GameState, Nation, Tag, War } from '../game/types';
import { LAWS, LAW_CATEGORIES } from '../data/laws';
import { TECHS, TECH_CATEGORIES, TECH_BY_ID } from '../data/techs';
import { LAND_UNITS, SHIPS, AIRCRAFT, buildCost } from '../data/units';
import { canChangeLaw, changeLaw, politicsBreakdown } from '../game/politics';
import {
  CONSTRUCTION, availableTechs, canBuild, canConstruct, canResearch, computeEconomy, constructionCost, constructionSlots, queueBuild,
  queueConstruction, setResearch, techCost, resourceActive,
} from '../game/economy';
import { DIPLO_COST, aiAcceptsPeace, diploCheck, doDiplomacy, endWar, isJustified, peaceCost, sideLeader, warScore, type DiploAction, type PeaceTerms } from '../game/diplomacy';
import { airPower, armyStrength, atWar, divisionCount, factionOf, navalPower, relationWord, sameFaction, sideOf, totalVP, unitsOf, warAllies } from '../game/query';
import { GOV_IDEOLOGY, GOV_NAMES, IDEOLOGY_NAMES, fmtDate, fmtManpower, getRel, nowIndex, signed } from '../game/util';
import { scoreOf } from '../game/turn';
import { flagURL } from './flags';
import { Icon } from './icons';
import { HelpModal } from './Menu';

function PanelShell({ title, icon, children, wide }: { title: string; icon: string; children: any; wide?: boolean }) {
  return (
    <div class={`side-panel panel-glass ${wide ? 'wide' : ''}`}>
      <div class="sp-head">
        <Icon name={icon} size={20} />
        <span>{title}</span>
        <button class="close" onClick={() => store.set({ panel: null })}>
          <Icon name="close" size={16} />
        </button>
      </div>
      <div class="sp-body">{children}</div>
    </div>
  );
}

const IDE_COL: Record<string, string> = { lib: '#4a86c8', con: '#9a7ac0', soc: '#c8463a', nat: '#6b5a3f' };
const refresh = () => {
  syncAll();
  store.bump();
};

// ---- Politics --------------------------------------------------------------------------------

function PoliticsPanel() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const pb = politicsBreakdown(g, g.player);
  const ruling = GOV_IDEOLOGY[n.gov];
  const f = factionOf(g, g.player);
  return (
    <PanelShell title="Politics" icon="politics">
      <div class="card">
        <div class="card-title">{GOV_NAMES[n.gov]}</div>
        <div class="ide-bar">
          {(['lib', 'con', 'soc', 'nat'] as const).map((k) => (
            <i style={{ width: `${n.pop[k]}%`, background: IDE_COL[k] }} data-tip={`${IDEOLOGY_NAMES[k]}: ${n.pop[k].toFixed(1)}%`} />
          ))}
        </div>
        <div class="ide-legend">
          {(['lib', 'con', 'soc', 'nat'] as const).map((k) => (
            <span class={k === ruling ? 'ruling' : ''}>
              <b style={{ background: IDE_COL[k] }} />
              {IDEOLOGY_NAMES[k]} {n.pop[k].toFixed(0)}%
            </span>
          ))}
        </div>
        <div class="muted small">If stability falls below 22% while another ideology holds 40% support, a revolution may install it in power.</div>
      </div>
      <div class="two-col">
        <Meter label="Stability" value={n.stability} target={n.last.stabilityTarget} rows={pb.stability} />
        <Meter label="War support" value={n.warSupport} target={n.last.warSupportTarget} rows={pb.warSupport} />
      </div>
      <div class="section-title">Laws <span class="muted">· {n.pp.toFixed(0)} political power</span></div>
      {LAW_CATEGORIES.map((cat) => (
        <div class="law-cat">
          <div class="law-cat-name" data-tip={cat.desc}>
            {cat.name}
          </div>
          <div class="law-options">
            {LAWS.filter((l) => l.cat === cat.id).map((l) => {
              const active = n.laws[cat.id] === l.id;
              const err = active ? null : canChangeLaw(g, g.player, l.id);
              const eff = Object.entries(l.effects).map(([k, v]) => `${k}: ${typeof v === 'number' && Math.abs(v) < 1 ? signed(v * 100, 0) + '%' : signed(v as number, 0)}`);
              if (l.conscription) eff.unshift(`Conscription: ${(l.conscription * 100).toFixed(1)}% of population`);
              return (
                <button
                  class={`law ${active ? 'active' : ''}`}
                  disabled={!active && !!err}
                  onClick={() => !active && changeLaw(g, g.player, l.id) && refresh()}
                  data-tip={`${l.name}\n${l.desc}\n${eff.join('\n')}${active ? '\n✓ In force' : `\nCost: ${l.cost} political power${err ? `\n⚠ ${err}` : ''}`}`}
                >
                  {l.name}
                </button>
              );
            })}
          </div>
        </div>
      ))}
      <div class="section-title">National situation</div>
      {n.modifiers.length === 0 && <div class="muted small">No special circumstances.</div>}
      {n.modifiers.map((m) => (
        <div class="modifier" data-tip={Object.entries(m.effects).map(([k, v]) => `${k}: ${Math.abs(v as number) < 1 ? signed((v as number) * 100, 0) + '%' : signed(v as number, 0)}`).join('\n')}>
          {m.name}
          <span class="muted">{m.months < 0 ? 'permanent' : `${m.months} months`}</span>
        </div>
      ))}
      <div class="section-title">Alliances</div>
      <div class="small">
        {f ? (
          <>
            Member of the <b>{f.name}</b>: {f.members.map((t) => g.nations[t]?.name).join(', ')}
          </>
        ) : (
          'We stand alone.'
        )}
      </div>
      {n.guarantees.length > 0 && <div class="small">We guarantee: {n.guarantees.map((t) => g.nations[t]?.name).join(', ')}</div>}
      {n.wargoals.length > 0 && <div class="small">War goals against: {n.wargoals.map((t) => g.nations[t]?.name).join(', ')}</div>}
      {n.reparations.map((r) => (
        <div class="small bad">
          Paying {Math.round(r.share * 100)}% of income to {g.nations[r.to]?.name} for {Math.ceil(r.months / 12)} more years
        </div>
      ))}
    </PanelShell>
  );
}

function Meter({ label, value, target, rows }: { label: string; value: number; target: number; rows: [string, number][] }) {
  return (
    <div class="card meter" data-tip={[`${label} → ${target.toFixed(0)}%`, ...rows.map(([k, v]) => `${k}: ${signed(v, 0)}`)].join('\n')}>
      <div class="meter-l">{label}</div>
      <div class="meter-v">{value.toFixed(0)}%</div>
      <div class="bar">
        <i style={{ width: `${value}%`, background: value > 60 ? '#7fd36b' : value > 30 ? '#e6c14a' : '#e0553b' }} />
        <em style={{ left: `${target}%` }} />
      </div>
      <div class="muted small">trending to {target.toFixed(0)}%</div>
    </div>
  );
}

// ---- Economy ----------------------------------------------------------------------------------

function EconomyPanel() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const e = computeEconomy(g, g.player);
  const slots = constructionSlots(g, g.player);
  const owned = g.provinces.filter((p) => p.id && p.owner === g.player && p.controller === g.player);
  const suggestions = owned
    .filter((p) => !canConstruct(g, g.player, p.id, 'factory') || canConstruct(g, g.player, p.id, 'factory')?.startsWith('Needs '))
    .filter((p) => p.ind < p.dev + 2)
    .sort((a, b) => b.dev - a.dev || a.ind - b.ind)
    .slice(0, 6);
  const devs = owned.filter((p) => p.dev < 10).sort((a, b) => b.pop - a.pop).slice(0, 4);
  const res = { coal: 0, iron: 0, oil: 0, gold: 0 } as Record<string, number>;
  for (const p of owned) if (p.res && resourceActive(p, g.date.y)) res[p.res]++;
  return (
    <PanelShell title="Economy" icon="economy">
      <div class="kv-grid">
        <KV k="Tax & trade income" v={`+${e.income.toFixed(1)}`} />
        <KV k="Upkeep" v={`−${e.upkeep.toFixed(1)}`} />
        {e.reparationsOut > 0 && <KV k="Reparations" v={`−${e.reparationsOut.toFixed(1)}`} bad />}
        {e.oilImportCost > 0 && <KV k="Oil imports" v={`−${e.oilImportCost.toFixed(1)}`} />}
        <KV k="Net money / month" v={signed(e.net)} bad={e.net < 0} />
        <KV k="Industry / month" v={`+${e.industry.toFixed(1)}`} />
        <KV k="Factories" v={e.factories.toFixed(0)} />
        <KV k="Research / month" v={e.research.toFixed(1)} />
      </div>
      {e.resourceNote && <div class="small bad">{e.resourceNote}</div>}
      {e.blockaded && <div class="small bad">Enemy fleets blockade our ports: −25% trade income.</div>}
      <div class="res-row">
        {Object.entries(res).map(([k, v]) => (
          <span class="res-pill" data-tip={k === 'coal' || k === 'iron' ? 'Coal and iron boost industry (+2% each, max 20%). Industrial nations lacking either suffer.' : k === 'oil' ? 'Oil fuels armour, aircraft and modern fleets.' : 'Each gold field yields +2 money per month.'}>
            {k} <b>{v}</b>
          </span>
        ))}
      </div>
      <div class="section-title">
        Construction <span class="muted">· {n.construction.length}/{slots} slots</span>
      </div>
      {n.construction.length === 0 && <div class="muted small">Nothing under construction. Build factories to grow your industry.</div>}
      {n.construction.map((c) => (
        <div class="queue-row" onClick={() => focusProvince(c.prov)}>
          <span>{CONSTRUCTION[c.kind].name}</span>
          <span class="muted">{g.provinces[c.prov].name}</span>
          <span class="bar small"><i style={{ width: `${(1 - c.months / c.total) * 100}%` }} /></span>
          <span class="muted">{Math.ceil(c.months)}mo</span>
        </div>
      ))}
      <div class="section-title">Suggested factories</div>
      {suggestions.map((p) => (
        <BuildRow g={g} prov={p.id} kind="factory" label={`${p.name} (dev ${p.dev}, ${p.ind} factories)`} />
      ))}
      <div class="section-title">Develop populous provinces</div>
      {devs.map((p) => (
        <BuildRow g={g} prov={p.id} kind="develop" label={`${p.name} (dev ${p.dev}, ${p.pop.toFixed(1)}M people)`} />
      ))}
    </PanelShell>
  );
}

function BuildRow({ g, prov, kind, label }: { g: GameState; prov: number; kind: 'factory' | 'develop'; label: string }) {
  const err = canConstruct(g, g.player, prov, kind);
  const cost = constructionCost(g, g.player, prov, kind);
  return (
    <div class="queue-row">
      <span class="link" onClick={() => focusProvince(prov)}>
        {label}
      </span>
      <button class="btn tiny" disabled={!!err} data-tip={err ?? `${cost.money} money${cost.industry ? `, ${cost.industry} industry` : ''}`} onClick={() => queueConstruction(g, g.player, prov, kind) && refresh()}>
        Build
      </button>
    </div>
  );
}

function KV({ k, v, bad }: { k: string; v: string; bad?: boolean }) {
  return (
    <div class="kv">
      <span>{k}</span>
      <b class={bad ? 'bad' : ''}>{v}</b>
    </div>
  );
}

// ---- Military ----------------------------------------------------------------------------------

function MilitaryPanel() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const mine = unitsOf(g, g.player);
  const byType: Record<string, number> = {};
  for (const u of mine) byType[u.type] = (byType[u.type] ?? 0) + 1;
  const stacks = new Map<number, number[]>();
  for (const u of mine) {
    if (u.transit) continue;
    const l = stacks.get(u.prov) ?? [];
    l.push(u.id);
    stacks.set(u.prov, l);
  }
  const rivals = Object.values(g.nations).filter((x) => x.alive).sort((a, b) => navalPower(g, b.tag) - navalPower(g, a.tag)).slice(0, 5);
  const build = (kind: string) => {
    const err = canBuild(g, g.player, kind);
    const c = buildCost(kind as any);
    const desc = kind in LAND_UNITS ? LAND_UNITS[kind as 'inf'].desc : kind in SHIPS ? SHIPS[kind as 'bb'].desc : AIRCRAFT[kind as 'ftr'].desc;
    return (
      <button
        class="build-btn"
        disabled={!!err}
        onClick={() => queueBuild(g, g.player, kind, kind in LAND_UNITS ? n.capital : -1) && refresh()}
        data-tip={`${c.name}\n${desc}\nCost: ${c.industry} industry, ${c.money} money${c.manpower ? `, ${c.manpower}k men` : ''}\n${c.months} months${err ? `\n⚠ ${err}` : ''}`}
      >
        <span class="bb-name">{c.name}</span>
        <span class="bb-cost">
          {c.industry}⚙ {c.money}$
        </span>
      </button>
    );
  };
  return (
    <PanelShell title="Military" icon="military">
      <div class="kv-grid">
        <KV k="Divisions" v={String(mine.length)} />
        <KV k="Manpower" v={fmtManpower(n.manpower)} />
        <KV k="Naval power" v={navalPower(g, g.player).toFixed(0)} />
        <KV k="Air power" v={airPower(g, g.player).toFixed(0)} />
      </div>
      <div class="res-row">
        {Object.entries(byType).map(([t, c]) => (
          <span class="res-pill">
            {LAND_UNITS[t as 'inf'].name} <b>{c}</b>
          </span>
        ))}
      </div>
      <div class="section-title">Raise divisions <span class="muted">(deploy at the capital, or recruit from a province panel)</span></div>
      <div class="build-grid">{Object.keys(LAND_UNITS).map(build)}</div>
      <div class="section-title">Fleet <span class="muted">· {n.navy.bb} battleships, {n.navy.cr} cruisers, {n.navy.sub} submarines, {n.navy.cv} carriers</span></div>
      <div class="build-grid">{Object.keys(SHIPS).map(build)}</div>
      <div class="section-title">Air force <span class="muted">· {n.air.ftr} fighter, {n.air.bmb} bomber wings</span></div>
      <div class="build-grid">{Object.keys(AIRCRAFT).map(build)}</div>
      <div class="section-title">Production queue</div>
      {n.production.length === 0 && <div class="muted small">Nothing in production.</div>}
      {n.production.map((it) => (
        <div class="queue-row">
          <span>{buildCost(it.kind).name}</span>
          <span class="muted">{it.prov > 0 ? g.provinces[it.prov].name : ''}</span>
          <span class="bar small"><i style={{ width: `${(1 - it.months / it.total) * 100}%` }} /></span>
          <span class="muted">{it.months}mo</span>
        </div>
      ))}
      <div class="section-title">Great fleets of the world</div>
      {rivals.map((r) => (
        <div class="queue-row">
          <img class="flag xs" src={flagURL(r.flag)} />
          <span>{r.name}</span>
          <span class="muted">{r.navy.bb} BB · {r.navy.cr} CR</span>
          <b>{navalPower(g, r.tag).toFixed(0)}</b>
        </div>
      ))}
      <div class="section-title">Armies</div>
      {[...stacks].sort((a, b) => b[1].length - a[1].length).map(([prov, ids]) => (
        <div class="queue-row clickable" onClick={() => { selectUnits(ids); focusProvince(prov); }}>
          <span>{g.provinces[prov].name}</span>
          <span class="muted">{ids.length} div.</span>
        </div>
      ))}
    </PanelShell>
  );
}

// ---- Research --------------------------------------------------------------------------------

function ResearchPanel() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const e = computeEconomy(g, g.player);
  const cur = n.research.tech ? TECH_BY_ID[n.research.tech] : null;
  return (
    <PanelShell title="Research" icon="research" wide>
      <div class="card research-cur">
        {cur ? (
          <>
            <div class="card-title">{cur.name}</div>
            <div class="bar"><i style={{ width: `${Math.min(100, (n.research.progress / techCost(g, n, cur.id)) * 100)}%` }} /></div>
            <div class="muted small">
              {Math.round(n.research.progress)} / {techCost(g, n, cur.id)} · +{e.research.toFixed(1)} per month · about {Math.ceil((techCost(g, n, cur.id) - n.research.progress) / e.research)} months
            </div>
          </>
        ) : (
          <div class="bad">No research selected — pick a technology below. ({availableTechs(n).length} available)</div>
        )}
      </div>
      <div class="tech-cols">
        {TECH_CATEGORIES.map((c) => (
          <div class="tech-col">
            <div class="tech-col-name">{c.name}</div>
            {TECHS.filter((t) => t.cat === c.id).map((t) => {
              const done = n.techs.includes(t.id);
              const active = n.research.tech === t.id;
              const avail = canResearch(n, t.id);
              const ahead = t.year > g.date.y;
              const eff = Object.entries(t.effects).map(([k, v]) => `${k}: ${Math.abs(v as number) < 1 ? signed((v as number) * 100, 0) + '%' : signed(v as number, 0)}`);
              return (
                <button
                  class={`tech ${done ? 'done' : active ? 'active' : avail ? 'avail' : 'locked'} ${ahead && !done ? 'ahead' : ''}`}
                  disabled={done || (!avail && !active)}
                  onClick={() => { setResearch(g, g.player, active ? null : t.id); refresh(); }}
                  data-tip={`${t.name} (${t.year})\n${t.desc}\n${eff.join('\n')}${t.unlock ? `\nUnlocks ${buildCost(t.unlock as any).name}` : ''}${done ? '\n✓ Researched' : `\nCost ${techCost(g, n, t.id)}${ahead ? ' (ahead of its time: +40% per year)' : ''}`}${t.req?.length ? `\nRequires: ${t.req.map((r) => TECH_BY_ID[r].name).join(', ')}` : ''}`}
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

// ---- Diplomacy ---------------------------------------------------------------------------------

const ACTIONS: { id: DiploAction; label: string; tip: string }[] = [
  { id: 'improve', label: 'Improve relations', tip: '+15 relations' },
  { id: 'alliance', label: 'Propose alliance', tip: 'Invite them into our faction, or ask to join theirs' },
  { id: 'guarantee', label: 'Guarantee independence', tip: 'We will join any war declared on them' },
  { id: 'access', label: 'Request military access', tip: 'Our armies may pass through their land' },
  { id: 'nap', label: 'Non-aggression pact', tip: 'Neither side may declare war for 5 years' },
  { id: 'justify', label: 'Justify war goal', tip: 'Fabricate a claim over 6 months so we can declare war without penalties' },
  { id: 'denounce', label: 'Denounce', tip: '−25 relations, +3 war support' },
  { id: 'revoke_guarantee', label: 'Revoke guarantee', tip: 'Withdraw our guarantee' },
];

function DiplomacyPanel() {
  const s = useStore();
  const g = s.g!;
  const [q, setQ] = useState('');
  const me = g.player;
  const target = s.ui.diploTarget && g.nations[s.ui.diploTarget]?.alive ? s.ui.diploTarget : null;
  const neighbours = new Set<Tag>();
  for (const p of g.provinces) if (p.id && p.owner === me) for (const nb of p.neighbors) neighbours.add(g.provinces[nb].owner);
  const list = Object.values(g.nations)
    .filter((n) => n.alive && n.tag !== me && (!q || n.name.toLowerCase().includes(q.toLowerCase())))
    .sort((a, b) => rank(b) - rank(a));
  function rank(n: Nation) {
    return (atWar(g, me, n.tag) ? 1000 : 0) + (sameFaction(g, me, n.tag) ? 500 : 0) + (neighbours.has(n.tag) ? 200 : 0) + (n.major ? 100 : 0) + Math.abs(getRel(g, me, n.tag));
  }
  return (
    <PanelShell title="Diplomacy" icon="diplomacy" wide>
      <div class="diplo">
        <div class="diplo-list">
          <input class="search" placeholder="Search nations…" value={q} onInput={(e) => setQ((e.target as HTMLInputElement).value)} />
          {list.map((n) => {
            const rel = getRel(g, me, n.tag);
            const war = atWar(g, me, n.tag);
            const ally = sameFaction(g, me, n.tag) || warAllies(g, me).has(n.tag);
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
        <div class="diplo-detail">{target ? <NationDetail tag={target} /> : <div class="muted">Select a nation.</div>}</div>
      </div>
    </PanelShell>
  );
}

function NationDetail({ tag }: { tag: Tag }) {
  const s = useStore();
  const g = s.g!;
  const me = g.player;
  const n = g.nations[tag];
  const rel = getRel(g, me, tag);
  const f = factionOf(g, tag);
  const war = atWar(g, me, tag);
  const e = computeEconomy(g, tag);
  const [msg, setMsg] = useState('');
  const act = (a: DiploAction) => {
    const r = doDiplomacy(g, me, tag, a);
    setMsg(r.msg);
    store.toast(r.msg, r.ok ? 'good' : 'bad');
    refresh();
  };
  const warErr = diploCheck(g, me, tag, 'war');
  const justified = isJustified(g, me, tag);
  const myWars = g.wars.filter((w) => (sideOf(w, me) && sideOf(w, tag) && sideOf(w, me) !== sideOf(w, tag)));
  return (
    <div class="nd">
      <div class="nd-head">
        <img class="flag big" src={flagURL(n.flag, 90, 60)} />
        <div>
          <div class="nd-name">{n.name}</div>
          <div class="muted">{GOV_NAMES[n.gov]}</div>
          <div class={rel >= 0 ? 'good' : 'bad'}>
            {relationWord(rel)} ({signed(rel, 0)})
          </div>
        </div>
        <button class="btn tiny ghost" onClick={() => n.capital && focusProvince(n.capital, 60)}>
          Locate
        </button>
      </div>
      <div class="kv-grid">
        <KV k="Divisions" v={String(divisionCount(g, tag))} />
        <KV k="Army strength" v={armyStrength(g, tag).toFixed(0)} />
        <KV k="Industry / month" v={e.industry.toFixed(1)} />
        <KV k="Naval power" v={navalPower(g, tag).toFixed(0)} />
        <KV k="Stability" v={`${n.stability.toFixed(0)}%`} />
        <KV k="War support" v={`${n.warSupport.toFixed(0)}%`} />
      </div>
      <div class="small">{f ? `Member of the ${f.name}` : 'Not in any alliance'}</div>
      {g.nations[me].guarantees.includes(tag) && <div class="small good">We guarantee their independence.</div>}
      {n.guarantees.includes(me) && <div class="small good">They guarantee our independence.</div>}
      {g.nations[me].justify?.target === tag && <div class="small">Justifying a war goal: {g.nations[me].justify!.months} months left</div>}
      {justified && !war && <div class="small bad">We have a war goal against them.</div>}
      <div class="nd-actions">
        {ACTIONS.map((a) => {
          const err = diploCheck(g, me, tag, a.id);
          if (a.id === 'revoke_guarantee' && err) return null;
          return (
            <button class="btn small" disabled={!!err} onClick={() => act(a.id)} data-tip={`${a.tip}\nCost: ${DIPLO_COST[a.id]} political power${err ? `\n⚠ ${err}` : ''}`}>
              {a.label}
            </button>
          );
        })}
      </div>
      {!war && (
        <button
          class="btn danger wide"
          disabled={!!warErr}
          onClick={() => {
            if (!justified && !confirm(`Declare war on ${n.name} without a war goal? Stability −10, war support −5 and the world will think less of us.`)) return;
            act('war');
          }}
          data-tip={warErr ?? (justified ? 'We have a legitimate war goal.' : 'No war goal: −10 stability, −5 war support, relations with everyone suffer.')}
        >
          Declare war{justified ? '' : ' (no war goal!)'}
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

// ---- Wars & peace ------------------------------------------------------------------------------

function WarsPanel() {
  const s = useStore();
  const g = s.g!;
  const mine = g.wars.filter((w) => sideOf(w, g.player));
  const others = g.wars.filter((w) => !sideOf(w, g.player));
  return (
    <PanelShell title="Wars" icon="wars" wide>
      {mine.length === 0 && <div class="muted">We are at peace.</div>}
      {mine.map((w) => (
        <WarCard w={w} />
      ))}
      {others.length > 0 && <div class="section-title">Other wars</div>}
      {others.map((w) => (
        <WarCard w={w} compact />
      ))}
      {s.ui.peaceWar && g.wars.find((w) => w.id === s.ui.peaceWar) && <PeaceDialog war={g.wars.find((w) => w.id === s.ui.peaceWar)!} />}
    </PanelShell>
  );
}

function WarCard({ w, compact }: { w: War; compact?: boolean }) {
  const s = useStore();
  const g = s.g!;
  const score = warScore(g, w);
  const side = sideOf(w, g.player);
  const my = side === 'A' ? score : side === 'D' ? -score : score;
  const leader = side ? sideLeader(g, w, side) : null;
  return (
    <div class="card war-card">
      <div class="card-title">
        {w.name} <span class="muted small">since {fmtDate({ y: 1900 + Math.floor(w.started / 12), m: (((w.started % 12) + 12) % 12) + 1 })}</span>
        {w.total && <span class="tag bad">total war</span>}
      </div>
      <div class="war-sides">
        <div class="ws">
          {w.attackers.map((t) => g.nations[t] && <img class="flag xs" src={flagURL(g.nations[t].flag)} data-tip={g.nations[t].name} />)}
        </div>
        <span class="vs">vs</span>
        <div class="ws">
          {w.defenders.map((t) => g.nations[t] && <img class="flag xs" src={flagURL(g.nations[t].flag)} data-tip={g.nations[t].name} />)}
        </div>
      </div>
      <div class="warscore" data-tip="War score: occupied victory points and battle results">
        <i style={{ left: '50%', width: `${Math.abs(my) / 2}%`, transform: my < 0 ? 'translateX(-100%)' : '', background: my >= 0 ? '#7fd36b' : '#e0553b' }} />
        <span>{side ? `${signed(my, 0)} for us` : signed(score, 0)}</span>
      </div>
      {!compact && side && (
        <div class="war-actions">
          {w.total ? (
            <div class="muted small">A war of survival — it ends only when one side capitulates.</div>
          ) : leader === g.player ? (
            <button class="btn small" onClick={() => store.set({ peaceWar: w.id })}>
              Negotiate peace
            </button>
          ) : (
            <div class="muted small">{g.nations[leader!]?.name} leads our side and will negotiate the peace.</div>
          )}
        </div>
      )}
    </div>
  );
}

function PeaceDialog({ war }: { war: War }) {
  const s = useStore();
  const g = s.g!;
  const side = sideOf(war, g.player)!;
  const enemies = side === 'A' ? war.defenders : war.attackers;
  const occupied = g.provinces.filter((p) => p.id && enemies.includes(p.owner) && (p.controller === g.player || warAllies(g, g.player).has(p.controller)));
  const [picked, setPicked] = useState<Set<number>>(new Set());
  const [rep, setRep] = useState(0);
  const enemyLead = sideLeader(g, war, side === 'A' ? 'D' : 'A');
  const terms: PeaceTerms = {
    cede: [...picked].map((id) => ({ prov: id, to: g.provinces[id].controller === g.player ? g.player : g.provinces[id].controller })),
    reparations: rep ? [{ from: enemyLead, to: g.player, share: rep / 100, months: 60 }] : [],
    release: [],
  };
  const cost = peaceCost(g, enemies, terms);
  const accept = aiAcceptsPeace(g, war, terms, side === 'A');
  const score = warScore(g, war) * (side === 'A' ? 1 : -1);
  return (
    <div class="modal-back" onClick={() => store.set({ peaceWar: null })}>
      <div class="modal peace-modal" onClick={(e) => e.stopPropagation()}>
        <div class="modal-title">Peace Conference — {war.name}</div>
        <div class="small">
          War score {signed(score, 0)} · Demands cost {cost} · {accept ? <b class="good">{g.nations[enemyLead].name} will accept</b> : <b class="bad">{g.nations[enemyLead].name} will refuse</b>}
        </div>
        <div class="section-title">Annex occupied provinces</div>
        <div class="peace-provs">
          {occupied.length === 0 && <div class="muted small">We occupy no enemy territory.</div>}
          {occupied.map((p) => (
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
              {p.name} <span class="muted">({g.nations[p.owner]?.name}, {p.vp} VP)</span>
            </label>
          ))}
        </div>
        <div class="section-title">Reparations for 5 years</div>
        <div class="seg">
          {[0, 5, 10, 15, 20].map((v) => (
            <button class={`btn small ${rep === v ? 'primary' : ''}`} onClick={() => setRep(v)}>
              {v ? `${v}%` : 'None'}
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
              if (accept) {
                endWar(g, war, terms, cost ? 'peace' : 'white');
                store.toast('Peace treaty signed.', 'good');
                store.set({ peaceWar: null });
                refresh();
              } else {
                g.flags[`peace_refused:${war.id}`] = nowIndex(g);
                store.toast(`${g.nations[enemyLead].name} rejects our terms.`, 'bad');
              }
            }}
          >
            {cost ? 'Send peace terms' : 'Offer white peace'}
          </button>
        </div>
      </div>
    </div>
  );
}

// ---- World ledger ----------------------------------------------------------------------------

function LedgerPanel() {
  const s = useStore();
  const g = s.g!;
  const rows = Object.values(g.nations)
    .filter((n) => n.alive)
    .map((n) => ({ n, score: scoreOf(g, n.tag), vp: totalVP(g, n.tag), ind: n.last.industryDelta, div: divisionCount(g, n.tag), navy: navalPower(g, n.tag) }))
    .sort((a, b) => b.score - a.score)
    .slice(0, 30);
  return (
    <PanelShell title="World Ledger" icon="ledger" wide>
      <table class="ledger">
        <thead>
          <tr>
            <th>#</th>
            <th>Nation</th>
            <th data-tip="Victory points, industry, technology and stability">Score</th>
            <th>VP</th>
            <th>Industry</th>
            <th>Divisions</th>
            <th>Navy</th>
            <th>Techs</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r, i) => (
            <tr class={r.n.tag === g.player ? 'me' : ''} onClick={() => store.set({ panel: 'diplomacy', diploTarget: r.n.tag })}>
              <td>{i + 1}</td>
              <td>
                <img class="flag xs" src={flagURL(r.n.flag)} /> {r.n.name}
              </td>
              <td>{r.score}</td>
              <td>{r.vp}</td>
              <td>{r.ind.toFixed(0)}</td>
              <td>{r.div}</td>
              <td>{r.navy.toFixed(0)}</td>
              <td>{r.n.techs.length}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </PanelShell>
  );
}

function LogPanel() {
  const s = useStore();
  const g = s.g!;
  const [filter, setFilter] = useState<'all' | 'mine'>('mine');
  const items = g.log.filter((l) => filter === 'all' || l.tags?.includes(g.player) || !l.tags).slice(-200).reverse();
  return (
    <PanelShell title="Message Log" icon="log">
      <div class="seg">
        <button class={`btn small ${filter === 'mine' ? 'primary' : ''}`} onClick={() => setFilter('mine')}>
          Our nation
        </button>
        <button class={`btn small ${filter === 'all' ? 'primary' : ''}`} onClick={() => setFilter('all')}>
          The world
        </button>
      </div>
      {items.map((l) => (
        <div class={`log-row ${l.kind}`} onClick={() => l.prov && focusProvince(l.prov)}>
          <span class="muted">{fmtDate(l.date)}</span> {l.text}
        </div>
      ))}
    </PanelShell>
  );
}

export function Panels() {
  const s = useStore();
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
    case 'help':
      return <HelpModal onClose={() => store.set({ panel: null })} />;
    default:
      return null;
  }
}

