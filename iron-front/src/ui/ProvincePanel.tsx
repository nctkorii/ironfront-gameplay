import { useMemo } from 'preact/hooks';
import { store, useStore, unitDef, provName } from '../app/store';
import { act, disbandSelected, focusProvince, selectUnits, selectedUnitObjs, syncAll, toggleRoads, setRoadBuild } from '../app/controller';
import { call } from '../engine';
import type { ProvinceDetail } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { men, money, plural } from './fmt';
import { TYPE_CODE } from '../render/units';

const RES_NAMES: Record<string, string> = { Coal: 'Coal', Iron: 'Iron ore', Oil: 'Oil', Gold: 'Gold' };
const CONS_ICON: Record<string, string> = { Factory: 'industry', Develop: 'build', Fort: 'fort' };

export function ProvincePanel() {
  const s = useStore();
  const v = s.v!;
  const id = s.ui.selectedProv;
  const d = useMemo(() => (id ? call<ProvinceDetail>('province', { id }) : null), [id, v]);
  if (!id || !d || s.ui.selectedUnits.length) return null;
  const def = s.cat!.provinces[id]!;
  const owner = v.nations[d.owner];
  const ctrl = v.nations[d.controller];
  const mine = d.owner === v.player && d.controller === v.player;
  const land = v.me?.build.filter((b) => b.kind === 'land') ?? [];
  const roads = d.links.filter((l) => l.road || l.rail);
  const bestRoad = Math.max(0, ...d.links.map((l) => l.road));
  const bestRail = Math.max(0, ...d.links.map((l) => l.rail));
  return (
    <div class="prov-panel panel-glass">
      <button class="close" onClick={() => store.set({ selectedProv: 0 })}>
        <Icon name="close" size={16} />
      </button>
      <div class="pp-head">
        <div class="pp-name">{def.name}</div>
        {owner && (
          <button class="pp-owner" onClick={() => store.set({ panel: 'diplomacy', diploTarget: d.owner })} data-tip="Open diplomacy">
            <img class="flag sm" src={flagURL(owner.flag)} /> {owner.name}
          </button>
        )}
        {d.controller !== d.owner && ctrl && (
          <div class="pp-occupied">
            <img class="flag sm" src={flagURL(ctrl.flag)} /> Occupied by {ctrl.name}
          </div>
        )}
      </div>
      <div class="pp-grid">
        <Cell label="Terrain" value={s.cat!.terrain[def.terrain] ?? def.terrain} tip={`Defence ×${s.cat!.terrainDef[def.terrain] ?? 1}`} />
        <Cell label="Population" value={d.pop < 0 ? '?' : men(d.pop)} />
        <Cell label="Development" value={`${d.dev} / 10`} tip="Raises output, taxes and research" />
        <Cell label="Factories" value={String(d.factories)} tip="Industry: output, and how fast the armed forces can be equipped" />
        <Cell label="Railways" value={bestRail ? (bestRail === 2 ? 'Double track' : 'Single track') : 'None'} tip={`${roads.filter((l) => l.rail).length} of ${d.links.length} links have a railway`} />
        <Cell label="Roads" value={s.cat!.roadNames[bestRoad] ?? '—'} tip={`${roads.length} of ${d.links.length} links have a road`} />
        <Cell label="Fort" value={d.fort ? `Level ${d.fort}` : 'None'} tip="+25% defence per level" />
        <Cell label="Output" value={money(d.gdp)} tip="Yearly output in current dollars" />
        <Cell label="Resource" value={d.res !== 'None' ? `${RES_NAMES[d.res] ?? d.res}${d.resActive ? '' : ' (later)'}` : '—'} />
        <Cell label="Victory pts" value={String(d.vp)} />
      </div>
      {d.devastation > 0.02 && <div class="small bad">Devastated: {Math.round(d.devastation * 100)}% of the local economy wrecked</div>}
      {(d.cores.length > 0 || d.claims.length > 0) && (
        <div class="pp-cores">
          {d.cores.map((t) => v.nations[t] && <img class="flag xs" src={flagURL(v.nations[t].flag)} data-tip={`Core of ${v.nations[t].name}`} />)}
          {d.claims.map((t) => v.nations[t] && <img class="flag xs claim" src={flagURL(v.nations[t].flag)} data-tip={`Claimed by ${v.nations[t].name}`} />)}
        </div>
      )}
      {mine && (
        <>
          <div class="pp-section">Construction</div>
          <div class="pp-actions">
            {d.construct.map((c) => (
              <button
                class="act"
                disabled={!!c.err}
                onClick={() => act('construct', { prov: id, kind: c.kind }, `${c.name} under way in ${def.name}.`)}
                data-tip={`${c.name}\n${c.desc}\nCost ${money(c.cost)} · ${plural(c.months, 'month')}${c.err ? `\n⚠ ${c.err}` : ''}`}
              >
                <Icon name={CONS_ICON[c.kind] ?? 'build'} size={16} />
                <span>{c.name}</span>
              </button>
            ))}
            <button class="act" onClick={() => { toggleRoads(true); setRoadBuild({ kind: 'rail', level: 1 }); store.set({ roads: { ...store.ui.roads, from: id } }); }} data-tip="Lay a railway or build a road from here">
              <Icon name="rail" size={16} />
              <span>Railway / road…</span>
            </button>
          </div>
          {d.building.map((c) => (
            <div class="pp-progress">
              {d.construct.find((x) => x.kind === c.kind)?.name ?? c.kind}
              <span class="bar"><i style={{ width: `${(1 - c.months / c.total) * 100}%` }} /></span>
              <span class="muted">{Math.ceil(c.months)} mo</span>
            </div>
          ))}
          <div class="pp-section">Raise divisions here</div>
          <div class="pp-actions">
            {land.map((b) => {
              const ud = unitDef(b.id);
              return (
                <button
                  class="act"
                  disabled={!!b.err}
                  onClick={() => act('build', { kind: b.id, prov: id }, `${b.name} being raised (${plural(b.months, 'month')}).`)}
                  data-tip={`${b.name}\n${ud?.desc ?? ''}\nCost ${money(b.cost)} · ${men(b.men)} men · ${plural(b.months, 'month')}${ud ? `\nAttack ${ud.atk} · Defence ${ud.def} · ${ud.speed} km/day` : ''}${b.err ? `\n⚠ ${b.err}` : ''}`}
                >
                  <span class="unit-chip">{TYPE_CODE[b.id] ?? ud?.short ?? 'INF'}</span>
                  <span>{b.name}</span>
                </button>
              );
            })}
          </div>
        </>
      )}
      {d.forces.length > 0 && (
        <>
          <div class="pp-section">Forces present <span class="muted">· supply for {d.stackLimit} divisions</span></div>
          {d.forces.map((f) => (
            <button class="pp-force" disabled={f.owner !== v.player} onClick={() => selectUnits(f.units)}>
              <img class="flag xs" src={flagURL(v.nations[f.owner]?.flag ?? '')} /> {v.nations[f.owner]?.name}: {plural(f.count, 'division')}
              {f.owner === v.player && <span class="muted"> — select</span>}
            </button>
          ))}
        </>
      )}
      <button class="link" onClick={() => focusProvince(id)}>
        Centre view
      </button>
    </div>
  );
}

function Cell({ label, value, tip }: { label: string; value: string; tip?: string }) {
  return (
    <div class="cell" data-tip={tip}>
      <div class="cell-l">{label}</div>
      <div class="cell-v">{value}</div>
    </div>
  );
}

/** The selected army: every division listed, with a tick to take it along or leave it behind. */
export function UnitsPanel() {
  const s = useStore();
  const v = s.v!;
  const sel = selectedUnitObjs();
  if (!sel.length) return null;
  const mine = sel.every((u) => u.owner === v.player);
  const prov = sel[0].prov;
  const allHere = v.units.filter((u) => u.prov === prov && u.owner === v.player && !u.transit);
  const chosen = new Set(s.ui.selectedUnits);
  const menTotal = sel.reduce((a, u) => a + (unitDef(u.type)?.men ?? 12000) * (u.str / 100), 0);
  const list = mine ? allHere.length ? allHere : sel : sel;
  return (
    <div class="units-panel panel-glass">
      <button class="close" onClick={() => { store.set({ selectedUnits: [] }); syncAll(); }}>
        <Icon name="close" size={16} />
      </button>
      <div class="up-head">
        <div class="up-title">
          {plural(sel.length, 'division')} {sel.some((u) => u.transit) ? 'at sea' : `in ${provName(prov)}`}
        </div>
        <div class="up-sub">{Math.round(menTotal).toLocaleString('en')} men · right-click a province to march</div>
      </div>
      <div class="up-list">
        {list.map((u) => {
          const d = unitDef(u.type);
          const dest = u.path.length ? provName(u.path[u.path.length - 1]) : null;
          const on = chosen.has(u.id);
          return (
            <div
              class={`up-row ${u.days <= 0.5 ? 'spent' : ''} ${on ? 'on' : 'off'}`}
              onClick={() => mine && selectUnits(on ? s.ui.selectedUnits.filter((x) => x !== u.id) : [...s.ui.selectedUnits, u.id])}
              data-tip={`${d?.name}\nStrength ${Math.round(u.str)}%\nExperience ${Math.round(u.exp * 100)}%\nDays of movement left: ${u.days.toFixed(0)}\nEntrenchment ${u.ent}${u.oos ? '\nOUT OF SUPPLY' : ''}${dest ? `\nMarching to ${dest}` : ''}\nClick to ${on ? 'leave it behind' : 'take it along'}`}
            >
              {mine && <span class={`up-check ${on ? 'on' : ''}`}>{on ? '✓' : ''}</span>}
              <span class="unit-chip">{TYPE_CODE[u.type] ?? 'INF'}</span>
              <span class="up-name">{d?.name}</span>
              <span class="bar small"><i style={{ width: `${u.str}%`, background: u.str > 66 ? '#8fcf6b' : u.str > 33 ? '#e6c14a' : '#e0553b' }} /></span>
              <span class="up-moves">{dest ? `→ ${dest}` : `${u.days.toFixed(0)}d`}</span>
              {u.oos && <span class="bad">!</span>}
            </div>
          );
        })}
      </div>
      {mine && (
        <div class="up-actions">
          {allHere.length > sel.length && (
            <button class="btn small" onClick={() => selectUnits(allHere.map((u) => u.id))}>
              Select all ({allHere.length})
            </button>
          )}
          <button class="btn small ghost" onClick={() => focusProvince(prov)}>
            Centre
          </button>
          <button class="btn small danger" onClick={() => disbandSelected()} data-tip="Demobilise the selected divisions (saves their upkeep)">
            Disband
          </button>
        </div>
      )}
      {mine && <div class="up-hint">Green: reachable this turn · red: attack · troops keep to roads and railways in peacetime</div>}
    </div>
  );
}
