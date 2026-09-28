import { useEffect, useRef, useState } from 'preact/hooks';
import { store, useStore, type MapMode, type Panel } from '../app/store';
import { doEndTurn, focusProvince, saveGame, setMapMode, toggleRoads, toMenu } from '../app/controller';
import { flagURL } from './flags';
import { Icon } from './icons';
import { barrels, fmtMonth, men, money, moneyExact, moneySigned, signed } from './fmt';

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
    a.repIn ? `Reparations received: +${money(a.repIn)}` : '',
    `Civil administration: −${money(a.civil)}`,
    `Army: −${money(a.army)}`,
    a.navy ? `Navy: −${money(a.navy)}` : '',
    a.air ? `Air force: −${money(a.air)}` : '',
    a.construction ? `Construction: −${money(a.construction)}` : '',
    a.production ? `Military production: −${money(a.production)}` : '',
    a.interest ? `Interest on the national debt: −${money(a.interest)}` : '',
    a.repOut ? `Reparations paid: −${money(a.repOut)}` : '',
    a.oilImports ? `Oil imports: −${money(a.oilImports)}` : '',
    a.intel ? `Intelligence services: −${money(a.intel)}` : '',
    `Net per month: ${moneySigned(a.net)}`,
    me.debt ? `National debt: ${money(me.debt)}` : '',
    `Prices ×${v.cpi.toFixed(2)} of 1900${me.priceLevel > 1.05 ? `; our own currency ×${me.priceLevel.toFixed(2)} — inflation` : ''}`,
  ].filter(Boolean).join('\n');
  const oilTip = [
    `Oil produced: ${barrels(a.oilProd)} a month`,
    `Oil used by the forces: ${barrels(a.oilUse)} a month`,
    `World price: $${v.oilPrice.toFixed(2)} a barrel`,
    a.oilShortage ? 'SHORTAGE — motorised units, tanks, ships and aircraft lose effectiveness' : '',
  ].filter(Boolean).join('\n');
  const stabTip = [`Stability ${me.stability.toFixed(0)}% → ${a.stabilityTarget.toFixed(0)}%`, ...me.stabRows.map(([k, x]) => `${k}: ${signed(x, 0)}`), 'Below 20% revolution becomes possible.'].join('\n');
  const wsTip = [`War support ${me.warSupport.toFixed(0)}% → ${a.warSupportTarget.toFixed(0)}%`, ...me.wsRows.map(([k, x]) => `${k}: ${signed(x, 0)}`), `War exhaustion: ${me.warExhaustion.toFixed(0)}`].join('\n');
  const tech = me.research ? me.techs.find((t) => t.id === me.research) : null;
  const war = v.wars.some((w) => w.attackers.includes(v.player!) || w.defenders.includes(v.player!));
  return (
    <div class="topbar">
      <button class="tb-nation" onClick={() => store.set({ panel: store.ui.panel === 'politics' ? null : 'politics' })} data-tip={`${n.name}\n${gov}\nClick for politics and laws`}>
        <img class="flag" src={flagURL(n.flag, 60, 40)} />
        <div>
          <div class="tb-name">{n.name}</div>
          <div class="tb-gov">{gov}</div>
        </div>
      </button>
      <div class="tb-res">
        <Res icon="money" label="Treasury" value={money(me.treasury)} delta={moneySigned(a.net)} neg={a.net < 0} tip={moneyTip} bad={me.treasury < 0} />
        <Res icon="industry" label="GDP" value={money(a.gdp)} tip={`Gross domestic product: ${money(a.gdp)} a year\nGovernment revenue: ${money(a.revenue)} a month`} />
        <Res icon="oil" label="Oil" value={barrels(a.oilProd - a.oilUse)} neg={a.oilProd < a.oilUse} tip={oilTip} bad={a.oilShortage} />
        <Res icon="manpower" label="Manpower" value={men(me.manpower)} tip={`Men available for service: ${men(me.manpower)}\nOf at most ${men(a.manpowerMax)} under the current conscription law\nRegrows ${men(a.manpowerRegen)} a month`} />
        <Res icon="pp" label="Political power" value={me.pp.toFixed(0)} delta={signed(a.pp, 1)} tip={`Political power: ${me.pp.toFixed(0)} (+${a.pp.toFixed(2)} a month)\nSpent on laws and diplomacy.`} />
        <Res icon="stability" label="Stability" value={`${me.stability.toFixed(0)}%`} tip={stabTip} bad={me.stability < 25} />
        <Res icon="warSupport" label="War support" value={`${me.warSupport.toFixed(0)}%`} tip={wsTip} />
        <button class="res research" onClick={() => store.set({ panel: store.ui.panel === 'research' ? null : 'research' })} data-tip={tech ? `Researching ${tech.name}\n${Math.round(me.researchProgress)} / ${Math.round(me.researchCost)}\n+${a.research.toFixed(1)} a month` : 'Nothing is being researched!\nClick to choose.'}>
          <Icon name="research" />
          {tech ? (
            <span class="res-tech">
              <span class="rt-name">{tech.name}</span>
              <span class="rt-bar"><i style={{ width: `${Math.min(100, (me.researchProgress / Math.max(1, me.researchCost)) * 100)}%` }} /></span>
            </span>
          ) : (
            <span class="res-v bad">Idle</span>
          )}
        </button>
      </div>
      <div class="tb-date" data-tip={`Turn ${v.turn}\n${v.monthsPerTurn === 1 ? 'One month per turn (war)' : 'Three months per turn (peace)'}`}>
        <div class="tb-day">{fmtMonth(v.date)}</div>
        <div class={`tb-turn ${war ? 'war' : ''}`}>{war ? 'AT WAR' : 'At peace'} · Turn {v.turn}</div>
      </div>
      <div class="tb-sys">
        <button class="icon-btn" onClick={() => saveGame()} data-tip="Save the game">
          <Icon name="save" />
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

function Res({ icon, label, value, delta, neg, tip, bad }: { icon: string; label: string; value: string; delta?: string; neg?: boolean; tip: string; bad?: boolean }) {
  return (
    <div class="res" data-tip={tip} aria-label={label}>
      <Icon name={icon} />
      <span class={`res-v ${bad ? 'bad' : ''}`}>{value}</span>
      {delta != null && <span class={`res-d ${neg ? 'neg' : ''}`}>{delta}</span>}
    </div>
  );
}

const NAV: { id: Exclude<Panel, null>; icon: string; label: string }[] = [
  { id: 'politics', icon: 'politics', label: 'Politics' },
  { id: 'economy', icon: 'economy', label: 'Economy' },
  { id: 'military', icon: 'military', label: 'Military' },
  { id: 'research', icon: 'research', label: 'Research' },
  { id: 'diplomacy', icon: 'diplomacy', label: 'Diplomacy' },
  { id: 'wars', icon: 'wars', label: 'Wars' },
  { id: 'ledger', icon: 'ledger', label: 'World' },
  { id: 'log', icon: 'log', label: 'Log' },
  { id: 'roads', icon: 'rail', label: 'Roads' },
];

export function SideNav() {
  const s = useStore();
  const v = s.v!;
  const me = v.me;
  const alerts: Partial<Record<string, boolean>> = {
    research: !!me && !me.research,
    wars: !!v.player && v.wars.some((w) => w.attackers.includes(v.player!) || w.defenders.includes(v.player!)),
    economy: !!me && (me.acc.net < 0 || me.acc.oilShortage),
  };
  return (
    <div class="sidenav">
      {NAV.map((it) => (
        <button
          class={`nav-btn ${s.ui.panel === it.id ? 'active' : ''}`}
          onClick={() => (it.id === 'roads' ? toggleRoads() : store.set({ panel: s.ui.panel === it.id ? null : it.id }))}
          data-tip={it.id === 'roads' ? 'Roads and railways (R)\nThe transport network, its traffic, and new construction' : it.label}
        >
          <Icon name={it.icon} size={22} />
          {alerts[it.id] && <span class="nav-dot" />}
          <span class="nav-label">{it.label}</span>
        </button>
      ))}
    </div>
  );
}

const MODES: { id: MapMode; label: string; icon: string }[] = [
  { id: 'political', label: 'Political', icon: 'flag' },
  { id: 'diplomatic', label: 'Diplomatic', icon: 'diplomacy' },
  { id: 'industry', label: 'Industry', icon: 'industry' },
  { id: 'terrain', label: 'Terrain', icon: 'globe' },
  { id: 'government', label: 'Government', icon: 'politics' },
  { id: 'resources', label: 'Resources', icon: 'oil' },
];

export function BottomRight() {
  const s = useStore();
  const v = s.v!;
  const pending = v.pending.length;
  return (
    <div class="bottom-right">
      <div class="mapmodes">
        {MODES.map((m, i) => (
          <button class={`mm ${s.ui.mapMode === m.id ? 'active' : ''}`} onClick={() => setMapMode(m.id)} data-tip={`${m.label} map (${i + 1})`}>
            <Icon name={m.icon} size={17} />
          </button>
        ))}
      </div>
      <button class={`end-turn ${s.ui.processing ? 'busy' : ''} ${pending ? 'blocked' : ''}`} onClick={() => doEndTurn()} disabled={s.ui.processing}>
        <span class="et-main">{s.ui.processing ? 'Time passes…' : pending ? 'Decisions await' : 'End Turn'}</span>
        <span class="et-sub">{fmtMonth(v.date)} · Enter</span>
      </button>
    </div>
  );
}

export function Feed() {
  const s = useStore();
  const v = s.v!;
  if (s.ui.panel) return null;
  const items = v.log.filter((l) => l.kind !== 'Battle' || (v.player && l.tags?.includes(v.player))).slice(-6).reverse();
  return (
    <div class="feed">
      {items.map((l) => (
        <div class={`feed-item ${l.kind.toLowerCase()}`} onClick={() => l.prov && focusProvince(l.prov)}>
          {l.text}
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
  useEffect(() => {
    let current: Element | null = null;
    const over = (e: MouseEvent) => {
      const el = (e.target as Element)?.closest?.('[data-tip]');
      if (el !== current) {
        current = el;
        setTip(el ? el.getAttribute('data-tip') : null);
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
    };
    document.addEventListener('mousemove', over);
    document.addEventListener('mouseleave', out);
    return () => {
      document.removeEventListener('mousemove', over);
      document.removeEventListener('mouseleave', out);
    };
  }, []);
  return (
    <div ref={ref} class={`tooltip ${tip ? 'on' : ''}`}>
      {tip?.split('\n').map((line, i) => <div class={i === 0 ? 'tt-head' : ''}>{line}</div>)}
    </div>
  );
}

export function GameOver() {
  const s = useStore();
  const go = s.v?.over;
  if (!go) return null;
  return (
    <div class="modal-back">
      <div class="modal gameover">
        <div class={`modal-title ${go.victory ? 'good' : 'bad'}`}>{go.victory ? 'Victory' : 'The End'}</div>
        <p>{go.reason}</p>
        <button class="btn primary" onClick={() => toMenu()}>
          Return to the main menu
        </button>
      </div>
    </div>
  );
}
