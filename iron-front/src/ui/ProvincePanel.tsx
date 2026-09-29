// The selection: a province's dossier (what it holds, what is built there and what can be built), and the army
// panel for the divisions selected (their designations, strength, what they are doing, and their orders).
import { store, useStore, unitDef, provName } from '../app/store';
import { act, disbandSelected, focusProvince, openBattle, selectUnits, selectedUnitObjs, setRoadBuild, setStance, syncAll, toggleRoads } from '../app/controller';
import type { LeadersView, ProvinceDetail, UnitView } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { fmtSpan, men, money, plural } from './fmt';
import { Bar, useCall } from './common';
import { natoSvg } from './nato';

const RES_NAMES: Record<string, string> = { Coal: 'Coal', Iron: 'Iron ore', Oil: 'Oil', Gold: 'Gold' };
const CONS_ICON: Record<string, string> = { Factory: 'factory', Develop: 'build', Fort: 'fort' };

export function ProvincePanel() {
  const s = useStore();
  const v = s.v!;
  const id = s.ui.selectedProv;
  const d = useCall<ProvinceDetail>(id ? 'province' : null, { id }, [id, v.day, v.me?.constructions.length]);
  if (!id || s.ui.selectedUnits.length) return null;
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
          <div class="pc-name">{def.name}</div>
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
          <img class="flag xs" src={flagURL(ctrl.flag)} alt="" /> Occupied by {ctrl.name}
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
      </div>
      <div class="pc-grid">
        <Cell icon="manpower" label="Population" value={d.pop < 0 ? '?' : men(d.pop)} />
        <Cell icon="money" label="Output / yr" value={money(d.gdp)} />
        <Cell icon="rail" label="Railway" value={bestRail ? (bestRail === 2 ? 'Double track' : 'Single track') : 'None'} tip={`${d.links.filter((l) => l.rail).length} of ${d.links.length} links have a railway`} />
        <Cell icon="road" label="Road" value={s.cat!.roadNames[bestRoad] ?? '—'} tip={`${d.links.filter((l) => l.road).length} of ${d.links.length} links have a road`} />
        <Cell icon={d.res === 'Oil' ? 'oil' : d.res === 'Coal' ? 'coal' : d.res === 'Iron' ? 'iron' : 'goods'} label="Resource" value={d.res !== 'None' ? `${RES_NAMES[d.res] ?? d.res}${d.resActive ? '' : ' (later)'}` : '—'} />
        <Cell icon="army" label="Supply" value={`${d.stackLimit} divisions`} tip="Divisions the province can feed before over-crowding attrition" />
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
                  data-tip={`${b.name}\n${ud?.desc ?? ''}\nCost ${money(b.cost)} · ${men(b.men)} men · assembles in ${fmtSpan(b.days)}${b.industrial ? ' (vehicles from the factories)' : ''}${ud ? `\nAttack ${ud.atk} · Defence ${ud.def} · ${ud.speed} km/day` : ''}${b.err ? `\n⚠ ${b.err}` : ''}`}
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

const STANCE_LABEL: Record<string, string> = { Idle: 'Resting', March: 'On the march', Entrench: 'Dug in' };

function status(u: UnitView) {
  if (u.transit) return u.transit.wait > 0 ? `Embarking (${Math.ceil(u.transit.wait)}d)` : `At sea → ${provName(u.transit.to)}`;
  if (u.battle) return 'In battle';
  if (u.path?.length) return `${u.prep > 0 ? `Forming up (${u.prep.toFixed(1)}d) → ` : u.mode === 'r' ? 'By rail → ' : 'Marching → '}${provName(u.path[u.path.length - 1])}`;
  if (u.stance === 'Entrench') return `Dug in${u.ent ? ` (level ${u.ent})` : ', digging'}`;
  return STANCE_LABEL[u.stance] ?? u.stance;
}

/** The selected divisions: tick to take one along or leave it behind; set the stance; assign a general. */
export function UnitsPanel() {
  const s = useStore();
  const v = s.v!;
  const sel = selectedUnitObjs();
  const leaders = useCall<LeadersView>(sel.length && sel[0].owner === v.player ? 'leaders' : null, {}, [sel.length > 0, v.me?.generals.length]);
  if (!sel.length) return null;
  const mine = sel.every((u) => u.owner === v.player);
  const prov = sel[0].prov;
  const allHere = v.units.filter((u) => u.prov === prov && u.owner === v.player && !u.transit && u.next <= 0);
  const chosen = new Set(s.ui.selectedUnits);
  const menTotal = sel.reduce((a, u) => a + (unitDef(u.type)?.men ?? 12000) * (u.str / 100), 0);
  const list = mine ? [...new Map([...sel, ...allHere].map((u) => [u.id, u])).values()] : sel;
  const battle = v.battlesNow?.find((b) => sel.some((u) => u.battle === b.id));
  const stances = new Set(sel.map((u) => u.stance));
  const owner = v.nations[sel[0].owner];
  const freeGenerals = leaders?.generals.filter((g) => !g.unit) ?? [];
  const commanding = sel.find((u) => u.general);
  return (
    <div class="card-panel army-card">
      <button class="cp-close" onClick={() => { store.set({ selectedUnits: [] }); syncAll(); }} aria-label="Close">
        <Icon name="close" size={15} />
      </button>
      <div class="ac-head" style={{ '--nation': owner?.color ?? '#777' } as any}>
        <img class="pc-flag" src={flagURL(owner?.flag ?? '', 66, 44)} alt="" />
        <div class="pc-titles">
          <div class="pc-name">{sel.length === 1 ? sel[0].name : plural(sel.length, 'division')}</div>
          <div class="pc-sub">{men(menTotal)} men · {sel.some((u) => u.transit) ? 'at sea' : provName(prov)}{commanding ? ` · Gen. ${commanding.general}` : ''}</div>
        </div>
      </div>
      {battle && (
        <button class="pc-battle" onClick={() => openBattle(battle)}>
          <Icon name="battle" size={16} /> Battle of {provName(battle.prov)} — day {battle.days}, odds {battle.ratio.toFixed(2)}×
        </button>
      )}
      <div class="ac-list">
        {list.map((u) => {
          const d = unitDef(u.type);
          const on = chosen.has(u.id);
          return (
            <div
              class={`ac-row ${on ? 'on' : 'off'}`}
              onClick={() => mine && selectUnits(on ? s.ui.selectedUnits.filter((x) => x !== u.id) : [...s.ui.selectedUnits, u.id])}
              data-tip={`${u.name}\n${d?.name}\nStrength ${Math.round(u.str)}% · experience ${Math.round(u.exp * 100)}%\n${status(u)}${u.oos ? '\nOUT OF SUPPLY' : ''}${u.general ? `\nCommanded by General ${u.general}` : ''}${mine ? `\nClick to ${on ? 'leave it behind' : 'take it along'}` : ''}`}
            >
              {mine && <span class={`ac-check ${on ? 'on' : ''}`}>{on && <Icon name="check" size={12} />}</span>}
              <span class="ac-nato" dangerouslySetInnerHTML={{ __html: natoSvg(u.type) }} />
              <span class="ac-name">{u.name}</span>
              <Bar value={u.str} />
              <span class={`ac-status s-${u.battle ? 'battle' : u.stance.toLowerCase()}`}>{status(u)}</span>
              {u.oos && <span class="alarm" data-tip="Out of supply">!</span>}
            </div>
          );
        })}
      </div>
      {mine && (
        <>
          <div class="ac-stances">
            <button class={`stance ${stances.size === 1 && stances.has('Idle') ? 'on' : ''}`} onClick={() => setStance('Idle')} data-tip="Rest: halt and stand easy.\nLeft in place, troops scrape out foxholes over some days.">
              <Icon name="rest" size={18} />
              <span>Rest</span>
            </button>
            <button class={`stance ${stances.size === 1 && stances.has('March') ? 'on' : ''}`} onClick={() => setStance('March')} data-tip="March order: form up in columns, ready to move off at once.\nColumns on the road are vulnerable if attacked (−20% defence).">
              <Icon name="march" size={18} />
              <span>March order</span>
            </button>
            <button class={`stance ${stances.size === 1 && stances.has('Entrench') ? 'on' : ''}`} onClick={() => setStance('Entrench')} data-tip="Dig in: trenches deepen every six days (+15% defence a level, and +10% while dug in).\nLeaving the trenches takes a day.">
              <Icon name="trench" size={18} />
              <span>Dig in</span>
            </button>
          </div>
          <div class="ac-actions">
            {allHere.length > sel.length && (
              <button class="btn small" onClick={() => selectUnits(allHere.map((u) => u.id))}>
                Select all here ({allHere.length})
              </button>
            )}
            {freeGenerals.length > 0 && !commanding && (
              <select
                class="select small"
                onChange={(e) => {
                  const gid = (e.target as HTMLSelectElement).value;
                  if (gid) act('assignGeneral', { id: gid, unit: sel[0].id }, 'The general takes command.');
                }}
              >
                <option value="">Assign a general…</option>
                {freeGenerals.map((g) => <option value={g.row.id}>{g.row.name} ({'★'.repeat(g.row.skill)})</option>)}
              </select>
            )}
            <button class="btn small ghost" onClick={() => focusProvince(prov, 12)}>
              <Icon name="locate" size={14} /> Centre
            </button>
            <button class="btn small danger" onClick={() => disbandSelected()} data-tip="Demobilise the selected divisions (saves their upkeep; the men return to the reserves)">
              Disband
            </button>
          </div>
          <div class="ac-hint">Right-click a province to march or attack · divisions keep to roads, railways and ferries</div>
        </>
      )}
    </div>
  );
}
