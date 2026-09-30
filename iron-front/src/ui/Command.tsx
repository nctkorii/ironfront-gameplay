// The command interface, laid out like a Total War campaign screen in the materials of a 1940s war room:
// top left the nation (its flag opens the state-of-the-nation report), the six departments and build mode; top right
// the clock; bottom right the globe with its ring of registers (factions, armies, fleets, air wings, wars, map modes)
// and the month-skip; down the left edge the notification tokens. (Designed in Figma: "Iron Front — HUD redesign".)
import { useEffect, useRef, useState } from 'preact/hooks';
import { store, useStore, atWar, sameFaction, provName, type MapMode, type Note, type Panel } from '../app/store';
import {
  SPEEDS, blockingDecisions, enterBuildMode, cameraPx, focusProvince, focusPx, resolvePending, saveGame, selectFleet, selectUnits, selectWing,
  setMapMode, setSpeed, skipMonth, toMenu, togglePause,
} from '../app/controller';
import { MAP_W } from '../map/world';
import { flagURL } from './flags';
import { Icon } from './icons';
import { barrels, fmtDay, men, money, moneyExact, moneySigned, plural, signed } from './fmt';
import { MISSION_NAME, shipList } from '../render/fleets';
import { MISSION_LABEL } from '../render/air';

// ---- shared pieces ---------------------------------------------------------------------------------------

/** A round brass-rimmed button: the one control shape of the command interface. */
export function Round({ icon, size = 46, on, badge, tip, onClick, onContext, cls, tone }: {
  icon: string; size?: number; on?: boolean; badge?: string | number | null; tip?: string; onClick?: (e: MouseEvent) => void;
  onContext?: (e: MouseEvent) => void; cls?: string; tone?: string;
}) {
  return (
    <button
      class={`round ${on ? 'on' : ''} ${cls ?? ''}`}
      style={{ width: size, height: size, ...(tone ? { '--tone': tone } : {}) } as any}
      data-tip={tip}
      onClick={onClick}
      onContextMenu={(e) => { if (onContext) { e.preventDefault(); onContext(e); } }}
    >
      <span class="round-face"><Icon name={icon} size={Math.round(size * 0.46)} /></span>
      {badge != null && badge !== '' && badge !== 0 && <span class="round-badge">{badge}</span>}
    </button>
  );
}

// ---- top left: the nation -----------------------------------------------------------------------------------

export const DEPARTMENTS: { id: Exclude<Panel, null>; icon: string; label: string; key: string; tip: string }[] = [
  { id: 'council', icon: 'council', label: 'Council', key: 'C · F1', tip: 'The councillors and institutions of government; the annual session' },
  { id: 'research', icon: 'research', label: 'Research', key: 'R · F2', tip: 'The research tree' },
  { id: 'laws', icon: 'laws', label: 'Laws', key: 'L · F3', tip: 'Laws, stability and war support' },
  { id: 'spies', icon: 'intel', label: 'Intelligence', key: 'I · F4', tip: 'Agents abroad, their networks and missions; counter-intelligence' },
  { id: 'economy', icon: 'treasury', label: 'Treasury & Governance', key: 'T · F5', tip: 'Budget, taxation, debt, oil and construction' },
  { id: 'diplomacy', icon: 'diplomacy', label: 'Diplomacy', key: 'P · F6', tip: 'Negotiate treaties, alliances, peace and surrender' },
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
  const res: { icon: string; value: string; delta?: string; neg?: boolean; bad?: boolean; tip: string; panel: Panel }[] = [
    { icon: 'money', value: money(me.treasury), delta: moneySigned(a.net), neg: a.net < 0, bad: me.treasury < 0, tip: moneyTip, panel: 'economy' },
    { icon: 'oil', value: barrels(a.oilProd - a.oilUse), neg: a.oilProd < a.oilUse, bad: a.oilShortage, tip: `Oil produced ${barrels(a.oilProd)} · used ${barrels(a.oilUse)} a month\nWorld price $${v.oilPrice.toFixed(2)} a barrel${a.oilShortage ? '\nSHORTAGE — motorised units, ships and aircraft weakened' : ''}`, panel: 'trade' },
    { icon: 'manpower', value: men(me.manpower), tip: `Trained men available: ${men(me.manpower)}\nOf at most ${men(a.manpowerMax)} under the conscription law · regrows ${men(a.manpowerRegen)} a month`, panel: 'laws' },
    { icon: 'warSupport', value: `${me.warSupport.toFixed(0)}%`, tip: [`War support ${me.warSupport.toFixed(0)}% → ${a.warSupportTarget.toFixed(0)}%`, ...me.wsRows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n'), panel: 'laws' },
    { icon: 'pp', value: me.pp.toFixed(0), delta: signed(a.pp, 1), tip: `Political power ${me.pp.toFixed(0)} (+${a.pp.toFixed(2)} a month)\nSpent on laws, appointments and diplomacy`, panel: 'government' },
    { icon: 'stability', value: `${me.stability.toFixed(0)}%`, bad: me.stability < 25, tip: [`Stability ${me.stability.toFixed(0)}% → ${a.stabilityTarget.toFixed(0)}%`, ...me.stabRows.map(([k, x]) => `${k}: ${signed(x, 0)}`)].join('\n'), panel: 'laws' },
  ];
  const open = (p: Panel) => store.set({ panel: s.ui.panel === p ? null : p });
  return (
    <div class="cmd-tl">
      <button class="medallion" onClick={() => store.set({ profile: !s.ui.profile })} data-tip={`${n.name}\n${gov}${head ? ` · ${head.name}` : ''}\nClick for the state of the nation`}>
        <img src={flagURL(n.flag, 132, 88)} alt="" />
      </button>
      <div class="cmd-plate nameplate">
        <div class="np-name">{n.name}</div>
        <div class="np-gov">{gov}{head ? ` · ${head.name}` : ''}</div>
        <div class="np-res">
          {res.map((r) => (
            <button class={`res ${r.bad ? 'bad' : ''}`} data-tip={r.tip} onClick={() => open(r.panel)}>
              <Icon name={r.icon} size={15} />
              <b>{r.value}</b>
              {r.delta && <i class={r.neg || r.delta.startsWith('−') ? 'neg' : ''}>{r.delta}</i>}
            </button>
          ))}
        </div>
      </div>
      <div class="cmd-deps">
        {DEPARTMENTS.map((d) => (
          <Round icon={d.icon} on={s.ui.panel === d.id} badge={alerts[d.id] ?? null} tip={`${d.label} (${d.key})\n${d.tip}`} onClick={() => open(d.id)} />
        ))}
        <Round icon="construct" size={54} cls="build-btn" on={!!s.ui.build} tip={'Build mode (B)\nHide the interface and place factories, camps, bases and works in a province'} onClick={() => enterBuildMode()} />
      </div>
    </div>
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
  const [tips, setTips] = useState(false);
  return (
    <div class="cmd-tr">
      <div class={`cmd-plate clockplate ${war ? 'war' : ''}`}>
        <div class="cl-day">{fmtDay(v.date)}</div>
        <div class="cl-state">{blocked ? 'Decision awaits' : c.speed ? 'Time is running' : 'Paused'} · {war ? 'At war' : 'At peace'}</div>
        <div class="cl-speeds" role="radiogroup" aria-label="Game speed">
          {SPEEDS.slice(1).map((_, i) => (
            <button class={`pip ${c.speed >= i + 1 || (!c.speed && c.last >= i + 1) ? 'lit' : ''} ${c.speed === i + 1 ? 'cur' : ''}`} style={{ height: 8 + i * 3 }} onClick={() => setSpeed(i + 1)} data-tip={`${SPEED_NAMES[i + 1]} (${i + 1} on the numpad · + / −)`} aria-label={`Speed ${i + 1}`} />
          ))}
        </div>
      </div>
      <Round icon={c.speed ? 'pause' : 'play'} size={64} on cls={`play ${c.speed ? 'running' : ''}`} tip={`${c.speed ? 'Pause' : 'Resume'} (Space)`} onClick={() => togglePause()} />
      <div class="cl-side">
        <Round icon="info" size={32} on={tips} tip="Tips" onClick={() => { setTips(!tips); setSys(false); }} />
        <Round icon="menu" size={32} on={sys} tip="Save, settings, help, main menu" onClick={() => { setSys(!sys); setTips(false); }} />
      </div>
      {tips && (
        <div class="cmd-plate sysmenu tips" onMouseLeave={() => setTips(false)}>
          <div class="tips-head">Tips</div>
          <div class="tips-empty">No tips yet.</div>
        </div>
      )}
      {sys && (
        <div class="cmd-plate sysmenu" onMouseLeave={() => setSys(false)}>
          <button onClick={() => { saveGame(); setSys(false); }}><Icon name="save" size={15} /> Save the game</button>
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

// ---- bottom right: the globe, its registers and the month --------------------------------------------------

export const RING: { id: NonNullable<typeof store.ui.dock>; icon: string; label: string; key: string }[] = [
  { id: 'factions', icon: 'factions', label: 'Factions', key: 'F' },
  { id: 'land', icon: 'land', label: 'Land forces', key: 'G' },
  { id: 'sea', icon: 'sea', label: 'Fleets and convoys', key: 'N' },
  { id: 'air', icon: 'air', label: 'Air wings', key: 'V' },
  { id: 'wars', icon: 'wars', label: 'Wars and battles', key: 'X' },
  { id: 'modes', icon: 'mapmodes', label: 'Map modes', key: 'M' },
];

export function CommandGlobe() {
  const s = useStore();
  return (
    <div class="cmd-br">
      {s.ui.dock && <Dock kind={s.ui.dock} key={s.ui.dock} />}
      <div class="ring">
        {RING.map((r, i) => {
          const a = Math.PI * (0.97 + i * 0.112);
          return (
            <div class="ring-slot" style={{ left: 175 + Math.cos(a) * 128 - 20, top: 175 + Math.sin(a) * 128 - 20 }}>
              <Round icon={r.icon} size={40} on={s.ui.dock === r.id} tip={`${r.label} (${r.key})`} onClick={() => store.set({ dock: s.ui.dock === r.id ? null : r.id })} />
            </div>
          );
        })}
      </div>
      <Globe />
      <div class="next-slot">
        <Round icon="next" size={64} on tip={'Skip to next month (Enter)\nTime runs on to the 1st, stopping for any decision'} onClick={() => skipMonth()} />
      </div>
    </div>
  );
}

/**
 * A small world in a porthole: the political map (each province a dot of its owner's colour) around where the
 * camera looks, with a sphere's shading. Click to fly there. Redrawn when borders change, panned every frame.
 */
/** How much of the world's width the globe's porthole shows: a region around the camera, a few countries across. */
const GLOBE_SPAN = 0.13;

function Globe() {
  const s = useStore();
  const ref = useRef<HTMLCanvasElement>(null);
  const atlas = useRef<HTMLCanvasElement | null>(null);
  const atlasKey = useRef('');
  const W = 720;
  const v = s.v!;
  const map = s.map;
  // the atlas: redraw only when ownership changes
  const key = `${v.day >> 5}:${v.prov.length}:${v.wars.length}`;
  if (map && (atlasKey.current !== key || !atlas.current)) {
    atlasKey.current = key;
    const H = Math.round((W * map.height) / MAP_W);
    const c = atlas.current ?? document.createElement('canvas');
    c.width = W; c.height = H;
    const g = c.getContext('2d')!;
    g.fillStyle = '#1b3a52'; g.fillRect(0, 0, W, H);
    const k = W / MAP_W;
    for (let id = 1; id < v.prov.length; id++) {
      const row = v.prov[id], p = map.provinces[id];
      if (!row || !p || !p.area) continue;
      const owner = v.nations[row[0]];
      g.fillStyle = row[0] === v.player ? '#d9b04a' : owner?.color ?? '#9a9278';
      const r = Math.max(0.8, Math.sqrt(p.area / Math.PI) * k * 1.05);
      g.beginPath(); g.arc(p.seedX * k, p.seedY * k, r, 0, Math.PI * 2); g.fill();
    }
    atlas.current = c;
  }
  useEffect(() => {
    let raf = 0, last = '';
    const draw = () => {
      raf = requestAnimationFrame(draw);
      const cv = ref.current, at = atlas.current, cam = cameraPx();
      if (!cv || !at || !cam) return;
      const k = W / MAP_W;
      const cx = (((cam[0] % MAP_W) + MAP_W) % MAP_W) * k, cy = cam[1] * k;
      const sig = `${cx.toFixed(1)}:${cy.toFixed(1)}:${atlasKey.current}`;
      if (sig === last) return;
      last = sig;
      const g = cv.getContext('2d')!, D = cv.width, span = W * GLOBE_SPAN;
      g.clearRect(0, 0, D, D);
      g.save();
      g.beginPath(); g.arc(D / 2, D / 2, D / 2, 0, Math.PI * 2); g.clip();
      const sc = D / span, ox = D / 2 - cx * sc, oy = D / 2 - cy * sc;
      for (const dx of [-W, 0, W]) g.drawImage(at, ox + dx * sc, oy, W * sc, at.height * sc);
      // the view's frame
      g.strokeStyle = 'rgba(255,240,200,0.85)'; g.lineWidth = 1.5;
      g.strokeRect(D / 2 - 12, D / 2 - 8, 24, 16);
      g.restore();
    };
    draw();
    return () => cancelAnimationFrame(raf);
  }, []);
  const click = (e: MouseEvent) => {
    const cv = ref.current, cam = cameraPx();
    if (!cv || !cam) return;
    const r = cv.getBoundingClientRect();
    const span = MAP_W * GLOBE_SPAN;
    const px = cam[0] + ((e.clientX - r.left) / r.width - 0.5) * span;
    const py = cam[1] + ((e.clientY - r.top) / r.height - 0.5) * span;
    focusPx(((px % MAP_W) + MAP_W) % MAP_W, py, undefined);
  };
  return (
    <div class="globe" data-tip="Where we are — click to fly there">
      <canvas ref={ref} width={170} height={170} onClick={click} />
      <span class="globe-shade" />
    </div>
  );
}

function Dock({ kind }: { kind: NonNullable<typeof store.ui.dock> }) {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const close = () => store.set({ dock: null });
  let title = '', body: any = null;
  if (kind === 'factions') {
    const list = Object.values(v.nations).filter((n) => n.alive).sort((a, b) => (a.tag === me ? -1 : b.tag === me ? 1 : 0) || (atWar(me, b.tag) ? 1 : 0) - (atWar(me, a.tag) ? 1 : 0) || Number(b.major) - Number(a.major) || a.name.localeCompare(b.name));
    title = `Known factions (${list.length})`;
    body = list.slice(0, 60).map((n) => {
      const rel = v.rel?.[n.tag] ?? 0;
      const status = n.tag === me ? 'You' : atWar(me, n.tag) ? 'Hostile' : sameFaction(me, n.tag) ? 'Allied' : n.overlord === me ? 'Our subject' : n.overlord ? `Subject of ${v.nations[n.overlord]?.name ?? n.overlord}` : rel >= 50 ? 'Friendly' : rel <= -50 ? 'Unfriendly' : 'Neutral';
      const tone = status === 'Hostile' || status === 'Unfriendly' ? 'bad' : status === 'Allied' || status === 'Friendly' || status === 'Our subject' ? 'good' : n.tag === me ? 'me' : '';
      return (
        <button class={`dk-row ${n.tag === me ? 'me' : ''}`} onClick={() => focusProvince(n.capital, 22)} onContextMenu={(e) => { e.preventDefault(); store.set({ panel: 'diplomacy', diploTarget: n.tag, dock: null }); }} data-tip={`${n.name}\n${s.cat?.govNames[n.gov] ?? n.gov}${n.tag !== me ? `\nRelations ${rel > 0 ? '+' : ''}${Math.round(rel)}` : ''}\nClick: fly to the capital · right-click: diplomacy`}>
          <img class="dk-flag" src={flagURL(n.flag, 36, 24)} alt="" />
          <span class="dk-text"><b>{n.name}</b><i class={tone}>{status}</i></span>
          <span class={`dk-dot ${tone}`} />
        </button>
      );
    });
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
        <button class="dk-row" onClick={() => store.set({ panel: 'wars', dock: null })}>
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
    ];
    title = 'Map modes';
    body = MODES.map((m, i) => (
      <button class={`dk-row ${s.ui.mapMode === m.id ? 'me' : ''}`} onClick={() => setMapMode(m.id)}>
        <span class="dk-ico"><Icon name={m.icon} size={16} /></span>
        <span class="dk-text"><b>{m.label}</b><i>Shortcut {i + 1}</i></span>
      </button>
    ));
  }
  return (
    <div class="cmd-plate dock">
      <div class="dk-head"><span>{title}</span><button onClick={close} aria-label="Close"><Icon name="close" size={14} /></button></div>
      <div class="dk-body">{body}</div>
    </div>
  );
}

// ---- left edge: notifications -------------------------------------------------------------------------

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
    <div class="cmd-notes">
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
                icon={icon} size={50} tone={color}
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
              icon={icon} size={44} tone={color}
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
