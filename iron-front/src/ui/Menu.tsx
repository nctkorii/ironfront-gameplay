// The title screens: loading, the main menu (a recruiting poster), choosing a nation (its service file), and the
// field manual.
import { useState } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { continueGame, hasSave, newGame, previewNation, toMenu, toSelect } from '../app/controller';
import type { NationDetail } from '../types';
import { flagURL } from './flags';
import { fmtDay, men, money } from './fmt';
import { Icon } from './icons';
import { useCall } from './common';

function Title() {
  return (
    <div class="poster-title">
      <div class="pt-kicker">A Grand Strategy of the Twentieth Century</div>
      <h1 class="pt-name">IRON FRONT</h1>
      <div class="pt-rule"><span>1900 — and beyond</span></div>
    </div>
  );
}

export function Loading() {
  const s = useStore();
  return (
    <div class="loading">
      <Title />
      <div class="loading-stage">{s.ui.error ? <span class="alarm">{s.ui.error}</span> : <><span class="spinner" /> {s.ui.loadingStage}…</>}</div>
    </div>
  );
}

export function MainMenu() {
  const meta = hasSave();
  const [help, setHelp] = useState(false);
  return (
    <div class="menu-screen">
      <div class="poster">
        <Title />
        <p class="poster-blurb">
          January 1900. Empires span the globe, railways cross the continents, and the great powers arm for a war nobody believes will come.
          Build your industry, lay your railways, choose your ministers and your allies — and steer your nation through two world wars and whatever follows.
        </p>
        <div class="poster-buttons">
          <button class="btn primary big" onClick={() => toSelect()}>
            <Icon name="flag" /> New Campaign — 1900
          </button>
          {meta && (
            <button class="btn big" onClick={async () => { if (!(await continueGame())) store.toast('The saved game could not be read.', 'bad'); }}>
              <Icon name="save" /> Continue — {meta.name}, {fmtDay(meta.date)}
            </button>
          )}
          <button class="btn big ghost" onClick={() => setHelp(true)}>
            <Icon name="help" /> Field Manual
          </button>
        </div>
        <div class="poster-foot">The rules engine runs in WebAssembly, in its own thread</div>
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
  const d = useCall<NationDetail>(n ? 'nation' : null, { tag }, [tag]);
  const diff = DIFFICULTY[tag] ?? ['Minor power', 'hard'];
  return (
    <div class="select-screen">
      <div class="select-list">
        <div class="sl-title">Choose your nation</div>
        <div class="sl-sub">The great powers — or click any country on the map</div>
        {majors.map((m) => (
          <button class={`nation-row ${m.tag === tag ? 'on' : ''}`} onClick={() => previewNation(m.tag)}>
            <img class="flag" src={flagURL(m.flag)} alt="" />
            <span class="nr-name">{m.name}</span>
            <span class={`diff ${DIFFICULTY[m.tag]?.[1]}`}>{DIFFICULTY[m.tag]?.[0]}</span>
          </button>
        ))}
        <button class="btn ghost" onClick={() => toMenu()}>
          ← Back
        </button>
      </div>
      {n && (
        <div class="select-detail document">
          <div class="sd-stamp">{diff[0]}</div>
          <div class="sd-head">
            <img class="flag big" src={flagURL(n.flag, 90, 60)} alt="" />
            <div>
              <div class="sd-name">{n.name}</div>
              <div class="sd-gov">{s.cat!.govNames[n.gov]}</div>
            </div>
          </div>
          <p class="sd-desc">{d?.desc || `A ${n.major ? 'great' : 'minor'} power at the dawn of the twentieth century. Survive, grow and choose your friends wisely.`}</p>
          {d && (
            <div class="sd-stats">
              <SdStat label="Provinces" value={d.provinces} />
              <SdStat label="Factories" value={d.factories} />
              <SdStat label="GDP / year" value={money(d.gdp)} />
              <SdStat label="Revenue / month" value={money(d.revenue)} />
              <SdStat label="Divisions" value={d.divisions} />
              <SdStat label="Men under arms" value={men(d.men)} />
            </div>
          )}
          <label class="check">
            <input type="checkbox" checked={historical} onChange={(ev) => setHistorical((ev.target as HTMLInputElement).checked)} />
            <span>Historical AI — other nations tend to follow the course of history (a sandbox either way: nothing happens without cause)</span>
          </label>
          <button class="btn primary big wide" disabled={s.ui.processing} onClick={() => newGame(tag, historical)}>
            <Icon name="flag" /> {s.ui.processing ? 'Mobilising…' : `Lead ${n.name}`}
          </button>
        </div>
      )}
    </div>
  );
}

function SdStat({ label, value }: { label: string; value: string | number }) {
  return (
    <div class="sd-stat">
      <div class="sd-v">{value}</div>
      <div class="sd-l">{label}</div>
    </div>
  );
}

export function HelpModal({ onClose }: { onClose: () => void }) {
  return (
    <div class="modal-back" onClick={onClose}>
      <div class="modal document help-modal" onClick={(e) => e.stopPropagation()}>
        <div class="doc-head">Field Manual</div>
        <div class="help-body">
          <h3><Icon name="play" size={16} /> Time</h3>
          <p>
            The world moves a day at a time. Press <b>Space</b> or the play button to let the days run and choose one of five speeds (<b>+</b>/<b>−</b>);
            pause at any moment to give orders, or press <b>Enter</b> (the arrow beside the globe) to pass a whole month. The clock stops by itself when a decision awaits you. The economy, politics and diplomacy settle on the
            first of each month; armies march, fight and assemble day by day. The game goes on after 1945.
          </p>
          <h3><Icon name="globe" size={16} /> The map</h3>
          <p>Drag the map (or use WASD, or push the cursor to the screen edge) to pan; scroll to zoom — the camera tilts down to the land as it comes close, and the world wraps around. Keys 1–6 switch map modes; O opens the roads and railways, H returns to the capital.</p>
          <h3><Icon name="politics" size={16} /> The command bar</h3>
          <p>
            The flag (or <b>Tab</b>) opens the nation's full report. The six round seals beneath it are the departments: Council <b>C</b>, Research <b>R</b>,
            Laws <b>L</b>, Intelligence <b>I</b>, Treasury &amp; Governance <b>T</b> and Diplomacy <b>P</b> (or F1–F6). Around the globe: Factions <b>F</b>,
            land <b>G</b>, sea <b>N</b> and air <b>V</b> forces, Wars <b>X</b> and map Modes <b>M</b>. Dispatches wait as seals on the left: left-click to read
            one, right-click to put it away.
          </p>
          <h3><Icon name="army" size={16} /> Armies</h3>
          <p>
            Click a counter or the soldiers themselves to select a formation; <b>ctrl-click</b> adds or removes one, <b>shift-drag</b> draws a box
            round several. With troops selected the cursor tells you what a <b>right-click</b> will do — march, attack, enter or storm a town, embark,
            land — and a card shows the route, the days and anything to know, or why it cannot be done. Orders stand until done: an offensive fights
            on through the enemy's provinces, a march goes on day after day. <b>Shift+right-click</b> adds a waypoint; <b>Z</b> stops at once.
            Right-click another of our formations to follow it, support it, merge with it or exchange divisions. Nothing merges unless you ask.
          </p>
          <p>
            Postures change how a force moves and fights: <b>forced march</b> (faster, tiring), <b>entrench</b> (digs in), <b>encamp</b> (rest and refit),
            <b>reconnaissance</b> (sees two provinces out), <b>reserve</b> (moves up to battles nearby) and <b>strategic redeployment</b> (fast by rail
            through friendly land, unready on arrival). Enemy troops watch the provinces around them: you cannot slip past them, and moving among
            them is slow.
          </p>
          <h3><Icon name="battle" size={16} /> Battles</h3>
          <p>
            Reaching a defended province starts a battle fought day by day. Throw in more divisions, pull some out, or call off the attack whenever you
            like; the bar shows how far the attack has broken in. Hover over an enemy province with divisions selected to see the odds.
          </p>
          <h3><Icon name="rail" size={16} /> Roads & railways</h3>
          <p>
            Open Roads (O) to see the network in colour. To build, pick a type, then either click two towns (the engineers survey the way) or draw the line
            yourself — with curves on, each stretch bends on smoothly from the last towards the mouse.
          </p>
          <h3><Icon name="money" size={16} /> Economy & trade</h3>
          <p>
            All money is in real dollars of the day. Prices rise with the years and with war; print money and inflation follows. Oil fuels tanks, ships and
            aircraft; coal and iron feed industry. Sign contracts in the Trade department to buy what you lack or sell what you have to spare. Each
            province can hold only so many factory levels — raise its development to lift the ceiling.
          </p>
          <h3><Icon name="cabinet" size={16} /> Government</h3>
          <p>Appoint ministers and hire generals with political power. In democracies the voters choose the government at elections held on the nation's own calendar.</p>
          <h3><Icon name="construct" size={16} /> Build mode</h3>
          <p>
            Press <b>B</b> (or the hammer seal) to put the interface away and build. Click one of your provinces, choose a building from the tray, and place
            it anywhere inside that province — not on water or mountains. <b>R</b> turns it, right-click puts it down; right-click a standing building to
            pull it down. Town works (districts, harbours) are raised by clicking the town, which grows as they are finished.
          </p>
          <h3><Icon name="locate" size={16} /> Intelligence</h3>
          <p>You see foreign troops only on your own soil and, at war, where they face your armies. Allies may agree to share their troop positions (Diplomacy).</p>
        </div>
        <button class="btn primary" onClick={onClose}>
          Understood
        </button>
      </div>
    </div>
  );
}
