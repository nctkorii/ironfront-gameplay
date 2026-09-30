// The navy and the air force: the selected fleet or air wing (its ships or aircraft, condition, mission, orders),
// and the overview of all our fleets, wings, harbours and airfields.
import { store, useStore, provName } from '../app/store';
import { act, focusProvince, openMenu, selectFleet, selectWing } from '../app/controller';
import { tryCall } from '../engine';
import type { FleetView, WingView } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { Bar, Empty, PanelShell, Section } from './common';
import { craftImage } from './unitImage';
import { MISSION_NAME, shipList } from '../render/fleets';
import { MISSION_LABEL } from '../render/air';
import { portraitUrl } from './portrait';

const SHIP_KINDS = ['bb', 'cr', 'sub', 'cv'];
const SHIP_NAMES = ['Battleships', 'Cruisers', 'Submarines', 'Carriers'];

function CraftCard({ tag, kind, label, count, tip }: { tag: string; kind: string; label: string; count: number; tip: string }) {
  const url = craftImage(tag, kind);
  return (
    <div class="ucard craft" data-tip={tip}>
      <div class="uc-pic">{url && <img src={url} alt="" />}</div>
      <div class="uc-name">{label}</div>
      <div class="uc-count">×{count}</div>
    </div>
  );
}

export function FleetPanel() {
  const s = useStore();
  const v = s.v!;
  const f = v.fleets?.find((x) => x.id === s.ui.selectedFleet);
  if (!f) return null;
  const n = v.nations[f.owner];
  const mine = f.owner === v.player;
  const admiral = f.admiral ? v.leaders?.[f.admiral] : null;
  return (
    <div class="card-panel army-panel fleet-panel">
      <button class="cp-close" onClick={() => selectFleet(0)} aria-label="Close"><Icon name="close" size={15} /></button>
      <div class="ap-head" style={{ '--nation': n?.color ?? '#777' } as any}>
        <img class="pc-flag" src={flagURL(n?.flag ?? '', 66, 44)} alt="" />
        <div class="pc-titles">
          <div class="pc-name">{f.name}</div>
          <div class="pc-sub">{n?.name} · based at {provName(f.base)} · {MISSION_NAME[f.mission]}{f.returning ? ' (returning to refit)' : ''}</div>
        </div>
        <div class="ap-meters">
          <span data-tip={`Condition of the ships ${f.str}%: repaired in harbour (faster at a naval base)`}><Icon name="ship" size={14} /><Bar value={f.str} /></span>
          <span data-tip={`Readiness of the crews ${f.org}%: falls at sea, recovers in port. A fleet below 25% returns home.`}><Icon name="stability" size={14} /><Bar value={f.org} tone="var(--steel-2)" /></span>
        </div>
      </div>
      <div class="ap-body">
        <div class="ap-staff">
          <div class="ap-staff-row">
            <button
              class={`portrait lead ${admiral ? '' : 'vacant'}`}
              style={{ width: 62, height: 70 }}
              onClick={(e) => mine && pickAdmiral(f, e)}
              data-tip={`${admiral ? `Admiral ${admiral.name}\n${admiral.traitName}` : 'No admiral'}${mine ? '\nClick to appoint an admiral' : ''}`}
            >
              {admiral ? <img src={portraitUrl(admiral.id, f.owner, { year: v.date.y })} alt="" /> : <Icon name="navy" size={24} />}
            </button>
          </div>
          <div class="kv"><span>Fighting power</span><b>{f.power.toFixed(0)}</b></div>
          <div class="kv"><span>Days at sea</span><b>{f.days}</b></div>
          {f.route && <div class="kv"><span>Under way</span><b>{Math.round(f.done)} / {Math.round(f.km)} km</b></div>}
        </div>
        <div class="ap-cards">
          <div class="cards">
            {SHIP_KINDS.map((k, i) => f.ships[i] > 0 && <CraftCard tag={f.owner} kind={k} label={SHIP_NAMES[i]} count={f.ships[i]} tip={`${f.ships[i]} ${SHIP_NAMES[i].toLowerCase()}\n${s.cat?.shipDefs.find((d) => d.id === k)?.desc ?? ''}`} />)}
          </div>
          {mine && (
            <div class="ap-actions">
              <button class="btn small" onClick={() => act('fleetMission', { id: f.id, mission: 'Port', x: 0, y: 0, prov: 0 }, `The ${f.name} returns to port.`)}>Return to port</button>
              <button class="btn small" disabled={f.ships.reduce((a, b) => a + b, 0) < 2} onClick={() => split(f)}>Detach a squadron</button>
              {mergeable(f).map((o) => <button class="btn small" onClick={() => act('fleetMerge', { id: f.id, other: o.id }, `The ${o.name} joins the ${f.name}.`)}>Merge {o.name}</button>)}
              <button class="btn small ghost" onClick={() => focusProvince(f.base, 20)}><Icon name="locate" size={14} /> Home port</button>
            </div>
          )}
          {mine && <div class="ac-hint">Right-click the sea to patrol, hunt, escort or raid there · right-click an enemy coast to blockade or bombard it</div>}
        </div>
      </div>
    </div>
  );
}

/** The navy's flag officers, to put one in command of this fleet (his skill and trait add to its fighting power). */
async function pickAdmiral(f: FleetView, e: MouseEvent) {
  const res = await tryCall<{ list: { row: { id: string; name: string; skill: number; traitName: string; fx: string }; fleet: number }[] }>('admirals', {});
  if (!res.ok || !res.data) { store.toast(res.error ?? 'No admirals available.', 'bad'); return; }
  const fleets = store.v?.fleets ?? [];
  const items = res.data.list.map(({ row, fleet }) => ({
    label: `${row.id === f.admiral ? '✓ ' : ''}Adm. ${row.name} — skill ${row.skill}`,
    hint: `${row.traitName}${row.fx ? ` (${row.fx})` : ''}${fleet && fleet !== f.id ? ` · now commands the ${fleets.find((x) => x.id === fleet)?.name ?? 'another fleet'}` : ''}`,
    disabled: row.id === f.admiral ? 'Already in command' : null,
    run: () => act('fleetAdmiral', { id: f.id, leader: row.id }, `Admiral ${row.name} takes command of the ${f.name}.`),
  }));
  if (f.admiral) items.push({ label: 'Relieve the admiral', hint: 'The fleet sails without a flag officer', disabled: null, run: () => act('fleetAdmiral', { id: f.id, leader: '' }, `The ${f.name}'s admiral is relieved.`) });
  openMenu({ x: e.clientX, y: e.clientY, title: `${f.name} — appoint an admiral`, items });
}

function mergeable(f: FleetView) {
  const v = store.v!;
  return (v.fleets ?? []).filter((o) => o.id !== f.id && o.owner === f.owner && Math.hypot(o.x - f.x, o.y - f.y) < 25);
}

function split(f: FleetView) {
  // half the cruisers and submarines form a new squadron
  const ships = [0, Math.floor(f.ships[1] / 2), Math.floor(f.ships[2] / 2), 0];
  if (ships.every((x) => !x)) ships[0] = Math.floor(f.ships[0] / 2);
  act('fleetSplit', { id: f.id, ships }, 'A squadron is detached.');
}

export function WingPanel() {
  const s = useStore();
  const v = s.v!;
  const w = v.wings?.find((x) => x.id === s.ui.selectedWing);
  if (!w) return null;
  const n = v.nations[w.owner];
  const mine = w.owner === v.player;
  const base = v.wings.filter((x) => x.base === w.base && x.owner === w.owner);
  const def = s.cat?.airDefs.find((d) => d.type === w.type);
  return (
    <div class="card-panel army-panel wing-panel">
      <button class="cp-close" onClick={() => selectWing(0)} aria-label="Close"><Icon name="close" size={15} /></button>
      <div class="ap-head" style={{ '--nation': n?.color ?? '#777' } as any}>
        <img class="pc-flag" src={flagURL(n?.flag ?? '', 66, 44)} alt="" />
        <div class="pc-titles">
          <div class="pc-name">{w.name}</div>
          <div class="pc-sub">{def?.name} · {provName(w.base)} · {MISSION_LABEL[w.mission]}{w.target ? ` over ${provName(w.target)}` : ''}</div>
        </div>
        <div class="ap-meters">
          <span data-tip={`${w.planes} of ${w.max} aircraft (replacements arrive from the factories)`}><Icon name="air" size={14} /><Bar value={(w.planes / Math.max(1, w.max)) * 100} /></span>
          <span data-tip={`Readiness ${w.org}%: falls with every day of operations, recovers on the ground`}><Icon name="stability" size={14} /><Bar value={w.org} tone="var(--steel-2)" /></span>
        </div>
      </div>
      <div class="ap-body">
        <div class="ap-staff">
          <div class="kv"><span>Combat radius</span><b>{w.range} km</b></div>
          <div class="kv"><span>Sorties today</span><b>{w.sorties}</b></div>
          {mine && <div class="kv"><span>This month</span><b>{w.kills} down · {w.losses} lost</b></div>}
        </div>
        <div class="ap-cards">
          <div class="cards">
            {base.map((x) => (
              <button class={`ucard craft ${x.id === w.id ? 'on' : ''}`} onClick={() => selectWing(x.id)} data-tip={`${x.name}\n${x.planes}/${x.max} aircraft · ${MISSION_LABEL[x.mission]}`}>
                <div class="uc-pic">{craftImage(x.owner, x.type.toLowerCase()) && <img src={craftImage(x.owner, x.type.toLowerCase())!} alt="" />}</div>
                <div class="uc-name">{x.name}</div>
                <div class="uc-count">{x.planes}</div>
              </button>
            ))}
          </div>
          {mine && (
            <div class="ap-actions">
              <button class="btn small" onClick={() => act('wingMission', { id: w.id, mission: 'Idle', prov: 0, x: 0, y: 0 }, `The ${w.name} stands down.`)}>Stand down</button>
              <button class="btn small ghost" onClick={() => focusProvince(w.base, 20)}><Icon name="locate" size={14} /> Airfield</button>
            </div>
          )}
          {mine && <div class="ac-hint">Right-click a province (or the sea) for this wing's missions · reconnaissance wings survey enemy cities in full</div>}
        </div>
      </div>
    </div>
  );
}

/** All our fleets and air wings. */
export function ForcesPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const fl = (v.fleets ?? []).filter((f) => f.owner === me);
  const wings = (v.wings ?? []).filter((w) => w.owner === me);
  const tr = v.me?.navy[4] ?? 0;
  const atSea = v.units.filter((u) => u.owner === me && u.transit).length;
  return (
    <PanelShell title="Navy & Air Force" icon="navy" sub={`${fl.length} fleets · ${wings.length} air wings · ${tr - atSea}/${tr} troopships free`}>
      <Section title="Fleets">
        {!fl.length && <Empty>No fleets. Warships are built at harbours (battleships need a naval base).</Empty>}
        {fl.map((f) => (
          <button class="list-row" onClick={() => { selectFleet(f.id); const [x, y] = [f.x, f.y]; void x; void y; }}>
            <Icon name="ship" size={16} />
            <span class="lr-name">{f.name}</span>
            <span class="muted">{shipList(f)}</span>
            <span class="lr-right">{MISSION_NAME[f.mission]}{f.returning ? ' ↩' : ''}</span>
            <Bar value={f.org} tone="var(--steel-2)" />
          </button>
        ))}
      </Section>
      <Section title="Air wings">
        {!wings.length && <Empty>No air wings. Aircraft need an airfield (research Powered Flight, then build one).</Empty>}
        {wings.map((w: WingView) => (
          <button class="list-row" onClick={() => selectWing(w.id)}>
            <Icon name="air" size={16} />
            <span class="lr-name">{w.name}</span>
            <span class="muted">{w.planes}/{w.max} · {provName(w.base)}</span>
            <span class="lr-right">{MISSION_LABEL[w.mission]}{w.target ? ` · ${provName(w.target)}` : ''}</span>
            <Bar value={w.org} tone="var(--steel-2)" />
          </button>
        ))}
      </Section>
      <Section title="Harbours & airfields">
        <div class="bases">
          {v.prov.map((row, id) => row && row[0] === me && ((row[7] ?? 0) > 0 || (row[8] ?? 0) > 0) ? (
            <button class="base-chip" onClick={() => focusProvince(id, 18)} data-tip={`${provName(id)}\nHarbour ${row[7] > 0 ? row[7] : '—'} · airfield ${row[8] > 0 ? row[8] : '—'}`}>
              {provName(id)} {row[7] > 0 && <span class="hb">⚓{row[7]}</span>} {row[8] > 0 && <span class="af">✈{row[8]}</span>}
            </button>
          ) : null)}
        </div>
      </Section>
    </PanelShell>
  );
}
