import { useEffect, useRef, useState } from 'preact/hooks';
import { store, useStore, type MapMode, type Panel } from '../app/store';
import { doEndTurn, focusProvince, saveGame, setMapMode, toMenu } from '../app/controller';
import { computeEconomy, industryCap, EXPORT_RATE } from '../game/economy';
import { politicsBreakdown } from '../game/politics';
import { GOV_NAMES, fmtDateLong, fmtManpower, fmtMoney, signed } from '../game/util';
import { TECH_BY_ID } from '../data/techs';
import { techCost } from '../game/economy';
import { flagURL } from './flags';
import { Icon } from './icons';
import { isAtWar } from '../game/query';

export function Tip({ tip, children, class: cls }: { tip: string; children: any; class?: string }) {
  return (
    <div class={cls} data-tip={tip}>
      {children}
    </div>
  );
}

export function TopBar() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const e = computeEconomy(g, g.player);
  const pb = politicsBreakdown(g, g.player);
  const cap = industryCap(e.industry);
  const exporting = n.industry >= cap - 1;
  const moneyTip = [
    `Money: ${fmtMoney(n.money)}`,
    `Taxes & trade: +${e.income.toFixed(1)}`,
    e.gold ? `  incl. gold mines: +${e.gold.toFixed(1)}` : '',
    exporting ? `Industrial exports: +${(e.industry * EXPORT_RATE).toFixed(1)}` : '',
    `Army, fleet & air upkeep: −${e.upkeep.toFixed(1)}`,
    e.oilImportCost ? `Oil imports: −${e.oilImportCost.toFixed(1)}` : '',
    e.reparationsOut ? `Reparations paid: −${e.reparationsOut.toFixed(1)}` : '',
    n.last.reparationsIn ? `Reparations received: +${n.last.reparationsIn.toFixed(1)}` : '',
    e.blockaded ? 'BLOCKADED: trade income −25%' : '',
    `Net per month: ${signed(e.net + (exporting ? e.industry * EXPORT_RATE : 0))}`,
  ].filter(Boolean).join('\n');
  const indTip = [
    `Industry stockpile: ${Math.round(n.industry)} / ${Math.round(cap)}`,
    `Factories: ${e.factories.toFixed(1)} → +${e.industry.toFixed(1)} per month`,
    e.resourceNote,
    exporting ? 'Warehouses are full: the surplus is exported for money.' : 'Spend industry on divisions, ships, aircraft and construction.',
  ].filter(Boolean).join('\n');
  const stabTip = ['Stability ' + n.stability.toFixed(0) + '% → ' + n.last.stabilityTarget.toFixed(0) + '%', ...pb.stability.map(([k, v]) => `${k}: ${signed(v, 0)}`), 'Below 25% rival ideologies may seize power.'].join('\n');
  const wsTip = ['War support ' + n.warSupport.toFixed(0) + '% → ' + n.last.warSupportTarget.toFixed(0) + '%', ...pb.warSupport.map(([k, v]) => `${k}: ${signed(v, 0)}`), `War exhaustion: ${n.warExhaustion.toFixed(0)}`].join('\n');
  const tech = n.research.tech ? TECH_BY_ID[n.research.tech] : null;
  const war = isAtWar(g, g.player);
  return (
    <div class="topbar">
      <button class="tb-nation" onClick={() => store.set({ panel: store.ui.panel === 'politics' ? null : 'politics' })} data-tip={`${n.name}\n${GOV_NAMES[n.gov]}\nClick for politics`}>
        <img class="flag" src={flagURL(n.flag, 60, 40)} />
        <div>
          <div class="tb-name">{n.name}</div>
          <div class="tb-gov">{GOV_NAMES[n.gov]}</div>
        </div>
      </button>
      <div class="tb-res">
        <Res icon="money" label="Money" value={fmtMoney(n.money)} delta={e.net} tip={moneyTip} bad={n.money < 0} />
        <Res icon="industry" label="Industry" value={fmtMoney(n.industry)} delta={e.industry} tip={indTip} />
        <Res icon="manpower" label="Manpower" value={fmtManpower(n.manpower)} tip={`Available recruits: ${fmtManpower(n.manpower)}\nConscription pool: ${fmtManpower(e.manpowerMax)}\nRegrows ${fmtManpower(e.manpowerRegen)} per month`} />
        <Res icon="pp" label="Political power" value={n.pp.toFixed(0)} delta={e.pp} tip={`Political power: ${n.pp.toFixed(0)} (+${e.pp.toFixed(2)}/month)\nSpend it on laws and diplomacy.`} />
        <Res icon="stability" label="Stability" value={`${n.stability.toFixed(0)}%`} tip={stabTip} bad={n.stability < 30} />
        <Res icon="warSupport" label="War support" value={`${n.warSupport.toFixed(0)}%`} tip={wsTip} />
        <Res icon="oil" label="Oil" value={`${e.oilProd.toFixed(0)}/${e.oilUse.toFixed(0)}`} tip={`Oil produced: ${e.oilProd.toFixed(1)}\nOil used by armour, aircraft and fleets: ${e.oilUse.toFixed(1)}\n${e.oilShortage ? 'SHORTAGE — mechanised forces weakened' : e.oilImportCost ? `Deficit imported for ${e.oilImportCost.toFixed(1)} money` : 'Self-sufficient'}`} bad={e.oilShortage} />
        <button class="res research" onClick={() => store.set({ panel: store.ui.panel === 'research' ? null : 'research' })} data-tip={tech ? `Researching ${tech.name}\n${Math.round(n.research.progress)} / ${techCost(g, n, tech.id)}\n+${e.research.toFixed(1)} per month` : 'Nothing is being researched!\nClick to choose a technology.'}>
          <Icon name="research" />
          {tech ? (
            <span class="res-tech">
              <span class="rt-name">{tech.name}</span>
              <span class="rt-bar"><i style={{ width: `${Math.min(100, (n.research.progress / techCost(g, n, tech.id)) * 100)}%` }} /></span>
            </span>
          ) : (
            <span class="res-v bad">Idle</span>
          )}
        </button>
      </div>
      <div class="tb-date" data-tip={`${g.monthsPerTurn === 1 ? 'Wartime: one month per turn' : 'Peacetime: three months per turn'}\nTurn ${g.turn}`}>
        <div class="tb-day">{fmtDateLong(g.date)}</div>
        <div class={`tb-turn ${war ? 'war' : ''}`}>{war ? 'AT WAR' : 'At peace'} · Turn {g.turn}</div>
      </div>
      <div class="tb-sys">
        <button class="icon-btn" onClick={() => saveGame()} data-tip="Save game">
          <Icon name="save" />
        </button>
        <button class="icon-btn" onClick={() => store.set({ panel: store.ui.panel === 'help' ? null : 'help' })} data-tip="How to play">
          <Icon name="help" />
        </button>
        <button class="icon-btn" onClick={() => { saveGame(); toMenu(); }} data-tip="Save and return to the main menu">
          <Icon name="menu" />
        </button>
      </div>
    </div>
  );
}

function Res({ icon, label, value, delta, tip, bad }: { icon: string; label: string; value: string; delta?: number; tip: string; bad?: boolean }) {
  return (
    <div class="res" data-tip={tip} aria-label={label}>
      <Icon name={icon} />
      <span class={`res-v ${bad ? 'bad' : ''}`}>{value}</span>
      {delta != null && <span class={`res-d ${delta < 0 ? 'neg' : ''}`}>{signed(delta)}</span>}
    </div>
  );
}

const NAV: { id: Exclude<Panel, null>; icon: string; label: string; key?: string }[] = [
  { id: 'politics', icon: 'politics', label: 'Politics' },
  { id: 'economy', icon: 'economy', label: 'Economy' },
  { id: 'military', icon: 'military', label: 'Military' },
  { id: 'research', icon: 'research', label: 'Research' },
  { id: 'diplomacy', icon: 'diplomacy', label: 'Diplomacy' },
  { id: 'wars', icon: 'wars', label: 'Wars' },
  { id: 'ledger', icon: 'ledger', label: 'World' },
  { id: 'log', icon: 'log', label: 'Log' },
];

export function SideNav() {
  const s = useStore();
  const g = s.g!;
  const n = g.nations[g.player];
  const alerts: Partial<Record<string, boolean>> = {
    research: !n.research.tech,
    wars: isAtWar(g, g.player),
    economy: n.construction.length < 2 && n.money > 100,
  };
  return (
    <div class="sidenav">
      {NAV.map((it) => (
        <button class={`nav-btn ${s.ui.panel === it.id ? 'active' : ''}`} onClick={() => store.set({ panel: s.ui.panel === it.id ? null : it.id })} data-tip={it.label}>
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
  const g = s.g!;
  const pending = g.pending.length;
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
        <span class="et-main">{s.ui.processing ? 'The world turns…' : pending ? 'Decisions pending' : 'End Turn'}</span>
        <span class="et-sub">{g.monthsPerTurn === 1 ? '1 month' : '3 months'} · Enter</span>
      </button>
    </div>
  );
}

export function Feed() {
  const s = useStore();
  const g = s.g!;
  const items = g.log.filter((l) => l.kind !== 'battle' || l.tags?.includes(g.player)).slice(-7).reverse();
  return (
    <div class="feed">
      {items.map((l) => (
        <div class={`feed-item ${l.kind}`} onClick={() => l.prov && focusProvince(l.prov)}>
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
  const go = s.g?.gameOver;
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
