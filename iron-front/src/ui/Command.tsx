// The command interface, laid out after Hearts of Iron IV: across the top the nation's flag (it opens the
// government) beside the national figures, the clock at the right end; under the flag the row of department buttons;
// under the bar the alerts and the decisions waiting; down the right the outliner (wars, armies, fleets, air wings,
// nations); bottom right the map modes over the overview map. All the artwork is our own: steel-grey plates, square
// bevelled buttons, condensed capitals.
import { useEffect, useRef, useState } from 'preact/hooks';
import { store, useStore, atWar, sameFaction, provName, type MapMode, type Note, type Panel } from '../app/store';
import {
  SPEEDS, blockingDecisions, attachGlobe, enterBuildMode, focusProvince, focusPx, globeClick, globeView, resolvePending, saveGame, selectFleet, selectUnits, selectWing,
  setMapMode, setSpeed, skipMonth, toMenu, togglePause, toggleRoads, openPlan,
} from '../app/controller';
import { flagURL } from './flags';
import { Icon } from './icons';
import { barrels, fmtDay, men, money, moneyExact, moneySigned, plural, signed } from './fmt';
import { MISSION_NAME, shipList } from '../render/fleets';
import { MISSION_LABEL } from '../render/air';

// ---- shared pieces ---------------------------------------------------------------------------------------

/** A square bevelled button: the one control shape of the command interface (named Round for its older callers). */
export function Round({ icon, size = 40, on, badge, tip, onClick, onContext, cls, tone }: {
  icon: string; size?: number; on?: boolean; badge?: string | number | null; tip?: string; onClick?: (e: MouseEvent) => void;
  onContext?: (e: MouseEvent) => void; cls?: string; tone?: string;
}) {
  return (
    <button
      class={`sq ${on ? 'on' : ''} ${cls ?? ''}`}
      style={{ width: size, height: size, ...(tone ? { '--tone': tone } : {}) } as any}
      data-tip={tip}
      onClick={onClick}
      onContextMenu={(e) => { if (onContext) { e.preventDefault(); onContext(e); } }}
    >
      <span class="sq-face"><Icon name={icon} size={Math.round(size * 0.5)} /></span>
      {badge != null && badge !== '' && badge !== 0 && <span class="sq-badge">{badge}</span>}
    </button>
  );
}

// ---- top left: the flag, the national figures and the departments ----------------------------------------------

export const DEPARTMENTS: { id: Exclude<Panel, null> | 'build' | 'roads'; icon: string; label: string; key: string; tip: string }[] = [
  { id: 'government', icon: 'politics', label: 'Government', key: 'F1', tip: 'The head of state, the parties and the national spirits' },
  { id: 'council', icon: 'council', label: 'Council', key: 'C', tip: 'The councillors and institutions of government; the annual session' },
  { id: 'laws', icon: 'laws', label: 'Laws & Decisions', key: 'L', tip: 'Conscription, the economy, trade and society; stability and war support' },
  { id: 'research', icon: 'research', label: 'Research', key: 'R', tip: 'The research tree' },
  { id: 'diplomacy', icon: 'diplomacy', label: 'Diplomacy', key: 'P', tip: 'Negotiate treaties, alliances, peace and surrender' },
  { id: 'trade', icon: 'trade', label: 'Trade', key: 'F7', tip: 'Contracts, oil and the world market' },
  { id: 'build', icon: 'construct', label: 'Construction', key: 'B', tip: 'Build mode: factories, camps, bases, works, roads and railways' },
  { id: 'economy', icon: 'treasury', label: 'Production & Treasury', key: 'T', tip: 'Budget, taxation, debt, industry and military production' },
  { id: 'military', icon: 'army', label: 'Recruit & Deploy', key: 'F8', tip: 'Raise and organise divisions; the generals' },
  { id: 'forces', icon: 'navy', label: 'Navy & Air', key: 'F9', tip: 'Fleets, convoys and air wings' },
  { id: 'roads', icon: 'rail', label: 'Logistics', key: 'O', tip: 'Roads, railways and supply: the network and its traffic' },
  { id: 'spies', icon: 'intel', label: 'Intelligence', key: 'I', tip: 'Agents abroad, their networks and missions; counter-intelligence' },
];

export function CommandTopLeft() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const n = v.nations[v.player!];
  const a = me.acc;
  const gov = s.cat?.govNames[me.gov] ?? me.gov;
  const head = me.cabinet?.head;
  const player = v.player!;
  const alerts: Partial<Record<string, string | number>> = {
    research: !me.research ? '!' : null,
    diplomacy: v.proposals?.filter((p) => p.to === player && p.status === 'Pending').length || null,
    council: v.pending.some((p) => p.kind === 'Council') ? '!' : null,
    economy: a.net < 0 || a.oilShortage ? '!' : null,
  } as any;
  const moneyTip = [
    `Treasury: ${moneyExact(me.treasury)}`, `Taxes: +${money(a.tax)}`, a.tariffs ? `Customs duties: +${money(a.tariffs)}` : '',
    a.oilIncome ? `Oil sales: +${money(a.oilIncome)}` : '', a.tradeIn ? `Export contracts: +${money(a.tradeIn)}` : '',
    `Civil administration: −${money(a.civil)}`, `Army: −${money(a.army)}`, a.navy ? `Navy: −${money(a.navy)}` : '', a.air ? `Air force: −${money(a.air)}` : '',
    a.construction ? `Construction: −${money(a.construction)}` : '', a.production ? `Military production: −${money(a.production)}` : '',
    a.interest ? `Interest on the debt: −${money(a.interest)}` : '', `Net per month: ${moneySigned(a.net)}`,
  ].filter(Boolean).join('\n');
  let factories = 0;
  for (const row of v.prov) if (row && row[0] === player) factories += Math.max(0, row[4]);
  const divisions = v.units.filter((u) => u.owner === player).length;
  const tech = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const res: { icon: string; value: string; delta?: string; neg?: boolean; bad?: boolean; tip: string; panel: Panel }[] = [
    { icon: 'pp', value: me.pp.toFixed(0), delta: signed(a.pp, 2), tip: `Political power ${me.pp.toFixed(0)} (+${a.pp.toFixed(2)} a month)\nSpent on laws, appointments and diplomacy`, panel: 'government' },
    { icon: 'stability', value: `${me.stability.toFixed(0)}%`, bad: me.stability < 25, tip: [`Stability ${me.stability.toFixed(0)}% → ${a.stabilityTarget.toFixed(0)}%`, ...me.stabRows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n'), panel: 'laws' },
    { icon: 'warSupport', value: `${me.warSupport.toFixed(0)}%`, tip: [`War support ${me.warSupport.toFixed(0)}% → ${a.warSupportTarget.toFixed(0)}%`, ...me.wsRows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n'), panel: 'laws' },
    { icon: 'manpower', value: men(me.manpower), tip: `Trained men available: ${men(me.manpower)}\nOf at most ${men(a.manpowerMax)} under the conscription law · regrows ${men(a.manpowerRegen)} a month`, panel: 'military' },
    { icon: 'factory', value: String(factories), tip: `Factories: ${factories}\nIndustrial capacity ${money(a.capacity)} a month · GDP ${money(a.gdp)} a year`, panel: 'economy' },
    { icon: 'money', value: money(me.treasury), delta: moneySigned(a.net), neg: a.net < 0, bad: me.treasury < 0, tip: moneyTip, panel: 'economy' },
    { icon: 'oil', value: barrels(a.oilProd - a.oilUse), neg: a.oilProd < a.oilUse, bad: a.oilShortage, tip: `Oil produced ${barrels(a.oilProd)} · used ${barrels(a.oilUse)} a month\nWorld price $${v.oilPrice.toFixed(2)} a barrel${a.oilShortage ? '\nSHORTAGE — motorised units, ships and aircraft weakened' : ''}`, panel: 'trade' },
    { icon: 'army', value: String(divisions), tip: `Divisions under arms: ${divisions}`, panel: 'military' },
    { icon: 'research', value: tech ? `${Math.round((me.researchProgress / Math.max(1, me.researchCost)) * 100)}%` : 'Idle', bad: !tech, tip: tech ? `Researching ${tech.name}\n${Math.round(me.researchProgress)} / ${Math.round(me.researchCost)} (+${a.research.toFixed(1)} a month)` : 'Nothing is being researched!\nClick to choose.', panel: 'research' },
  ];
  const open = (p: Panel) => store.set({ panel: s.ui.panel === p ? null : p });
  const go = (id: (typeof DEPARTMENTS)[number]['id']) => {
    if (id === 'build') enterBuildMode();
    else if (id === 'roads') toggleRoads();
    else open(id as Panel);
  };
  const on = (id: (typeof DEPARTMENTS)[number]['id']) => (id === 'build' ? !!s.ui.build : id === 'roads' ? s.ui.roads.on : s.ui.panel === id);
  return (
    <>
      <div class="hoi-topbar" />
      <div class="hoi-tl">
        <button class="hoi-flag" onClick={() => open('government')} onContextMenu={(e) => { e.preventDefault(); store.set({ profile: !s.ui.profile }); }} data-tip={`${n.name}\n${gov}${head ? ` · ${head.name}` : ''}\nClick: the government · right-click: the state of the nation`}>
          <img src={flagURL(n.flag, 132, 88)} alt="" />
          <span class="hoi-flag-name">{n.name}</span>
        </button>
        <div class="hoi-res">
          {res.map((r) => (
            <button class={`hr ${r.bad ? 'bad' : ''}`} data-tip={r.tip} onClick={() => open(r.panel)}>
              <Icon name={r.icon} size={16} />
              <b>{r.value}</b>
              {r.delta && <i class={r.neg || r.delta.startsWith('−') ? 'neg' : ''}>{r.delta}</i>}
            </button>
          ))}
        </div>
        <div class="hoi-menu">
          {DEPARTMENTS.map((d) => (
            <Round icon={d.icon} size={38} on={on(d.id)} badge={alerts[d.id] ?? null} tip={`${d.label} (${d.key})\n${d.tip}`} onClick={() => go(d.id)} />
          ))}
        </div>
      </div>
    </>
  );
}


// ---- top right: the clock ---------------------------------------------------------------------------------

const SPEED_NAMES = ['Paused', 'Slowest — a day every 2.4 s', 'Slow — a day every 1.2 s', 'Normal — a day every 0.6 s', 'Fast — a day every 0.3 s', 'Fastest — about nine days a second'];

export function CommandClock() {
  const s = useStore();
  const v = s.v!;
  const c = s.ui.clock;
  const war = v.wars.some((w) => w.attackers.includes(v.player!) || w.defenders.includes(v.player!));
  const blocked = blockingDecisions().length > 0;
  const [sys, setSys] = useState(false);
  return (
    <div class="hoi-tr">
      <div class={`hoi-clock ${war ? 'war' : ''} ${c.speed ? 'running' : 'paused'}`}>
        <button class="hc-face" onClick={() => togglePause()} data-tip={`${c.speed ? 'Pause' : 'Resume'} (Space)\n${blocked ? 'A decision awaits' : c.speed ? 'Time is running' : 'Paused'} · ${war ? 'At war' : 'At peace'}`}>
          <span class="hc-day">{fmtDay(v.date)}</span>
          <span class="hc-state">{blocked ? 'Decision awaits' : c.speed ? (war ? 'At war' : 'At peace') : 'Paused'}</span>
        </button>
        <div class="hc-speeds" role="radiogroup" aria-label="Game speed">
          <button class="hc-step" onClick={() => setSpeed(Math.max(1, (c.speed || c.last) - 1))} data-tip="Slower (−)" aria-label="Slower">−</button>
          {SPEEDS.slice(1).map((_, i) => (
            <button class={`pip ${c.speed >= i + 1 || (!c.speed && c.last >= i + 1) ? 'lit' : ''} ${c.speed === i + 1 ? 'cur' : ''}`} onClick={() => setSpeed(i + 1)} data-tip={`${SPEED_NAMES[i + 1]} (${i + 1})`} aria-label={`Speed ${i + 1}`} />
          ))}
          <button class="hc-step" onClick={() => setSpeed(Math.min(5, (c.speed || c.last) + 1))} data-tip="Faster (+)" aria-label="Faster">+</button>
        </div>
      </div>
      <Round icon="next" size={34} tip={'Skip to next month (Enter)\nTime runs on to the 1st, stopping for any decision'} onClick={() => skipMonth()} />
      <Round icon="menu" size={34} on={sys} tip="Save, settings, help, main menu" onClick={() => setSys(!sys)} />
      {sys && (
        <div class="cmd-plate sysmenu" onMouseLeave={() => setSys(false)}>
          <button onClick={() => { saveGame(); setSys(false); }}><Icon name="save" size={15} /> Save the game</button>
          <button onClick={() => { store.set({ profile: true }); setSys(false); }}><Icon name="ledger" size={15} /> State of the nation</button>
          <button onClick={() => { store.set({ panel: 'settings' }); setSys(false); }}><Icon name="settings" size={15} /> Settings</button>
          <button onClick={() => { store.set({ panel: 'help' }); setSys(false); }}><Icon name="help" size={15} /> How to play</button>
          <button onClick={() => { saveGame(true); toMenu(); }}><Icon name="menu" size={15} /> Save and quit to the menu</button>
        </div>
      )}
    </div>
  );
}

// ---- the state of the nation (the flag) ---------------------------------------------------------------

export function NationReport() {
  const s = useStore();
  const v = s.v!;
  if (!s.ui.profile) return null;
  const me = v.me!;
  const a = me.acc;
  const n = v.nations[v.player!];
  const gov = s.cat?.govNames[me.gov] ?? me.gov;
  let pop = 0, provs = 0, factories = 0, ports = 0, fields = 0, occupied = 0;
  for (const row of v.prov) {
    if (!row || row[0] !== v.player) continue;
    provs++; pop += row[2] * 1000; factories += Math.max(0, row[4]); if (row[7] > 0) ports++; if (row[8] > 0) fields++;
    if (row[1] !== v.player) occupied++;
  }
  const mine = v.units.filter((u) => u.owner === v.player);
  const wars = v.wars.filter((w) => w.attackers.includes(v.player!) || w.defenders.includes(v.player!));
  const income = [['Taxes', a.tax], ['Customs', a.tariffs], ['Oil sales', a.oilIncome], ['Gold', a.goldIncome], ['Exports', a.tradeIn], ['Reparations in', a.repIn]].filter(([, x]) => (x as number) > 0) as [string, number][];
  const spend = [['Administration', a.civil], ['Army', a.army], ['Navy', a.navy], ['Air force', a.air], ['Construction', a.construction], ['Production', a.production], ['Interest', a.interest], ['Oil imports', a.oilImports], ['Intelligence', a.intel], ['Reparations out', a.repOut]].filter(([, x]) => (x as number) > 0) as [string, number][];
  const maxFlow = Math.max(1, ...income.map((x) => x[1]), ...spend.map((x) => x[1]));
  const law = (cat: string) => me.lawList.find((l) => l.cat === cat && l.active)?.name ?? '—';
  const tech = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const go = (p: Panel) => store.set({ panel: p, profile: false });
  const Row = ({ k, v: val, tone }: { k: string; v: string; tone?: string }) => <div class="nr-row"><span>{k}</span><b class={tone ?? ''}>{val}</b></div>;
  return (
    <div class="scrim" onClick={() => store.set({ profile: false })}>
      <div class="cmd-plate report" onClick={(e) => e.stopPropagation()}>
        <div class="nr-head">
          <img src={flagURL(n.flag, 96, 64)} alt="" />
          <div>
            <div class="nr-title">{n.name} — state of the nation</div>
            <div class="nr-sub">{gov}{me.cabinet?.head ? ` · ${me.cabinet.head.name}` : ''} · {fmtDay(v.date)}</div>
          </div>
          <button class="nr-close" onClick={() => store.set({ profile: false })} aria-label="Close"><Icon name="close" size={16} /></button>
        </div>
        <div class="nr-cols">
          <div class="nr-col">
            <h4>Economy</h4>
            <Row k="Gross domestic product" v={`${money(a.gdp)} / yr`} />
            <Row k="Revenue" v={`${money(a.revenue)} / mo`} />
            <Row k="Balance" v={`${moneySigned(a.net)} / mo`} tone={a.net < 0 ? 'bad' : 'good'} />
            <Row k="Treasury" v={money(me.treasury)} tone={me.treasury < 0 ? 'bad' : ''} />
            <Row k="National debt" v={`${money(me.debt)} · ${a.gdp > 0 ? Math.round((me.debt / a.gdp) * 100) : 0}% of GDP`} />
            <Row k="Prices" v={`×${(v.cpi * me.priceLevel).toFixed(2)}${me.priceLevel > 1.05 ? ' (inflation)' : ''}`} />
            <Row k="Industrial capacity" v={`${money(a.capacity)} / mo`} />
          </div>
          <div class="nr-col">
            <h4>Population & land</h4>
            <Row k="Population" v={men(pop)} />
            <Row k="Provinces" v={`${provs}${occupied ? ` (${occupied} occupied)` : ''}`} />
            <Row k="Factories" v={String(factories)} />
            <Row k="Harbours · airfields" v={`${ports} · ${fields}`} />
            <Row k="Manpower" v={`${men(me.manpower)} of ${men(a.manpowerMax)}`} />
            <Row k="Under arms" v={`${plural(mine.length, 'division')}`} />
            <Row k="Conscription" v={law('Conscription')} />
          </div>
          <div class="nr-col">
            <h4>Taxation & trade</h4>
            <Row k="Tax take" v={`${money(a.tax)} / mo`} />
            <Row k="Share of output" v={`${a.gdp > 0 ? ((a.tax * 12 / a.gdp) * 100).toFixed(1) : '0'}%`} />
            <Row k="Customs duties" v={`${money(a.tariffs)} / mo`} />
            <Row k="Exports" v={`${money(a.exports)} / mo`} />
            <Row k="Trade law" v={law('Trade')} />
            <Row k="Economic law" v={law('Economy')} />
            <Row k="Oil balance" v={`${barrels(a.oilProd - a.oilUse)} / mo`} tone={a.oilShortage ? 'bad' : ''} />
          </div>
          <div class="nr-col">
            <h4>The state</h4>
            <Row k="Stability" v={`${me.stability.toFixed(0)}% → ${a.stabilityTarget.toFixed(0)}%`} tone={me.stability < 25 ? 'bad' : ''} />
            <Row k="War support" v={`${me.warSupport.toFixed(0)}%`} />
            <Row k="War exhaustion" v={me.warExhaustion.toFixed(0)} />
            <Row k="Political power" v={`${me.pp.toFixed(0)} (${signed(a.pp, 1)})`} />
            <Row k="Research" v={tech ? tech.name : 'Idle'} tone={tech ? '' : 'bad'} />
            <Row k="Wars" v={wars.length ? plural(wars.length, 'war') : 'At peace'} tone={wars.length ? 'bad' : 'good'} />
            <Row k="Faction" v={n.faction ? v.factions.find((f) => f.id === n.faction)?.name ?? n.faction : 'None'} />
          </div>
        </div>
        <div class="nr-budget">
          <div class="nr-flow">
            <h4>Income this month</h4>
            {income.map(([k, x]) => <div class="flow"><span>{k}</span><i style={{ width: `${(x / maxFlow) * 100}%` }} class="in" /><b>{money(x)}</b></div>)}
          </div>
          <div class="nr-flow">
            <h4>Spending this month</h4>
            {spend.map(([k, x]) => <div class="flow"><span>{k}</span><i style={{ width: `${(x / maxFlow) * 100}%` }} class="out" /><b>{money(x)}</b></div>)}
          </div>
        </div>
        <div class="nr-links">
          {([['government', 'Government'], ['trade', 'Trade'], ['wars', 'Wars'], ['occupation', 'Occupation'], ['military', 'Military'], ['forces', 'Navy & Air'], ['ledger', 'World ranking'], ['log', 'Log']] as [Panel, string][]).map(([p, l]) => (
            <button class="nr-link" onClick={() => go(p)}>{l}</button>
          ))}
        </div>
      </div>
    </div>
  );
}

// ---- right: the outliner; bottom right: the map modes over the overview map ------------------------------------

export const RING: { id: NonNullable<typeof store.ui.dock>; icon: string; label: string; key: string }[] = [
  { id: 'wars', icon: 'wars', label: 'Wars and battles', key: 'X' },
  { id: 'plans', icon: 'target', label: 'Battle plans', key: 'K' },
  { id: 'land', icon: 'land', label: 'Armies', key: 'G' },
  { id: 'sea', icon: 'sea', label: 'Fleets and convoys', key: 'N' },
  { id: 'air', icon: 'air', label: 'Air wings', key: 'V' },
  { id: 'factions', icon: 'factions', label: 'Nations', key: 'F' },
];

const MODES: { id: MapMode; label: string; icon: string }[] = [
  { id: 'political', label: 'Political', icon: 'flag' }, { id: 'diplomatic', label: 'Diplomatic', icon: 'diplomacy' },
  { id: 'industry', label: 'Industry', icon: 'industry' }, { id: 'terrain', label: 'Terrain', icon: 'globe' },
  { id: 'government', label: 'Government', icon: 'politics' }, { id: 'resources', label: 'Resources', icon: 'oil' },
  { id: 'supply', label: 'Supply', icon: 'goods' },
];

export function CommandGlobe() {
  const s = useStore();
  const [shut, setShut] = useState<Record<string, boolean>>({ factions: true });
  const [hidden, setHidden] = useState(false);
  const [mini, setMini] = useState(true);
  // a register called up by its key (F, G, N, V, X): the outliner opens on it, and the others fold away
  const dock = s.ui.dock;
  useEffect(() => {
    if (!dock) return;
    setHidden(false);
    setShut(Object.fromEntries(RING.map((r) => [r.id, r.id !== dock])));
    requestAnimationFrame(() => document.querySelector(`.ol-sec[data-kind="${dock}"]`)?.scrollIntoView({ block: 'nearest' }));
  }, [dock]);
  return (
    <>
      <div class={`hoi-outliner ${hidden ? 'hidden' : ''}`}>
        <div class="ol-head">
          <span>Outliner</span>
          <button onClick={() => setHidden(!hidden)} data-tip={hidden ? 'Show the outliner' : 'Fold the outliner away'} aria-label="Toggle the outliner"><Icon name={hidden ? 'chevL' : 'chevR'} size={14} /></button>
        </div>
        {!hidden && (
          <div class="ol-body">
            {RING.map((r) => (
              <OutlinerSection kind={r.id} icon={r.icon} open={!shut[r.id]} onToggle={() => setShut({ ...shut, [r.id]: !shut[r.id] })} />
            ))}
          </div>
        )}
      </div>
      <div class="hoi-br">
        {mini && <Globe />}
        {s.ui.mapMode === 'supply' && !s.ui.roads.on && (
          <div class="supply-legend" data-tip={'Our supply in each province: how much of their needs the supply system delivers there, from the capital, railway junctions and ports, along our roads and railways.\nBelow 30% troops are out of supply: they attack no more, lose organisation and, in the end, strength.'}>
            <b>Supply</b>
            <span><i style="background:#c43428" /> cut off</span>
            <span><i style="background:#c4a028" /> 30–60%</span>
            <span><i style="background:#4ca046" /> full</span>
            <span><i style="background:#7a7a7a" /> not ours</span>
          </div>
        )}
        <div class="hoi-mapbar">
          {MODES.map((m, i) => (
            <Round icon={m.icon} size={34} on={s.ui.mapMode === m.id && !s.ui.roads.on} tip={`${m.label} map mode (Shift+${i + 1})`} onClick={() => { if (s.ui.roads.on) toggleRoads(false); setMapMode(m.id); }} />
          ))}
          <Round icon="rail" size={34} on={s.ui.roads.on} tip="Logistics map mode (O): roads, railways and supply" onClick={() => toggleRoads()} />
          <Round icon="mapmodes" size={34} on={mini} tip={mini ? 'Hide the overview map' : 'Show the overview map'} onClick={() => setMini(!mini)} />
        </div>
      </div>
    </>
  );
}

function OutlinerSection({ kind, icon, open, onToggle }: { kind: NonNullable<typeof store.ui.dock>; icon: string; open: boolean; onToggle: () => void }) {
  const { title, body } = dockContent(kind);
  return (
    <div class={`ol-sec ${open ? 'open' : ''}`} data-kind={kind}>
      <button class="ol-sec-head" onClick={onToggle}>
        <Icon name={icon} size={14} />
        <span>{title}</span>
        <Icon name={open ? 'chevL' : 'chevR'} size={12} />
      </button>
      {open && <div class="ol-sec-body">{body}</div>}
    </div>
  );
}

/**
 * The overview map: the map itself seen from high above around where the camera looks, drawn by the renderer into
 * this frame; this canvas only outlines what the main view shows. Click to fly there.
 */
function Globe() {
  const ref = useRef<HTMLCanvasElement>(null);
  const box = useRef<HTMLDivElement>(null);
  useEffect(() => {
    attachGlobe(box.current);
    let raf = 0, last = '';
    const draw = () => {
      raf = requestAnimationFrame(draw);
      const cv = ref.current, g = globeView();
      if (!cv || !g) return;
      const sig = g.frame.map(([u, v]) => `${u.toFixed(3)},${v.toFixed(3)}`).join(' ');
      if (sig === last) return;
      last = sig;
      const c = cv.getContext('2d')!, D = cv.width;
      c.clearRect(0, 0, D, D);
      c.beginPath();
      g.frame.forEach(([u, v], i) => (i ? c.lineTo(u * D, v * D) : c.moveTo(u * D, v * D)));
      c.closePath();
      c.fillStyle = 'rgba(255, 255, 255, 0.07)';
      c.fill();
      c.strokeStyle = 'rgba(240, 236, 220, 0.95)';
      c.lineWidth = 2;
      c.shadowColor = 'rgba(0, 0, 0, 0.8)';
      c.shadowBlur = 3;
      c.stroke();
    };
    draw();
    return () => { cancelAnimationFrame(raf); attachGlobe(null); };
  }, []);
  const click = (e: MouseEvent) => {
    const r = (e.currentTarget as HTMLElement).getBoundingClientRect();
    globeClick((e.clientX - r.left) / r.width, (e.clientY - r.top) / r.height);
  };
  return (
    <div class="hoi-mini" ref={box} data-tip="The overview map — click to fly there">
      <canvas ref={ref} width={340} height={340} onClick={click} />
    </div>
  );
}

function dockContent(kind: NonNullable<typeof store.ui.dock>) {
  const s = store;
  const v = s.v!;
  const me = v.player!;
  let title = '', body: any = null;
  if (kind === 'factions') {
    const list = Object.values(v.nations).filter((n) => n.alive).sort((a, b) => (a.tag === me ? -1 : b.tag === me ? 1 : 0) || (atWar(me, b.tag) ? 1 : 0) - (atWar(me, a.tag) ? 1 : 0) || Number(b.major) - Number(a.major) || a.name.localeCompare(b.name));
    title = `Nations (${list.length})`;
    body = list.slice(0, 60).map((n) => {
      const rel = v.rel?.[n.tag] ?? 0;
      const status = n.tag === me ? 'You' : atWar(me, n.tag) ? 'Hostile' : sameFaction(me, n.tag) ? 'Allied' : n.overlord === me ? 'Our subject' : n.overlord ? `Subject of ${v.nations[n.overlord]?.name ?? n.overlord}` : rel >= 50 ? 'Friendly' : rel <= -50 ? 'Unfriendly' : 'Neutral';
      const tone = status === 'Hostile' || status === 'Unfriendly' ? 'bad' : status === 'Allied' || status === 'Friendly' || status === 'Our subject' ? 'good' : n.tag === me ? 'me' : '';
      return (
        <button class={`dk-row ${n.tag === me ? 'me' : ''}`} onClick={() => focusProvince(n.capital, 22)} onContextMenu={(e) => { e.preventDefault(); store.set({ panel: 'diplomacy', diploTarget: n.tag }); }} data-tip={`${n.name}\n${s.cat?.govNames[n.gov] ?? n.gov}${n.tag !== me ? `\nRelations ${rel > 0 ? '+' : ''}${Math.round(rel)}` : ''}\nClick: fly to the capital · right-click: diplomacy`}>
          <img class="dk-flag" src={flagURL(n.flag, 36, 24)} alt="" />
          <span class="dk-text"><b>{n.name}</b><i class={tone}>{status}</i></span>
          <span class={`dk-dot ${tone}`} />
        </button>
      );
    });
  } else if (kind === 'plans') {
    const plans = v.plans ?? [];
    title = `Battle plans (${plans.length})`;
    body = plans.length ? plans.map((p) => {
      const attacking = p.units.filter((u) => u.task === 'Attacking' || u.task === 'Fighting' || u.task === 'Advancing').length;
      const trouble = p.units.filter((u) => u.task === 'Blocked' || u.task === 'NoSupply' || u.task === 'Stalled').length;
      return (
        <button class={`dk-row ${s.ui.planOpen === p.id ? 'me' : ''}`} onClick={() => openPlan(p.id)}
          data-tip={`${p.name}\n${p.status} · readiness ${Math.round(p.readiness * 100)}% · ${p.units.length} divisions\nFront: ${p.front.map(provName).join(', ') || 'none'}${p.objective ? `\nObjective: ${provName(p.objective)}` : ''}${trouble ? `\n${trouble} held up (blocked, out of supply or stalled)` : ''}\nClick to open`}>
          <span class="dk-flag plan-ico"><Icon name="target" size={16} /></span>
          <span class="dk-text"><b>{p.name}</b><i class={p.status === 'Executing' ? 'bad' : p.status === 'Completed' ? 'good' : ''}>{p.status}{attacking ? ` · ${attacking} attacking` : ''}{trouble ? ` · ${trouble} held up` : ''}</i></span>
          <span class={`dk-dot ${trouble ? 'bad' : p.status === 'Executing' ? 'me' : 'good'}`} />
        </button>
      );
    }) : <div class="dk-empty muted">No battle plans. Select a corps or an army and press K (or the target button in its panel) to draw a front.</div>;
  } else if (kind === 'land') {
    const stacks = new Map<string, typeof v.units>();
    for (const u of v.units) if (u.owner === me && !u.transit) { const k = `${u.f || 'p' + u.prov}`; stacks.set(k, [...(stacks.get(k) ?? []), u]); }
    const rows = [...stacks.values()].sort((a, b) => b.length - a.length);
    title = `Land forces (${v.units.filter((u) => u.owner === me && !u.transit).length} divisions)`;
    body = rows.map((us) => {
      const u = us[0];
      const f = v.formations?.find((x) => x.id === u.f);
      const where = u.next > 0 ? `${provName(u.prov)} → ${provName(u.path?.[u.path.length - 1] ?? u.next)}` : provName(u.prov);
      const str = Math.round(us.reduce((a, x) => a + x.str, 0) / us.length);
      return (
        <button class="dk-row" onClick={() => { selectUnits(us.map((x) => x.id), u.f); focusProvince(u.prov, 14); }}>
          <span class="dk-ico"><Icon name="army" size={16} /></span>
          <span class="dk-text"><b>{f?.name ?? u.name ?? 'Division'}</b><i>{plural(us.length, 'division')} · {where}</i></span>
          <span class={`dk-state ${u.battle ? 'bad' : u.next > 0 ? 'move' : ''}`}>{u.battle ? 'Battle' : u.next > 0 ? 'Marching' : `${str}%`}</span>
        </button>
      );
    });
  } else if (kind === 'sea') {
    const fl = (v.fleets ?? []).filter((f) => f.owner === me);
    const convoys = v.units.filter((u) => u.owner === me && u.transit);
    title = `Fleets (${fl.length})${convoys.length ? ` · convoys (${convoys.length})` : ''}`;
    body = [
      ...fl.map((f) => (
        <button class="dk-row" onClick={() => { selectFleet(f.id); focusPx(f.x, f.y, 20); }}>
          <span class="dk-ico"><Icon name="ship" size={16} /></span>
          <span class="dk-text"><b>{f.name}</b><i>{shipList(f)}</i></span>
          <span class="dk-state">{MISSION_NAME[f.mission]}</span>
        </button>
      )),
      ...convoys.map((u) => (
        <button class="dk-row" onClick={() => { selectUnits([u.id]); if (u.transit) focusPx(u.transit.x, u.transit.y, 20); }}>
          <span class="dk-ico"><Icon name="sea" size={16} /></span>
          <span class="dk-text"><b>{u.name ?? 'Convoy'}</b><i>At sea → {provName(u.transit!.to)}</i></span>
          <span class="dk-state move">{u.transit!.days}d</span>
        </button>
      )),
    ];
    if (!fl.length && !convoys.length) body = <div class="dk-empty">No fleets. Warships are laid down at a harbour.</div>;
  } else if (kind === 'air') {
    const wings = (v.wings ?? []).filter((w) => w.owner === me);
    title = `Air wings (${wings.length})`;
    body = wings.length ? wings.map((w) => (
      <button class="dk-row" onClick={() => { selectWing(w.id); focusProvince(w.base, 16); }}>
        <span class="dk-ico"><Icon name="air" size={16} /></span>
        <span class="dk-text"><b>{w.name}</b><i>{w.planes}/{w.max} aircraft · {provName(w.base)}</i></span>
        <span class="dk-state">{MISSION_LABEL[w.mission]}</span>
      </button>
    )) : <div class="dk-empty">No air wings. Research powered flight, then build an airfield.</div>;
  } else if (kind === 'wars') {
    const mine = v.wars.filter((w) => w.attackers.includes(me) || w.defenders.includes(me));
    const battles = (v.battlesNow ?? []).filter((b) => b.atk.includes(me) || b.def.includes(me));
    title = mine.length ? `Wars (${mine.length}) · battles (${battles.length})` : 'At peace';
    body = [
      ...mine.map((w) => (
        <button class="dk-row" onClick={() => store.set({ panel: 'wars' })}>
          <span class="dk-ico bad"><Icon name="wars" size={16} /></span>
          <span class="dk-text"><b>{w.name}</b><i>{w.attackers.map((t) => v.nations[t]?.name).slice(0, 2).join(', ')} v {w.defenders.map((t) => v.nations[t]?.name).slice(0, 2).join(', ')}</i></span>
        </button>
      )),
      ...battles.map((b) => (
        <button class="dk-row" onClick={() => focusProvince(b.prov, 14)}>
          <span class="dk-ico"><Icon name="battle" size={16} /></span>
          <span class="dk-text"><b>Battle of {provName(b.prov)}</b><i>{b.atk.includes(me) ? 'We attack' : 'We defend'} · day {b.days}</i></span>
          <span class={`dk-state ${(b.atk.includes(me) ? b.progress : 100 - b.progress) >= 50 ? 'good' : 'bad'}`}>{Math.round(b.atk.includes(me) ? b.progress : 100 - b.progress)}%</span>
        </button>
      )),
    ];
    if (!mine.length) body = <div class="dk-empty">We are at peace.</div>;
  } else {
    const MODES: { id: MapMode; label: string; icon: string }[] = [
      { id: 'political', label: 'Political', icon: 'flag' }, { id: 'diplomatic', label: 'Diplomatic', icon: 'diplomacy' },
      { id: 'industry', label: 'Industry', icon: 'industry' }, { id: 'terrain', label: 'Terrain', icon: 'globe' },
      { id: 'government', label: 'Government', icon: 'politics' }, { id: 'resources', label: 'Resources', icon: 'oil' },
      { id: 'supply', label: 'Supply', icon: 'goods' },
    ];
    title = 'Map modes';
    body = MODES.map((m, i) => (
      <button class={`dk-row ${s.ui.mapMode === m.id ? 'me' : ''}`} onClick={() => setMapMode(m.id)}>
        <span class="dk-ico"><Icon name={m.icon} size={16} /></span>
        <span class="dk-text"><b>{m.label}</b><i>Shortcut {i + 1}</i></span>
      </button>
    ));
  }
  return { title, body };
}

// ---- under the top bar: alerts and the decisions waiting ---------------------------------------------------------

const PENDING_ICON: Record<string, [string, string]> = {
  war: ['wars', '#d0503a'], politics: ['politics', '#9a7ad0'], economy: ['money', '#86b04c'], diplomacy: ['diplomacy', '#5a8ad0'],
  revolution: ['flag', '#d0503a'], disaster: ['help', '#c98a3a'], science: ['research', '#4ab0d0'], navy: ['navy', '#5a7ab0'],
  industry: ['factory', '#b0a07a'], peace: ['stability', '#86b04c'], trade: ['trade', '#c9a24a'], crown: ['star', '#e6c77a'],
};
const NOTE_ICON: Record<string, [string, string]> = {
  War: ['wars', '#d0503a'], Bad: ['help', '#d0503a'], Good: ['check', '#86b04c'], Diplo: ['diplomacy', '#5a8ad0'], Econ: ['money', '#c9a24a'], Battle: ['battle', '#d0503a'],
};

export function Notifications() {
  const s = useStore();
  const v = s.v!;
  const pending = v.pending.filter((p) => p.kind !== 'Notice' || p.title);
  const notes = s.ui.notes;
  const [shake, setShake] = useState(0);
  const total = pending.length + notes.length;
  if (!total) return null;
  const shown = [...pending.map((p) => ({ t: 'p' as const, p })), ...[...notes].reverse().map((n) => ({ t: 'n' as const, n }))].slice(0, 8);
  const dismissNote = (n: Note) => store.set({ notes: store.ui.notes.filter((x) => x.id !== n.id) });
  return (
    <div class="hoi-alerts">
      {shown.map((it) => {
        if (it.t === 'p') {
          const p = it.p;
          const [icon, color] = PENDING_ICON[p.pic ?? (p.kind === 'PeaceOffer' ? 'peace' : p.kind === 'CallToArms' ? 'war' : p.kind === 'TradeOffer' ? 'trade' : p.kind === 'Proposal' ? 'diplomacy' : 'politics')] ?? PENDING_ICON.politics;
          // a choice between options must be made in the window; a single-option notice can be acknowledged here.
          // Either may hold the clock: those tokens beckon
          const decision = p.options.length > 1;
          const holds = !p.news || decision;
          return (
            <div class={`note-tok ${holds ? 'decide' : ''} ${shake === p.id ? 'shake' : ''}`} key={'p' + p.id}>
              <Round
                icon={icon} size={36} tone={color}
                tip={`${p.title}\n${decision ? 'A decision is required — click to decide' : `Click to read · right-click to acknowledge${holds ? '\nTime waits until it is read' : ''}`}`}
                onClick={() => store.set({ openPending: p.id })}
                onContext={() => {
                  if (decision) { setShake(p.id); setTimeout(() => setShake(0), 500); store.toast('This needs a decision: open it to choose.', 'bad'); }
                  else resolvePending(p.id, 0);
                }}
              />
            </div>
          );
        }
        const n = it.n;
        const [icon, color] = NOTE_ICON[n.kind] ?? ['mail', '#8fa0a8'];
        return (
          <div class={`note-tok ${n.open ? 'open' : ''}`} key={'n' + n.id}>
            <Round
              icon={icon} size={32} tone={color}
              tip={n.open ? undefined : `${n.text}\nClick to read · right-click to put away`}
              onClick={() => { store.set({ notes: store.ui.notes.map((x) => ({ ...x, open: x.id === n.id ? !x.open : false })) }); if (n.prov) focusProvince(n.prov); }}
              onContext={() => dismissNote(n)}
            />
            {n.open && (
              <div class="cmd-plate note-card" onContextMenu={(e) => { e.preventDefault(); dismissNote(n); }}>
                <div class="nc-date">{n.date.d ?? 1} {['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'][n.date.m - 1]} {n.date.y}</div>
                <div class="nc-text">{n.text}</div>
                <div class="nc-foot">Right-click to put it away</div>
              </div>
            )}
          </div>
        );
      })}
      {total > shown.length && <div class="note-more">+{total - shown.length}</div>}
    </div>
  );
}
