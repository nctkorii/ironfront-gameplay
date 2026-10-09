// The selection: a province's dossier (what it holds, what is built there and what can be built), and the army
// panel for the divisions selected (their designations, strength, what they are doing, and their orders).
import { store, useStore, unitDef, provName } from '../app/store';
import { act, openBattle, selectUnits, setRoadBuild, toggleRoads } from '../app/controller';
import type { ProvinceDetail } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { fmtSpan, men, money, plural } from './fmt';
import { Bar, useCall } from './common';
import { natoSvg } from './nato';

const RES_NAMES: Record<string, string> = { Coal: 'Coal', Iron: 'Iron ore', Oil: 'Oil', Gold: 'Gold' };
const CONS_ICON: Record<string, string> = { Factory: 'factory', Develop: 'build', Fort: 'fort', Port: 'ship', Airfield: 'air' };
const INTEL_WORD = ['Unknown', 'Outdated', 'Estimated', 'Confirmed'];
const SOURCE: Record<string, string> = { own: 'our own territory', occupation: 'our occupation', contact: 'the front line', ally: 'an ally', recon: 'aerial reconnaissance', naval: 'naval patrols', spy: 'our agents', 'spy?': 'our agents (doubtful)', radar: 'radar' };

export function ProvincePanel() {
  const s = useStore();
  const v = s.v!;
  const id = s.ui.selectedProv;
  const d = useCall<ProvinceDetail>(id ? 'province' : null, { id }, [id, v.day, v.me?.constructions.length]);
  const city = s.ui.selectedCity === id;
  if (!id || (s.ui.selectedUnits.length && !city)) return null;
  if (!d || d.id !== id) return <div class="card-panel prov-card loading-card">Reading the file…</div>;
  const def = s.cat!.provinces[id]!;
  const owner = v.nations[d.owner];
  const ctrl = v.nations[d.controller];
  const mine = d.owner === v.player && d.controller === v.player;
  const land = v.me?.build.filter((b) => b.kind === 'land') ?? [];
  const bestRoad = Math.max(0, ...d.links.map((l) => l.road));
  const bestRail = Math.max(0, ...d.links.map((l) => l.rail));
  const factoryName = s.cat!.factoryLevels[Math.min(s.cat!.factoryLevels.length - 1, d.factories)] ?? '';
  return (
    <div class="card-panel prov-card">
      <button class="cp-close" onClick={() => store.set({ selectedProv: 0 })} aria-label="Close">
        <Icon name="close" size={15} />
      </button>
      <div class="pc-head" style={{ '--nation': owner?.color ?? '#777' } as any}>
        {owner && <img class="pc-flag" src={flagURL(owner.flag, 66, 44)} alt="" />}
        <div class="pc-titles">
          <div class="pc-name">{city ? `${d.cityVis >= 1 ? '' : '? '}${def.name}` : def.name}{city && <span class="pc-kind">{d.port >= 2 ? ' · naval base' : d.urban ? ' · city' : ' · town'}</span>}</div>
          <div class="pc-sub">
            {owner && (
              <button class="linkish" onClick={() => store.set({ panel: 'diplomacy', diploTarget: d.owner })}>
                {owner.name}
              </button>
            )}
            <span> · {s.cat!.terrain[def.terrain] ?? def.terrain}</span>
            {d.vp > 0 && <span> · {d.vp} VP</span>}
          </div>
        </div>
      </div>
      {d.controller !== d.owner && ctrl && (
        <div class="pc-occupied">
          <img class="flag xs" src={flagURL(ctrl.flag)} alt="" /> Occupied by {ctrl.name} — still {owner?.name}'s by law
          {d.occPolicy && <span class="muted"> · {s.cat!.occPolicies[d.occPolicy]?.name}</span>}
          {d.occPolicy && (
            <div class="pc-occ-bars" data-tipx={JSON.stringify({ t: 'Occupation', r: [['Resistance', `${d.resistance}%`, d.resistance > 60 ? 'bad' : ''], ['Compliance', `${d.compliance}%`, 'good'], ['Output taken by the occupier', `${d.extract}%`]], n: 'Resistance sabotages railways and ambushes garrisons; at the end it rises in revolt. Garrisons and a milder policy keep it down.' })}>
              <span class="muted small">resistance</span><Bar value={d.resistance} tone="var(--alarm)" />
              <span class="muted small">compliance</span><Bar value={d.compliance} tone="var(--ok)" />
            </div>
          )}
        </div>
      )}
      {d.dmz && <div class="note">Demilitarised zone: its owner may keep no troops or forts here.</div>}
      {v.player && d.owner !== v.player && (
        <div class={`pc-intel lv${['Unknown', 'Outdated', 'Estimated', 'Confirmed'].indexOf(d.intel)}`} data-tip={`What we know of this province\n${d.intel}${d.seen >= 0 ? ` — last observed ${d.seen} day${d.seen === 1 ? '' : 's'} ago by ${SOURCE[d.source ?? ''] ?? d.source}` : ''}${d.surveyed >= 0 ? `\nCity surveyed from the air ${d.surveyed} days ago` : '\nIts industry, defences and bases: only reconnaissance aircraft (or agents) can survey them in full'}`}>
          <Icon name="locate" size={13} /> Intelligence: {INTEL_WORD[['Unknown', 'Outdated', 'Estimated', 'Confirmed'].indexOf(d.intel)] ?? d.intel}{d.seen > 0 ? ` (${d.seen}d old)` : ''}{d.cityVis < 3 ? ' · city details incomplete' : ''}
        </div>
      )}
      {d.battle && (
        <button class="pc-battle" onClick={() => openBattle(d.battle!)}>
          <Icon name="battle" size={16} /> Battle raging — day {d.battle.days}, {Math.round(d.battle.progress)}% broken in
        </button>
      )}
      <div class="pc-infra">
        <Infra icon="factory" label="Industry" level={d.factories} max={d.maxFactories} name={d.factories ? factoryName : 'No industry'} tip={`Factory level ${d.factories} of ${d.maxFactories} this province can hold\n${factoryName}\nEach level adds output and military production capacity; the ceiling rises with development and population`} />
        <Infra icon="fort" label="Fortifications" level={d.fort} max={3} name={d.fort ? `Level ${d.fort}` : 'None'} tip="+15% defence per level; entrenched defenders gain more" />
        <Infra icon="build" label="Development" level={d.dev} max={10} name={`${d.dev} / 10`} tip="Output per head, taxes and research" />
        {d.coastal && <Infra icon="ship" label="Harbour" level={Math.max(0, d.port)} max={3} name={d.port < 0 ? 'Unknown' : d.port >= 3 ? 'Major naval base' : d.port === 2 ? 'Naval base' : d.port === 1 ? 'Port' : 'Open beach'} tip={'Harbours: embark and land troops quickly, land supply from the sea, build and base warships\n(level 2 builds battleships, level 3 carriers).\nOnly on the coast.'} />}
        <Infra icon="air" label="Airfield" level={Math.max(0, d.airfield)} max={3} name={d.airfield < 0 ? 'Unknown' : d.airfield ? `Level ${d.airfield} (${d.airfield * 3} wings)` : 'None'} tip="Air wings are built and based on airfields (three wings per level)" />
      </div>
      <div class="pc-grid">
        <Cell icon="manpower" label="Population" value={d.pop < 0 ? '?' : men(d.pop)} />
        <Cell icon="money" label="Output / yr" value={money(d.gdp)} />
        <Cell icon="rail" label="Railway" value={!bestRail ? 'None' : d.railDays > 0 ? `Out of use: ${d.railDays} d` : bestRail === 2 ? 'Double track' : 'Single track'}
          tip={`${d.links.filter((l) => l.rail).length} of ${d.links.length} links have a railway` + (d.railDays > 0 ? `\nThe lines here changed hands: no trains for ${d.railDays} more day${d.railDays === 1 ? '' : 's'} (repaired in five days when the land is the holder's own, converted in ten days after foreign conquest). Troops march and supply goes by road meanwhile.` : '')} />
        <Cell icon="road" label="Road" value={s.cat!.roadNames[bestRoad] ?? '—'} tip={`${d.links.filter((l) => l.road).length} of ${d.links.length} links have a road`} />
        <Cell icon={d.res === 'Oil' ? 'oil' : d.res === 'Coal' ? 'coal' : d.res === 'Iron' ? 'iron' : 'goods'} label="Resource" value={d.res !== 'None' ? `${RES_NAMES[d.res] ?? d.res}${d.resActive ? '' : ' (later)'}` : '—'} />
        <Cell icon="army" label="Room for" value={`${d.stackLimit} divisions`} tip="Divisions the province can feed before over-crowding attrition" />
        {d.supply >= 0 && <Cell icon="goods" label="Our supply" value={`${Math.round(d.supply * 100)}%`} tip={'How much of their needs our supply system delivers here: from the capital, railway junctions and ports, along friendly roads and railways.\nThe longer the haul and the busier the line, the less arrives. Below 30% troops are out of supply.'} />}
        <Cell icon="globe" label="Weather" value={d.weather} tip={'Today\'s weather: rain, snow and mud slow marches and blunt attacks; storms and fog ground aircraft.'} />
        {d.urban && <Cell icon="fort" label="City fighting" value="+25% defence" tip="A great city: street fighting favours the defender and swallows armour (−30% for tanks and lorried troops)" />}
        {d.rivers.length > 0 && <Cell icon="road" label="Rivers" value={`${d.rivers.length} crossings`} tip={`Major rivers lie between here and ${d.rivers.map((r) => provName(r)).join(', ')}: attacks across them −25% (−12% with assault engineers), crossings slower off the bridges.`} />}
      </div>
      {d.devastation > 0.02 && <div class="note alarm">Devastated: {Math.round(d.devastation * 100)}% of the local economy wrecked</div>}
      {(d.cores.length > 0 || d.claims.length > 0) && (
        <div class="pc-cores">
          {d.cores.map((t) => v.nations[t] && <img class="flag xs" src={flagURL(v.nations[t].flag)} data-tip={`Core of ${v.nations[t].name}`} alt="" />)}
          {d.claims.map((t) => v.nations[t] && <img class="flag xs claim" src={flagURL(v.nations[t].flag)} data-tip={`Claimed by ${v.nations[t].name}`} alt="" />)}
        </div>
      )}
      {mine && (
        <>
          <div class="pc-section">Build</div>
          <div class="pc-actions">
            {d.construct.map((c) => (
              <button
                class="act"
                disabled={!!c.err}
                onClick={() => act('construct', { prov: id, kind: c.kind }, `${c.name} under way in ${def.name}.`)}
                data-tip={`${c.name}\n${c.desc}\nCost ${money(c.cost)} · ${plural(c.months, 'month')}${c.err ? `\n⚠ ${c.err}` : ''}`}
              >
                <Icon name={CONS_ICON[c.kind] ?? 'build'} size={18} />
                <span class="act-name">{c.name}</span>
                <span class="act-cost">{c.err ? '—' : money(c.cost)}</span>
              </button>
            ))}
            <button class="act" onClick={() => { toggleRoads(true); setRoadBuild({ kind: 'rail', level: 1 }); store.set({ roads: { ...store.ui.roads, from: id } }); }} data-tip="Lay a railway or build a road from here">
              <Icon name="rail" size={18} />
              <span class="act-name">Railway / road</span>
              <span class="act-cost">plan…</span>
            </button>
          </div>
          {d.building.map((c) => (
            <div class="pc-progress">
              <Icon name={CONS_ICON[c.kind] ?? 'build'} size={14} />
              <span>{d.construct.find((x) => x.kind === c.kind)?.name ?? c.kind}</span>
              <Bar value={1 - c.months / c.total} max={1} tone="var(--brass)" />
              <span class="muted">{Math.ceil(c.months)} mo</span>
            </div>
          ))}
          <div class="pc-section">Raise divisions here</div>
          <div class="pc-actions units">
            {land.map((b) => {
              const ud = unitDef(b.id);
              return (
                <button
                  class="act unit"
                  disabled={!!b.err}
                  onClick={() => act('build', { kind: b.id, prov: id }, `${b.name}: assembling from the reserves (${fmtSpan(b.days)}).`)}
                  data-tip={`${b.name}\n${ud?.desc ?? ''}\nCost ${money(b.cost)} · ${men(b.men)} men · assembles in ${fmtSpan(b.days)}${b.industrial ? ' (vehicles from the factories)' : ''}${ud ? `\nSoft attack ${ud.soft ?? ud.atk} · hard attack ${ud.hard ?? 0} · defense ${ud.defense ?? ud.def} · breakthrough ${ud.breakthrough ?? 0}\nOrganisation ${ud.org ?? 0} · HP ${ud.hp ?? 0} · armour ${ud.armor ?? 0} · piercing ${ud.piercing ?? 0} · width ${ud.width ?? 0} · ${ud.speed} km/day` : ''}${b.err ? `\n⚠ ${b.err}` : ''}`}
                >
                  <span class="act-nato" dangerouslySetInnerHTML={{ __html: natoSvg(b.id) }} />
                  <span class="act-name">{b.name}</span>
                  <span class="act-cost">{fmtSpan(b.days)}</span>
                </button>
              );
            })}
          </div>
        </>
      )}
      {city && d.garrison > 0 && (
        <>
          <div class="pc-section">Garrison ({d.garrison} division{d.garrison === 1 ? '' : 's'})</div>
          <div class="pc-actions">
            <button class="act" onClick={() => { const ids = v.units.filter((u) => u.prov === id && u.city && u.owner === v.player).map((u) => u.id); selectUnits(ids); }}>
              <Icon name="army" size={18} /><span class="act-name">Select the garrison</span>
            </button>
          </div>
        </>
      )}
      {d.forces.length > 0 && (
        <>
          <div class="pc-section">Forces present</div>
          {d.forces.map((f) => (
            <button class="pc-force" disabled={f.owner !== v.player} onClick={() => selectUnits(f.units)}>
              <img class="flag xs" src={flagURL(v.nations[f.owner]?.flag ?? '')} alt="" /> {v.nations[f.owner]?.name}: {plural(f.count, 'division')}
              {f.owner === v.player && <span class="muted"> — select</span>}
            </button>
          ))}
        </>
      )}
    </div>
  );
}

function Infra({ icon, label, level, max, name, tip }: { icon: string; label: string; level: number; max: number; name: string; tip: string }) {
  return (
    <div class="infra" data-tip={tip}>
      <div class="infra-top">
        <Icon name={icon} size={16} />
        <span class="infra-l">{label}</span>
        <span class="infra-v">Lv {level}<small>/{max}</small></span>
      </div>
      <div class="infra-pips">
        {Array.from({ length: max }, (_, i) => <i class={i < level ? 'on' : ''} />)}
      </div>
      <div class="infra-name">{name}</div>
    </div>
  );
}

function Cell({ icon, label, value, tip }: { icon: string; label: string; value: string; tip?: string }) {
  return (
    <div class="cell" data-tip={tip}>
      <Icon name={icon} size={14} />
      <div>
        <div class="cell-l">{label}</div>
        <div class="cell-v">{value}</div>
      </div>
    </div>
  );
}
