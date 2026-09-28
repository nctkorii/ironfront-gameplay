import { store, useStore } from '../app/store';
import { disbandSelected, focusProvince, selectUnits, selectedUnitObjs, syncAll } from '../app/controller';
import { CONSTRUCTION, canConstruct, constructionCost, queueConstruction, canBuild, queueBuild, resourceActive } from '../game/economy';
import type { ConstructionKind, UnitType } from '../game/types';
import { LAND_UNITS, TERRAIN_DEF } from '../data/units';
import { TERRAIN_NAMES } from '../data/provinces';
import { unitsIn } from '../game/query';
import { maxEntrench } from '../game/military';
import { flagURL } from './flags';
import { Icon } from './icons';
import { fmtManpower } from '../game/util';

const RES_NAMES: Record<string, string> = { coal: 'Coal', iron: 'Iron ore', oil: 'Oil', gold: 'Gold' };
const CONS_ICON: Record<ConstructionKind, string> = { factory: 'industry', infra: 'rail', fort: 'fort', develop: 'build' };

export function ProvincePanel() {
  const s = useStore();
  const g = s.g!;
  const id = s.ui.selectedProv;
  if (!id || s.ui.selectedUnits.length) return null;
  const p = g.provinces[id];
  const owner = g.nations[p.owner];
  const ctrl = g.nations[p.controller];
  const mine = p.owner === g.player && p.controller === g.player;
  const here = unitsIn(g, id);
  const byOwner = new Map<string, number[]>();
  for (const u of here) {
    const l = byOwner.get(u.owner) ?? [];
    l.push(u.id);
    byOwner.set(u.owner, l);
  }
  const building = g.nations[g.player].construction.filter((c) => c.prov === id);
  return (
    <div class="prov-panel panel-glass">
      <button class="close" onClick={() => store.set({ selectedProv: 0 })}>
        <Icon name="close" size={16} />
      </button>
      <div class="pp-head">
        <div class="pp-name">{p.name}</div>
        {owner && (
          <button class="pp-owner" onClick={() => store.set({ panel: 'diplomacy', diploTarget: p.owner })} data-tip="Open diplomacy">
            <img class="flag sm" src={flagURL(owner.flag)} /> {owner.name}
            {p.colony && <span class="tag">colony</span>}
          </button>
        )}
        {p.controller !== p.owner && ctrl && (
          <div class="pp-occupied">
            <img class="flag sm" src={flagURL(ctrl.flag)} /> Occupied by {ctrl.name}
          </div>
        )}
      </div>
      <div class="pp-grid">
        <Cell label="Terrain" value={TERRAIN_NAMES[p.terrain]} tip={`Defence ×${TERRAIN_DEF[p.terrain]}`} />
        <Cell label="Population" value={`${p.pop >= 1 ? p.pop.toFixed(1) + 'M' : Math.round(p.pop * 1000) + 'k'}`} />
        <Cell label="Development" value={`${p.dev} / 10`} tip="Raises taxes and research" />
        <Cell label="Factories" value={String(p.ind)} tip="Each factory yields industry points" />
        <Cell label="Railways" value={`${p.infra} / 5`} tip="Raises the number of divisions the province can supply" />
        <Cell label="Fort" value={p.fort ? `Level ${p.fort}` : 'None'} tip="+15% defence per level" />
        <Cell label="Resource" value={p.res ? `${RES_NAMES[p.res]}${resourceActive(p, g.date.y) ? '' : ` (${p.resYear})`}` : '—'} />
        <Cell label="Victory pts" value={String(p.vp)} tip="Worth more in war score and capitulation" />
      </div>
      {(p.cores.length > 0 || p.claims.length > 0) && (
        <div class="pp-cores">
          {p.cores.map((t) => g.nations[t] && <img class="flag xs" src={flagURL(g.nations[t].flag)} data-tip={`Core of ${g.nations[t].name}`} />)}
          {p.claims.map((t) => g.nations[t] && <img class="flag xs claim" src={flagURL(g.nations[t].flag)} data-tip={`Claimed by ${g.nations[t].name}`} />)}
        </div>
      )}
      {mine && (
        <>
          <div class="pp-section">Construction</div>
          <div class="pp-actions">
            {(Object.keys(CONSTRUCTION) as ConstructionKind[]).map((k) => {
              const err = canConstruct(g, g.player, id, k);
              const cost = constructionCost(g, g.player, id, k);
              return (
                <button
                  class="act"
                  disabled={!!err}
                  onClick={() => {
                    if (queueConstruction(g, g.player, id, k)) {
                      store.toast(`${CONSTRUCTION[k].name} under construction in ${p.name}.`, 'good');
                      syncAll();
                      store.bump();
                    }
                  }}
                  data-tip={`${CONSTRUCTION[k].name}\n${CONSTRUCTION[k].desc}\nCost: ${cost.money} money${cost.industry ? `, ${cost.industry} industry` : ''} · ${CONSTRUCTION[k].months} months${err ? `\n⚠ ${err}` : ''}`}
                >
                  <Icon name={CONS_ICON[k]} size={16} />
                  <span>{CONSTRUCTION[k].name}</span>
                </button>
              );
            })}
          </div>
          {building.map((c) => (
            <div class="pp-progress">
              {CONSTRUCTION[c.kind].name}
              <span class="bar"><i style={{ width: `${(1 - c.months / c.total) * 100}%` }} /></span>
              <span class="muted">{Math.ceil(c.months)} mo</span>
            </div>
          ))}
          <div class="pp-section">Raise divisions here</div>
          <div class="pp-actions">
            {(Object.keys(LAND_UNITS) as UnitType[]).map((t) => {
              const d = LAND_UNITS[t];
              const err = canBuild(g, g.player, t);
              return (
                <button
                  class="act"
                  disabled={!!err}
                  onClick={() => {
                    if (queueBuild(g, g.player, t, id)) {
                      store.toast(`${d.name} division in training (${d.months} months).`, 'good');
                      store.bump();
                    }
                  }}
                  data-tip={`${d.name}\n${d.desc}\nAttack ${d.atk} · Defence ${d.def} · Move ${d.move}\nCost: ${d.industry} industry, ${d.money} money, ${d.manpower}k men\nUpkeep ${d.upkeep}/month${d.oil ? `, oil ${d.oil}` : ''}${err ? `\n⚠ ${err}` : ''}`}
                >
                  <span class="unit-chip">{d.short}</span>
                  <span>{d.name}</span>
                </button>
              );
            })}
          </div>
        </>
      )}
      {byOwner.size > 0 && (
        <>
          <div class="pp-section">Forces present</div>
          {[...byOwner].map(([t, ids]) => (
            <button class="pp-force" disabled={t !== g.player} onClick={() => selectUnits(ids)}>
              <img class="flag xs" src={flagURL(g.nations[t]?.flag ?? 'plain:#888')} /> {g.nations[t]?.name}: {ids.length} division{ids.length > 1 ? 's' : ''}
              {t === g.player && <span class="muted"> — select</span>}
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

export function UnitsPanel() {
  const s = useStore();
  const g = s.g!;
  const sel = selectedUnitObjs();
  if (!sel.length) return null;
  const mine = sel.every((u) => u.owner === g.player);
  const prov = g.provinces[sel[0].prov];
  const atk = sel.reduce((a, u) => a + LAND_UNITS[u.type].atk * (u.str / 100), 0);
  const def = sel.reduce((a, u) => a + LAND_UNITS[u.type].def * (u.str / 100), 0);
  const allHere = unitsIn(g, prov.id).filter((u) => u.owner === g.player);
  const maxEnt = maxEntrench(g, g.player);
  const mp = sel.reduce((a, u) => a + LAND_UNITS[u.type].manpower * (u.str / 100), 0);
  return (
    <div class="units-panel panel-glass">
      <button class="close" onClick={() => { store.set({ selectedUnits: [] }); syncAll(); }}>
        <Icon name="close" size={16} />
      </button>
      <div class="up-head">
        <div class="up-title">
          {sel.length} division{sel.length > 1 ? 's' : ''} {sel.some((u) => u.transit) ? 'at sea' : `in ${prov.name}`}
        </div>
        <div class="up-sub">
          Attack {atk.toFixed(1)} · Defence {def.toFixed(1)} · {fmtManpower(mp)} men
        </div>
      </div>
      <div class="up-list">
        {sel.map((u) => {
          const d = LAND_UNITS[u.type];
          return (
            <div class={`up-row ${u.moves <= 0 ? 'spent' : ''}`} data-tip={`${d.name}\nStrength ${Math.round(u.str)}%\nExperience ${Math.round(u.exp * 100)}%\nEntrenched ${u.entrench}/${maxEnt}${u.oos ? '\nOUT OF SUPPLY' : ''}${u.path.length ? `\nMarching to ${g.provinces[u.path[u.path.length - 1]].name}` : ''}`}>
              <span class="unit-chip">{d.short}</span>
              <span class="up-name">{d.name}</span>
              <span class="bar small"><i style={{ width: `${u.str}%`, background: u.str > 66 ? '#7fd36b' : u.str > 33 ? '#e6c14a' : '#e0553b' }} /></span>
              <span class="up-moves">{'●'.repeat(Math.max(0, u.moves))}{'○'.repeat(Math.max(0, d.move - u.moves))}</span>
              <span class="up-ent" data-tip="Entrenchment">{'▮'.repeat(u.entrench)}</span>
              {u.oos && <span class="bad">!</span>}
            </div>
          );
        })}
      </div>
      {mine && (
        <div class="up-actions">
          {allHere.length > sel.length && (
            <button class="btn small" onClick={() => selectUnits(allHere.map((u) => u.id))}>
              Select all here ({allHere.length})
            </button>
          )}
          <button class="btn small ghost" onClick={() => focusProvince(prov.id)}>
            Centre
          </button>
          <button class="btn small danger" onClick={() => disbandSelected()} data-tip="Disband the selected divisions (saves upkeep)">
            Disband
          </button>
        </div>
      )}
      {mine && <div class="up-hint">Right-click a province to move · green = reachable · red = attack</div>}
    </div>
  );
}
