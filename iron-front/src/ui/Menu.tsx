import { useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { continueGame, newGame, previewNation, toMenu, toSelect } from '../app/controller';
import { NATIONS, NATION_BY_TAG } from '../data/nations';
import { flagURL } from './flags';
import { saveMeta } from '../game/save';
import { computeEconomy } from '../game/economy';
import { divisionCount } from '../game/query';
import { GOV_NAMES, fmtDate, fmtManpower } from '../game/util';
import { Icon } from './icons';

export function Loading() {
  const s = useStore();
  return (
    <div class="loading">
      <div class="title-block">
        <div class="title-small">A Grand Strategy of the Industrial Age</div>
        <h1 class="title">IRON FRONT</h1>
        <div class="title-years">1900 — 1945</div>
      </div>
      <div class="loading-stage">
        <span class="spinner" /> {s.ui.loadingStage}…
      </div>
    </div>
  );
}

export function MainMenu() {
  const meta = saveMeta();
  const [help, setHelp] = useState(false);
  return (
    <div class="menu-screen">
      <div class="menu-card">
        <div class="title-small">A Grand Strategy of the Industrial Age</div>
        <h1 class="title">IRON FRONT</h1>
        <div class="title-years">1900 — 1945</div>
        <p class="menu-blurb">
          Steel, steam and nationalism. Build your economy through the Belle Époque, survive the Great War, weather the bitter peace and
          prepare for the storm of 1939.
        </p>
        <div class="menu-buttons">
          <button class="btn primary big" onClick={() => toSelect()}>
            New Campaign — 1900
          </button>
          {meta && (
            <button class="btn big" onClick={() => !continueGame() && store.toast('The save could not be loaded.', 'bad')}>
              Continue — {NATION_BY_TAG[meta.player]?.name ?? meta.player}, {fmtDate(meta.date)}
            </button>
          )}
          <button class="btn big ghost" onClick={() => setHelp(true)}>
            How to Play
          </button>
        </div>
        <div class="menu-foot">Prototype build · Scenarios for 1914 and 1936 and multiplayer are planned</div>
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
  const g = s.g!;
  const [historical, setHistorical] = useState(true);
  const tag = s.ui.pickNation ?? 'GER';
  const n = g.nations[tag];
  const def = NATION_BY_TAG[tag];
  const e = n ? computeEconomy(g, tag) : null;
  const provs = g.provinces.filter((p) => p.owner === tag).length;
  const majors = NATIONS.filter((x) => x.major);
  const diff = DIFFICULTY[tag] ?? ['Minor power', 'hard'];
  return (
    <div class="select-screen">
      <div class="select-list panel-glass">
        <div class="panel-title">Choose your nation</div>
        <div class="select-sub">The Great Powers — or click any country on the map</div>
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
      {n && (
        <div class="select-detail panel-glass">
          <div class="sd-head">
            <img class="flag big" src={flagURL(n.flag, 90, 60)} />
            <div>
              <div class="sd-name">{n.name}</div>
              <div class="sd-gov">{GOV_NAMES[n.gov]}</div>
            </div>
            <span class={`diff ${diff[1]}`}>{diff[0]}</span>
          </div>
          <p class="sd-desc">{def?.desc ?? `A ${def?.major ? 'great' : 'minor'} power at the dawn of the twentieth century. Survive, grow and choose your friends wisely.`}</p>
          <div class="sd-stats">
            <Stat label="Provinces" value={provs} />
            <Stat label="Factories" value={Math.round(e?.factories ?? 0)} />
            <Stat label="Income / month" value={(e?.income ?? 0).toFixed(1)} />
            <Stat label="Manpower" value={fmtManpower(e?.manpowerMax ?? 0)} />
            <Stat label="Divisions" value={divisionCount(g, tag)} />
            <Stat label="Battleships" value={n.navy.bb} />
          </div>
          <label class="check">
            <input type="checkbox" checked={historical} onChange={(ev) => setHistorical((ev.target as HTMLInputElement).checked)} />
            Historical AI — other nations follow the course of history unless you change it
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
          <p>Drag with the left mouse button (or WASD) to pan, scroll to zoom. Left-click a province to inspect it. Keys 1–6 switch map modes.</p>
          <h3>Armies</h3>
          <p>
            Click a unit counter to select that army (Shift-click adds more, double-click a province selects everything there). Right-click a
            province to march there — green provinces are reachable this turn, red ones can be attacked. Hover an enemy province to see the
            battle odds. Right-click a distant coast to ship troops overseas.
          </p>
          <p>Units that stay put dig in (up to three levels). Machine guns and trench warfare make entrenched troops very hard to dislodge — bring artillery, and later tanks.</p>
          <h3>Economy</h3>
          <p>
            Taxes produce <b>money</b>; factories produce <b>industry</b>. Money pays upkeep and construction, industry builds divisions,
            ships, aircraft and new factories. Surplus industry is exported for money. Manpower comes from your population and conscription law.
          </p>
          <h3>Politics & diplomacy</h3>
          <p>
            <b>Political power</b> buys new laws and diplomatic moves. Keep <b>stability</b> high, or a rival ideology may seize power. You need
            <b> war support</b> and a war goal (a claim, or a justified cause) to declare war without penalties.
          </p>
          <h3>History</h3>
          <p>
            Events follow history from the Boxer Rebellion to Pearl Harbor, but your choices can change everything. A nation capitulates when most of
            its homeland is occupied, or when its people will fight no more.
          </p>
          <p class="muted">Press Enter to end the turn. Turns last three months in peacetime and one month in wartime.</p>
        </div>
        <button class="btn primary" onClick={onClose}>
          Got it
        </button>
      </div>
    </div>
  );
}
