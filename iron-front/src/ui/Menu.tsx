import { useMemo, useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { continueGame, hasSave, newGame, previewNation, toMenu, toSelect } from '../app/controller';
import { call } from '../engine';
import type { NationDetail } from '../types';
import { flagURL } from './flags';
import { fmtMonth, men, money } from './fmt';
import { Icon } from './icons';

function Title() {
  return (
    <>
      <div class="title-small">A Grand Strategy of the Twentieth Century</div>
      <h1 class="title">IRON FRONT</h1>
      <div class="title-years">1900 — and beyond</div>
    </>
  );
}

export function Loading() {
  const s = useStore();
  return (
    <div class="loading">
      <div class="title-block">
        <Title />
      </div>
      <div class="loading-stage">{s.ui.error ? <span class="bad">{s.ui.error}</span> : <><span class="spinner" /> {s.ui.loadingStage}…</>}</div>
    </div>
  );
}

export function MainMenu() {
  const meta = hasSave();
  const [help, setHelp] = useState(false);
  return (
    <div class="menu-screen">
      <div class="menu-card">
        <Title />
        <p class="menu-blurb">
          January 1900. Empires span the globe, railways cross the continents, and the great powers arm for a war nobody believes will come.
          Build your industry, lay your railways, choose your allies — and steer your nation through two world wars and whatever follows.
        </p>
        <div class="menu-buttons">
          <button class="btn primary big" onClick={() => toSelect()}>
            New Campaign — 1900
          </button>
          {meta && (
            <button class="btn big" onClick={() => !continueGame() && store.toast('The saved game could not be read.', 'bad')}>
              Continue — {meta.name}, {fmtMonth(meta.date)}
            </button>
          )}
          <button class="btn big ghost" onClick={() => setHelp(true)}>
            How to Play
          </button>
        </div>
        <div class="menu-foot">Iron Front · the rules engine runs in WebAssembly</div>
      </div>
      {help && <HelpModal onClose={() => setHelp(false)} />}
    </div>
  );
}

const DIFFICULTY: Record<string, [string, string]> = {
  USA: ['Easy', 'easy'], GBR: ['Normal', 'normal'], GER: ['Normal', 'normal'], FRA: ['Normal', 'normal'], JAP: ['Normal', 'normal'],
  ITA: ['Normal', 'normal'], AUH: ['Hard', 'hard'], RUS: ['Hard', 'hard'], OTT: ['Very hard', 'vhard'], CHI: ['Very hard', 'vhard'],
};

export function NationSelect() {
  const s = useStore();
  const [historical, setHistorical] = useState(true);
  const tag = s.ui.pickNation ?? 'GER';
  const v = s.v!;
  const n = v.nations[tag];
  const majors = s.cat!.nations.filter((x) => x.major && !x.dormant);
  const d = useMemo(() => (n ? call<NationDetail>('nation', { tag }) : null), [tag]);
  const diff = DIFFICULTY[tag] ?? ['Minor power', 'hard'];
  return (
    <div class="select-screen">
      <div class="select-list panel-glass">
        <div class="panel-title">Choose your nation</div>
        <div class="select-sub">The great powers — or click any country on the map</div>
        {majors.map((m) => (
          <button class={`nation-row ${m.tag === tag ? 'active' : ''}`} onClick={() => previewNation(m.tag)}>
            <img class="flag" src={flagURL(m.flag)} />
            <span class="nr-name">{m.name}</span>
            <span class={`diff ${DIFFICULTY[m.tag]?.[1]}`}>{DIFFICULTY[m.tag]?.[0]}</span>
          </button>
        ))}
        <div class="select-back">
          <button class="btn ghost" onClick={() => toMenu()}>
            ← Back
          </button>
        </div>
      </div>
      {n && d && (
        <div class="select-detail panel-glass">
          <div class="sd-head">
            <img class="flag big" src={flagURL(n.flag, 90, 60)} />
            <div>
              <div class="sd-name">{n.name}</div>
              <div class="sd-gov">{s.cat!.govNames[n.gov]}</div>
            </div>
            <span class={`diff ${diff[1]}`}>{diff[0]}</span>
          </div>
          <p class="sd-desc">{d.desc || `A ${n.major ? 'great' : 'minor'} power at the dawn of the twentieth century. Survive, grow and choose your friends wisely.`}</p>
          <div class="sd-stats">
            <Stat label="Provinces" value={d.provinces} />
            <Stat label="Factories" value={d.factories} />
            <Stat label="GDP / year" value={money(d.gdp)} />
            <Stat label="Revenue / month" value={money(d.revenue)} />
            <Stat label="Divisions" value={d.divisions} />
            <Stat label="Men under arms" value={men(d.men)} />
          </div>
          <label class="check">
            <input type="checkbox" checked={historical} onChange={(ev) => setHistorical((ev.target as HTMLInputElement).checked)} />
            <span>Historical AI — other nations follow the course of history unless you change it</span>
          </label>
          <button class="btn primary big wide" onClick={() => newGame(tag, historical)}>
            <Icon name="flag" /> Lead {n.name}
          </button>
        </div>
      )}
    </div>
  );
}

function Stat({ label, value }: { label: string; value: string | number }) {
  return (
    <div class="stat">
      <div class="stat-v">{value}</div>
      <div class="stat-l">{label}</div>
    </div>
  );
}

export function HelpModal({ onClose }: { onClose: () => void }) {
  return (
    <div class="modal-back" onClick={onClose}>
      <div class="modal help-modal" onClick={(e) => e.stopPropagation()}>
        <div class="modal-title">How to Play</div>
        <div class="help-body">
          <h3>The map</h3>
          <p>Drag the map (or use WASD, or push the cursor to the screen edge) to pan; scroll to zoom — the camera tilts down to the land as it comes close, and the world wraps around. Keys 1–6 switch map modes; R opens the roads and railways.</p>
          <h3>Armies</h3>
          <p>
            Click a province and your divisions there are selected at once; right-click another province to march. To move only some of them, pick
            divisions in the army panel or click a single counter. Troops follow roads and railways in peacetime — trains are fastest, far behind the
            front — and cross open country only in a war zone. Hover over an enemy to see the odds.
          </p>
          <h3>The economy</h3>
          <p>
            All money is in real dollars of the day: taxes, customs, oil sales and loans come in; administration, the armed forces, construction and
            interest go out. Prices rise with the years and with war; print money and inflation follows. Oil fuels the tanks, ships and aircraft.
            Earthquakes, floods, droughts and epidemics strike as they did.
          </p>
          <h3>Intelligence</h3>
          <p>You see enemy troops only near your borders and where your spies have built networks — fund them in the diplomacy panel.</p>
          <p class="muted">Press Enter to end the turn: three months in peacetime, one month at war. The game goes on after 1945.</p>
        </div>
        <button class="btn primary" onClick={onClose}>
          Understood
        </button>
      </div>
    </div>
  );
}
