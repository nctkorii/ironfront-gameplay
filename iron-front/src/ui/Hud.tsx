// The war room's fixed furniture: the command bar across the top (nation, resources, the clock), the command rail
// down the left (every department of state), the map-mode selector, the news ticker, toasts and tooltips.
import { useEffect, useRef, useState } from 'preact/hooks';
import { store, useStore, type MapMode, type Panel } from '../app/store';
import { SPEEDS, focusProvince, saveGame, setMapMode, setSpeed, toggleRoads, toMenu, togglePause, blockingDecisions } from '../app/controller';
import { flagURL } from './flags';
import { Icon } from './icons';
import { barrels, fmtDay, men, money, moneyExact, moneySigned, signed } from './fmt';

export function TopBar() {
  const s = useStore();
  const v = s.v!;
  const me = v.me;
  const n = v.player ? v.nations[v.player] : null;
  if (!me || !n) return null;
  const a = me.acc;
  const gov = s.cat?.govNames[me.gov] ?? me.gov;
  const moneyTip = [
    `Treasury: ${moneyExact(me.treasury)}`,
    `Taxes: +${money(a.tax)}`,
    a.tariffs ? `Customs duties: +${money(a.tariffs)}` : '',
    a.oilIncome ? `Oil sales: +${money(a.oilIncome)}` : '',
    a.goldIncome ? `Gold mines: +${money(a.goldIncome)}` : '',
    a.tradeIn ? `Export contracts: +${money(a.tradeIn)}` : '',
    a.repIn ? `Reparations received: +${money(a.repIn)}` : '',
    `Civil administration: −${money(a.civil)}`,
    `Army: −${money(a.army)}`,
    a.navy ? `Navy: −${money(a.navy)}` : '',
    a.air ? `Air force: −${money(a.air)}` : '',
    a.construction ? `Construction: −${money(a.construction)}` : '',
    a.production ? `Military production: −${money(a.production)}` : '',
    a.interest ? `Interest on the national debt: −${money(a.interest)}` : '',
    a.repOut ? `Reparations paid: −${money(a.repOut)}` : '',
    a.oilImports ? `Oil bought on the world market: −${money(a.oilImports)}` : '',
    a.tradeOut ? `Import contracts: −${money(a.tradeOut)}` : '',
    a.intel ? `Intelligence services: −${money(a.intel)}` : '',
    `Net per month: ${moneySigned(a.net)}`,
    me.debt ? `National debt: ${money(me.debt)}` : '',
    `Prices ×${v.cpi.toFixed(2)} of 1900${me.priceLevel > 1.05 ? `; our own currency ×${me.priceLevel.toFixed(2)} — inflation` : ''}`,
  ].filter(Boolean).join('\n');
  const oilTip = [
    `Oil produced: ${barrels(a.oilProd)} a month (contracts included)`,
    `Oil used by the forces and industry: ${barrels(a.oilUse)} a month`,
    `World price: $${v.oilPrice.toFixed(2)} a barrel`,
    a.oilShortage ? 'SHORTAGE — motorised units, tanks, ships and aircraft lose effectiveness' : '',
  ].filter(Boolean).join('\n');
  const stabTip = [`Stability ${me.stability.toFixed(0)}% → ${a.stabilityTarget.toFixed(0)}%`, ...me.stabRows.map(([k, x]) => `${k}: ${signed(x, 0)}`), 'Below 20% revolution becomes possible.'].join('\n');
  const wsTip = [`War support ${me.warSupport.toFixed(0)}% → ${a.warSupportTarget.toFixed(0)}%`, ...me.wsRows.map(([k, x]) => `${k}: ${signed(x, 0)}`), `War exhaustion: ${me.warExhaustion.toFixed(0)}`].join('\n');
  const tech = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const head = me.cabinet?.head;
  return (
    <div class="cmdbar">
      <button class="cb-nation" onClick={() => store.set({ panel: store.ui.panel === 'government' ? null : 'government' })} data-tip={`${n.name}\n${gov}${head ? `\nHead of government: ${head.name}` : ''}\nClick for the government`}>
        <img class="cb-flag" src={flagURL(n.flag, 66, 44)} alt="" />
        <div class="cb-names">
          <div class="cb-name">{n.name}</div>
          <div class="cb-gov">{gov}</div>
        </div>
      </button>
      <div class="cb-gauges">
        <Gauge icon="money" label="Treasury" value={money(me.treasury)} delta={moneySigned(a.net) + '/mo'} neg={a.net < 0} tip={moneyTip} bad={me.treasury < 0} onClick={() => store.set({ panel: 'economy' })} />
        <Gauge icon="industry" label="GDP" value={money(a.gdp)} tip={`Gross domestic product: ${money(a.gdp)} a year\nGovernment revenue: ${money(a.revenue)} a month`} onClick={() => store.set({ panel: 'economy' })} />
        <Gauge icon="oil" label="Oil" value={barrels(a.oilProd - a.oilUse)} neg={a.oilProd < a.oilUse} tip={oilTip} bad={a.oilShortage} onClick={() => store.set({ panel: 'trade' })} />
        <Gauge icon="manpower" label="Manpower" value={men(me.manpower)} tip={`Trained men available: ${men(me.manpower)}\nOf at most ${men(a.manpowerMax)} under the current conscription law\nRegrows ${men(a.manpowerRegen)} a month`} onClick={() => store.set({ panel: 'military' })} />
        <Gauge icon="pp" label="Political power" value={me.pp.toFixed(0)} delta={signed(a.pp, 1)} tip={`Political power: ${me.pp.toFixed(0)} (+${a.pp.toFixed(2)} a month)\nSpent on laws, appointments and diplomacy.`} onClick={() => store.set({ panel: 'government' })} />
        <Gauge icon="stability" label="Stability" value={`${me.stability.toFixed(0)}%`} tip={stabTip} bad={me.stability < 25} onClick={() => store.set({ panel: 'laws' as Panel })} />
        <Gauge icon="warSupport" label="War support" value={`${me.warSupport.toFixed(0)}%`} tip={wsTip} onClick={() => store.set({ panel: 'laws' as Panel })} />
        <button class="gauge research" onClick={() => store.set({ panel: store.ui.panel === 'research' ? null : 'research' })} data-tip={tech ? `Researching ${tech.name}\n${Math.round(me.researchProgress)} / ${Math.round(me.researchCost)}\n+${a.research.toFixed(1)} a month` : 'Nothing is being researched!\nClick to choose.'}>
          <Icon name="research" />
          {tech ? (
            <span class="g-tech">
              <span class="g-tech-name">{tech.name}</span>
              <span class="g-tech-bar"><i style={{ width: `${Math.min(100, (me.researchProgress / Math.max(1, me.researchCost)) * 100)}%` }} /></span>
            </span>
          ) : (
            <span class="g-v alarm">Idle</span>
          )}
        </button>
      </div>
      <Clock />
      <div class="cb-sys">
        <button class="icon-btn" onClick={() => saveGame()} data-tip="Save the game">
          <Icon name="save" />
        </button>
        <button class="icon-btn" onClick={() => store.set({ panel: store.ui.panel === 'settings' ? null : 'settings' })} data-tip="Settings (graphics quality)">
          <Icon name="settings" />
        </button>
        <button class="icon-btn" onClick={() => store.set({ panel: store.ui.panel === 'help' ? null : 'help' })} data-tip="How to play">
          <Icon name="help" />
        </button>
        <button class="icon-btn" onClick={() => { saveGame(true); toMenu(); }} data-tip="Save and return to the main menu">
          <Icon name="menu" />
        </button>
      </div>
    </div>
  );
}

function Gauge({ icon, label, value, delta, neg, tip, bad, onClick }: { icon: string; label: string; value: string; delta?: string; neg?: boolean; tip: string; bad?: boolean; onClick?: () => void }) {
  return (
    <button class={`gauge ${bad ? 'bad' : ''}`} data-tip={tip} aria-label={label} onClick={onClick}>
      <Icon name={icon} />
      <span class="g-body">
        <span class="g-l">{label}</span>
        <span class="g-v">{value}{delta != null && <span class={`g-d ${neg ? 'neg' : ''}`}>{delta}</span>}</span>
      </span>
    </button>
  );
}

const SPEED_NAMES = ['Paused', 'Slowest — a day every 2.4 s', 'Slow — a day every 1.2 s', 'Normal — a day every 0.6 s', 'Fast — a day every 0.3 s', 'Fastest — about nine days a second'];

/** The war-room clock: the date, pause, and five speeds. */
function Clock() {
  const s = useStore();
  const v = s.v!;
  const c = s.ui.clock;
  const war = v.wars.some((w) => w.attackers.includes(v.player!) || w.defenders.includes(v.player!));
  const blocked = blockingDecisions().length > 0;
  return (
    <div class={`clock ${c.speed ? 'running' : 'paused'} ${war ? 'war' : ''}`}>
      <div class="clk-date" data-tip={`Day ${v.day} of the campaign\n${war ? 'Our nation is at war' : 'Our nation is at peace'}`}>
        <div class="clk-day">{fmtDay(v.date)}</div>
        <div class="clk-state">{blocked ? 'Decision awaits' : c.speed ? 'Time is running' : 'Paused'} · {war ? 'At war' : 'At peace'}</div>
      </div>
      <button class={`clk-play ${c.speed ? 'on' : ''}`} onClick={() => togglePause()} data-tip={`${c.speed ? 'Pause' : 'Resume'} (Space)`}>
        <Icon name={c.speed ? 'pause' : 'play'} size={18} />
      </button>
      <div class="clk-speeds" role="radiogroup" aria-label="Game speed">
        {SPEEDS.slice(1).map((_, i) => (
          <button class={`spd ${c.speed >= i + 1 ? 'lit' : ''} ${c.speed === i + 1 ? 'cur' : ''}`} onClick={() => setSpeed(i + 1)} data-tip={`${SPEED_NAMES[i + 1]} (+/−)`} aria-label={`Speed ${i + 1}`} />
        ))}
      </div>
    </div>
  );
}

interface NavItem {
  id: Exclude<Panel, null>;
  icon: string;
  label: string;
  tip: string;
}

const NAV: NavItem[] = [
  { id: 'government', icon: 'cabinet', label: 'Government', tip: 'Head of government, ministers, generals and elections' },
  { id: 'council', icon: 'politics', label: 'Council', tip: 'The government\'s institutions, councillors and policies; the annual session' },
  { id: 'laws', icon: 'laws', label: 'Laws', tip: 'Laws, stability and war support' },
  { id: 'economy', icon: 'economy', label: 'Economy', tip: 'Budget, debt, oil and construction' },
  { id: 'trade', icon: 'trade', label: 'Trade', tip: 'Contracts for oil, coal, iron and manufactures with other nations' },
  { id: 'military', icon: 'army', label: 'Military', tip: 'Raise divisions, build ships and aircraft; our armies' },
  { id: 'forces', icon: 'navy', label: 'Navy & Air', tip: 'Our fleets and air wings, harbours and airfields' },
  { id: 'research', icon: 'research', label: 'Research', tip: 'The research tree' },
  { id: 'diplomacy', icon: 'diplomacy', label: 'Diplomacy', tip: 'Negotiate treaties, alliances, peace and surrender; the diplomatic history' },
  { id: 'spies', icon: 'locate', label: 'Intelligence', tip: 'Agents abroad, their networks and missions; counter-intelligence at home' },
  { id: 'wars', icon: 'wars', label: 'Wars', tip: 'Our wars, battles and peace' },
  { id: 'occupation', icon: 'fort', label: 'Occupation', tip: 'Occupied territory: how it is ruled, and the resistance' },
  { id: 'ledger', icon: 'ledger', label: 'World', tip: 'The powers of the world ranked' },
  { id: 'log', icon: 'log', label: 'Log', tip: 'Everything that has happened' },
  { id: 'roads', icon: 'rail', label: 'Roads', tip: 'Roads and railways (R): the network, its traffic, and new construction' },
];

export function SideNav() {
  const s = useStore();
  const v = s.v!;
  const me = v.me;
  const player = v.player!;
  const alerts: Partial<Record<string, 'alarm' | 'info'>> = {
    research: me && !me.research ? 'alarm' : undefined,
    wars: v.battlesNow?.some((b) => b.atk.includes(player) || b.def.includes(player)) ? 'alarm' : v.wars.some((w) => w.attackers.includes(player) || w.defenders.includes(player)) ? 'info' : undefined,
    economy: me && (me.acc.net < 0 || me.acc.oilShortage) ? 'alarm' : undefined,
    trade: me && me.acc.oilShortage ? 'alarm' : undefined,
    government: me?.nextElection && me.nextElection.y === v.date.y && me.nextElection.m - v.date.m <= 2 && me.nextElection.m >= v.date.m ? 'info' : undefined,
    diplomacy: v.proposals?.some((p) => p.to === player && p.status === 'Pending') ? 'alarm' : undefined,
    council: v.pending.some((p) => p.kind === 'Council') ? 'alarm' : undefined,
    occupation: (v.occupied ?? 0) > 0 ? 'info' : undefined,
  };
  return (
    <nav class="rail">
      {NAV.map((it) => (
        <button
          class={`rail-btn ${s.ui.panel === it.id ? 'on' : ''}`}
          onClick={() => (it.id === 'roads' ? toggleRoads() : store.set({ panel: s.ui.panel === it.id ? null : it.id }))}
          data-tip={`${it.label}\n${it.tip}`}
        >
          <Icon name={it.icon} size={21} />
          <span class="rail-label">{it.label}</span>
          {alerts[it.id] && <span class={`rail-dot ${alerts[it.id]}`} />}
        </button>
      ))}
    </nav>
  );
}

const MODES: { id: MapMode; label: string; icon: string }[] = [
  { id: 'political', label: 'Political', icon: 'flag' },
  { id: 'diplomatic', label: 'Diplomatic', icon: 'diplomacy' },
  { id: 'industry', label: 'Industry', icon: 'industry' },
  { id: 'terrain', label: 'Terrain', icon: 'globe' },
  { id: 'government', label: 'Government', icon: 'politics' },
  { id: 'resources', label: 'Resources', icon: 'oil' },
  { id: 'supply', label: 'Supply', icon: 'goods' },
];

export function MapModes() {
  const s = useStore();
  return (
    <div class="mapmodes">
      <span class="mm-title">Map</span>
      {MODES.map((m, i) => (
        <button class={`mm ${s.ui.mapMode === m.id ? 'on' : ''}`} onClick={() => setMapMode(m.id)} data-tip={`${m.label} map (${i + 1})`}>
          <Icon name={m.icon} size={17} />
        </button>
      ))}
    </div>
  );
}

/** The last dispatches, as a strip of telegrams. */
export function Feed() {
  const s = useStore();
  const v = s.v!;
  if (s.ui.panel || s.ui.selectedProv || s.ui.selectedUnits.length) return null;
  const items = v.log.filter((l) => l.kind !== 'Battle' || (v.player && l.tags?.includes(v.player))).slice(-5).reverse();
  return (
    <div class="feed">
      <div class="feed-head">Dispatches</div>
      {items.map((l) => (
        <div class={`feed-item k-${l.kind.toLowerCase()}`} onClick={() => l.prov && focusProvince(l.prov)}>
          <span class="fi-date">{l.date.d ?? 1} {['JAN', 'FEB', 'MAR', 'APR', 'MAY', 'JUN', 'JUL', 'AUG', 'SEP', 'OCT', 'NOV', 'DEC'][l.date.m - 1]}</span>
          <span class="fi-text">{l.text}</span>
        </div>
      ))}
    </div>
  );
}

export function Toasts() {
  const s = useStore();
  return (
    <div class="toasts">
      {s.ui.toasts.map((t) => (
        <div class={`toast ${t.kind}`} key={t.id}>
          <span class="toast-stamp">{t.kind === 'bad' ? 'URGENT' : t.kind === 'good' ? 'REPORT' : 'NOTE'}</span>
          {t.text}
        </div>
      ))}
    </div>
  );
}

export function HoverPreview() {
  const s = useStore();
  const hp = s.ui.hoverPreview;
  if (!hp) return null;
  return <div class="hover-preview" style={{ left: hp.x + 16, top: hp.y + 16 }} dangerouslySetInnerHTML={{ __html: hp.html }} />;
}

/** Global tooltip for anything with a data-tip attribute. */
export function TooltipLayer() {
  const ref = useRef<HTMLDivElement>(null);
  const [tip, setTip] = useState<string | null>(null);
  const [tipx, setTipx] = useState<{ t: string; r: [string, string, string?][]; n?: string } | null>(null);
  useEffect(() => {
    let current: Element | null = null;
    const over = (e: MouseEvent) => {
      const el = (e.target as Element)?.closest?.('[data-tip],[data-tipx]');
      if (el !== current) {
        current = el;
        const x = el?.getAttribute('data-tipx');
        if (x) { try { setTipx(JSON.parse(x)); } catch { setTipx(null); } setTip(null); }
        else { setTipx(null); setTip(el ? el.getAttribute('data-tip') : null); }
      }
      if (ref.current) {
        const w = ref.current.offsetWidth, h = ref.current.offsetHeight;
        const x = Math.min(window.innerWidth - w - 8, e.clientX + 14);
        const y = e.clientY + 18 + h > window.innerHeight ? e.clientY - h - 12 : e.clientY + 18;
        ref.current.style.transform = `translate(${x}px, ${y}px)`;
      }
    };
    const out = () => {
      current = null;
      setTip(null);
      setTipx(null);
    };
    // a click opens something: the tip goes away and stays away until the pointer reaches another element
    const pressed = () => { setTip(null); setTipx(null); };
    document.addEventListener('mousemove', over);
    document.addEventListener('mouseleave', out);
    document.addEventListener('pointerdown', pressed, true);
    return () => {
      document.removeEventListener('mousemove', over);
      document.removeEventListener('mouseleave', out);
      document.removeEventListener('pointerdown', pressed, true);
    };
  }, []);
  return (
    <div ref={ref} class={`tooltip ${tip || tipx ? 'on' : ''}`}>
      {tip?.split('\n').map((line, i) => <div class={i === 0 ? 'tt-head' : ''}>{line}</div>)}
      {tipx && (
        <>
          <div class="tt-head">{tipx.t}</div>
          <table class="tt-table">
            {tipx.r.map(([l, val, tone]) => <tr class={tone ?? ''}><td>{l}</td><td>{val}</td></tr>)}
          </table>
          {tipx.n && <div class="tt-note">{tipx.n}</div>}
        </>
      )}
    </div>
  );
}

export function GameOver() {
  const s = useStore();
  const go = s.v?.over;
  if (!go) return null;
  return (
    <div class="modal-back">
      <div class="modal telegram gameover">
        <div class="tg-head">{go.victory ? 'VICTORY' : 'THE END'}</div>
        <p>{go.reason}</p>
        <button class="btn primary" onClick={() => toMenu()}>
          Return to the main menu
        </button>
      </div>
    </div>
  );
}

export function speedLabel(n: number) {
  return SPEED_NAMES[n] ?? '';
}
