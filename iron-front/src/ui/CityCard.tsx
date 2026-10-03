// The province and its town, bottom left, as a Total War settlement card in war-room materials: the card (name, a
// view of the town drawn from what stands there, six figures), three orders (raise an army, raise a navy, build) and
// the buildings as round slots — click one to build or enlarge it, right-click to pull a level down. Foreign
// provinces show what our intelligence knows, the occupation and the forces there instead.
import { useState } from 'preact/hooks';
import { store, useStore, provName, unitDef } from '../app/store';
import { act, openBattle, openMenu, selectUnits, setRoadBuild, toggleRoads } from '../app/controller';
import type { ProvinceDetail } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { fmtSpan, men, money, plural } from './fmt';
import { useCall } from './common';
import { Round } from './Command';

const SLOT_ICON: Record<string, string> = { Factory: 'factory', Fort: 'fort', Port: 'ship', Airfield: 'air', Develop: 'build' };
const INTEL_WORD = ['Unknown', 'Outdated', 'Estimated', 'Confirmed'];

export function CityCard() {
  const s = useStore();
  const v = s.v!;
  const id = s.ui.selectedProv;
  const d = useCall<ProvinceDetail>(id ? 'province' : null, { id }, [id, v.day, v.me?.constructions.length, v.me?.treasury && Math.round(v.me.treasury / 1e6)]);
  if (!id || s.ui.selectedUnits.length || s.ui.build) return null;
  if (!d || d.id !== id) return <div class="city"><div class="cmd-plate city-card loading">Reading the file…</div></div>;
  const def = s.cat!.provinces[id]!;
  const owner = v.nations[d.owner];
  const mine = d.owner === v.player && d.controller === v.player;
  const kind = d.port >= 2 ? 'Naval base' : d.urban ? 'City' : d.pop >= 400_000 ? 'Town' : d.pop > 0 ? 'Market town' : 'Outpost';
  const known = (x: number) => (x < 0 ? '?' : String(x));
  return (
    <div class="city">
      <div class="cmd-plate city-card" style={{ '--nation': owner?.color ?? '#777' } as any}>
        <button class="cc-close" onClick={() => store.set({ selectedProv: 0, selectedCity: 0 })} aria-label="Close"><Icon name="close" size={14} /></button>
        <div class="cc-head">
          {owner && <img class="cc-flag" src={flagURL(owner.flag, 42, 28)} alt="" onClick={() => store.set({ panel: 'diplomacy', diploTarget: d.owner })} data-tip={`${owner.name} — click for diplomacy`} />}
          <div class="cc-titles">
            <div class="cc-name">{def.name}</div>
            <div class="cc-kind">{s.cat!.terrain[def.terrain] ?? def.terrain} · {kind}{d.vp > 0 ? ` · ${d.vp} VP` : ''}</div>
          </div>
        </div>
        <TownView d={d} capital={owner?.capital === id} />
        <div class="cc-stats">
          <Stat icon="manpower" v={d.pop < 0 ? '?' : men(d.pop)} tip="Population" />
          <Stat icon="money" v={`${money(d.gdp)}/yr`} tip="Economic output a year" />
          <Stat icon="factory" v={`${known(d.factories)}/${d.maxFactories}`} tip={`Factory level ${known(d.factories)} of ${d.maxFactories} the province can hold\n${d.factoryLevel ?? ''}`} />
          <Stat icon="fort" v={d.fort < 0 ? '?' : d.fort ? `Lv ${d.fort}` : 'None'} tip="Fortifications: +15% defence a level" />
          <Stat icon={d.supply >= 0 ? 'goods' : 'globe'} v={d.supply >= 0 ? `${Math.round(d.supply * 100)}%` : d.weather} tip={d.supply >= 0 ? 'Our supply here' : 'Today\'s weather'} />
          <Stat icon="army" v={`${d.stackLimit} div.`} tip="Divisions the province can feed before over-crowding" />
        </div>
      </div>
      {mine ? <Orders d={d} /> : <Foreign d={d} />}
    </div>
  );
}

function Stat({ icon, v, tip }: { icon: string; v: string; tip: string }) {
  return <div class="cc-stat" data-tip={tip}><Icon name={icon} size={15} /><b>{v}</b></div>;
}

/**
 * The town as a small drawing, made from what is really there: houses and blocks by development and population,
 * a hall and a smoking chimney for each factory level, quays and cranes for a harbour, ramparts for forts, a dome for a
 * capital. Deterministic for each province, in the sepia of a period photograph.
 */
function TownView({ d, capital }: { d: ProvinceDetail; capital: boolean }) {
  let seed = d.id * 9301 + 49297;
  const rnd = () => ((seed = (seed * 9301 + 49297) % 233280) / 233280);
  const W = 280, H = 92, ground = 74;
  const blocks: any[] = [];
  const n = Math.min(26, 4 + Math.max(0, d.dev) * 2 + Math.round(Math.log10(Math.max(1, d.pop)) * 1.5));
  for (let i = 0; i < n; i++) {
    const w = 8 + rnd() * 12, h = 8 + rnd() * (6 + Math.max(0, d.dev) * 3.2) * (d.urban ? 1.4 : 1);
    const x = 18 + rnd() * (W - 60);
    blocks.push(<rect x={x} y={ground - h} width={w} height={h} fill={`hsl(35, ${14 + rnd() * 10}%, ${20 + rnd() * 16}%)`} />);
    if (h > 18) for (let k = 0; k < 3; k++) blocks.push(<rect x={x + 2 + k * (w / 3.2)} y={ground - h + 4} width={1.6} height={2.2} fill="rgba(255,214,140,0.55)" />);
  }
  const factories = Math.min(8, Math.max(0, d.factories));
  const halls: any[] = [];
  for (let i = 0; i < factories; i++) {
    const x = W - 30 - i * 26;
    halls.push(<path d={`M${x - 18} ${ground} v-12 l6 -5 v5 l6 -5 v5 l6 -5 v17z`} fill="#2e2a22" />);
    halls.push(<rect x={x + 2} y={ground - 34} width={4} height={22} fill="#262219" />);
    halls.push(<circle class="smoke" cx={x + 4} cy={ground - 38} r={4} fill="rgba(90,86,80,0.45)" style={{ animationDelay: `${i * 0.7}s` }} />);
  }
  return (
    <svg class="cc-view" viewBox={`0 0 ${W} ${H}`} preserveAspectRatio="xMidYMid slice">
      <defs>
        <linearGradient id="ccsky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#6b7a80" /><stop offset="1" stop-color="#c8b995" /></linearGradient>
      </defs>
      <rect width={W} height={H} fill="url(#ccsky)" />
      <path d={`M0 ${ground - 16} q60 -14 120 -4 t160 -8 v40 h-280z`} fill="#8a8466" opacity="0.5" />
      {d.coastal && <rect x={0} y={ground} width={W} height={H - ground} fill="#3d5a66" />}
      {!d.coastal && <rect x={0} y={ground} width={W} height={H - ground} fill="#5b5640" />}
      {blocks}
      {halls}
      {capital && <><rect x={W / 2 - 8} y={ground - 40} width={16} height={40} fill="#3a3326" /><path d={`M${W / 2 - 12} ${ground - 40} a12 12 0 0 1 24 0z`} fill="#5a4e36" /></>}
      {d.port > 0 && Array.from({ length: Math.min(3, d.port) }, (_, i) => <path d={`M${40 + i * 40} ${ground} v-26 h18 M${40 + i * 40} ${ground - 22} l14 10`} stroke="#1f1c16" stroke-width="2" fill="none" />)}
      {d.fort > 0 && <path d={`M4 ${ground} v-${8 + d.fort * 3} h6 v4 h6 v-4 h6 v${8 + d.fort * 3}`} fill="#4a4436" />}
      <rect width={W} height={H} fill="url(#ccsky)" opacity="0.12" />
    </svg>
  );
}

/** Our own province: the three orders and the building slots. */
function Orders({ d }: { d: ProvinceDetail }) {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const land = me.build.filter((b) => b.kind === 'land');
  const ships = me.build.filter((b) => b.kind === 'ship');
  const cons = d.construct;
  const [li, setLi] = useState(0), [si, setSi] = useState(0), [ci, setCi] = useState(0);
  const L = land[li % Math.max(1, land.length)], S = ships[si % Math.max(1, ships.length)], K = cons[ci % Math.max(1, cons.length)];
  const harbour = d.port > 0;
  const building = new Map(d.building.map((b) => [b.kind, b]));
  const level: Record<string, number> = { Factory: d.factories, Fort: d.fort, Port: d.port, Airfield: d.airfield, Develop: d.dev };
  const maxLv: Record<string, number> = { Factory: d.maxFactories, Fort: 3, Port: 3, Airfield: 3, Develop: 10 };
  const slots = ['Factory', 'Develop', 'Fort', ...(d.coastal ? ['Port'] : []), 'Airfield'];
  const demolish = (kind: string, e: MouseEvent) => {
    const c = cons.find((x) => x.kind === kind);
    openMenu({
      x: e.clientX, y: e.clientY, title: `${c?.name ?? kind} — level ${level[kind]}`,
      items: [{ label: 'Demolish one level', hint: 'Cleared at once; a fifth of its cost comes back as salvage', disabled: level[kind] <= (kind === 'Develop' ? 1 : 0) ? 'Nothing to demolish' : null, run: () => act('demolish', { prov: d.id, kind }, `${c?.name ?? kind} demolished in ${provName(d.id)}.`) }],
    });
  };
  return (
    <div class="city-orders">
      <div class="orders-row">
        <Order title="Raise army" name={L?.name ?? '—'} icon="army" sub={L ? `${men(L.men)} · ${fmtSpan(L.days)}` : ''} err={L?.err ?? null}
          tip={L ? `${L.name}\n${unitDef(L.id)?.desc ?? ''}\nCost ${money(L.cost)} · ${men(L.men)} men · ${fmtSpan(L.days)}` : ''}
          prev={() => setLi((li - 1 + land.length) % land.length)} next={() => setLi((li + 1) % land.length)}
          go={() => L && act('build', { kind: L.id, prov: d.id }, `${L.name}: assembling at ${provName(d.id)} (${fmtSpan(L.days)}).`)} />
        <Order title="Raise navy" name={harbour ? S?.name ?? '—' : 'No harbour'} icon="ship" sub={harbour && S ? `${money(S.cost)} · ${fmtSpan(S.days)}` : d.coastal ? 'Build a harbour first' : 'Inland'} err={!harbour ? 'Warships are laid down at a harbour' : S?.err ?? null}
          tip={S ? `${S.name}\nCost ${money(S.cost)} · ${fmtSpan(S.days)}` : ''}
          prev={() => setSi((si - 1 + ships.length) % ships.length)} next={() => setSi((si + 1) % ships.length)}
          go={() => S && harbour && act('build', { kind: S.id, prov: d.id }, `${S.name} laid down at ${provName(d.id)}.`)} />
        <Order title="Build" name={K?.name ?? '—'} icon={SLOT_ICON[K?.kind ?? ''] ?? 'build'} sub={K ? `${money(K.cost)} · ${plural(K.months, 'month')}` : ''} err={K?.err ?? null}
          tip={K ? `${K.name}\n${K.desc}\nCost ${money(K.cost)} · ${plural(K.months, 'month')}` : ''}
          prev={() => setCi((ci - 1 + cons.length) % cons.length)} next={() => setCi((ci + 1) % cons.length)}
          go={() => K && act('construct', { prov: d.id, kind: K.kind }, `${K.name} under way in ${provName(d.id)}.`)} />
      </div>
      <div class="slots-row">
        {slots.map((k) => {
          const c = cons.find((x) => x.kind === k);
          const b = building.get(k);
          const lv = level[k];
          return (
            <div class={`slot ${lv > 0 ? 'built' : 'empty'} ${b ? 'busy' : ''}`}>
              <Round icon={SLOT_ICON[k]} size={58} on={lv > 0}
                tip={`${c?.name ?? k}: level ${Math.max(0, lv)} of ${maxLv[k]}${b ? `\nUnder construction — ${Math.ceil(b.months)} months left` : c?.err ? `\n⚠ ${c.err}` : c ? `\nClick to build the next level: ${money(c.cost)} · ${plural(c.months, 'month')}` : ''}\nRight-click to demolish a level`}
                onClick={() => c && !c.err && act('construct', { prov: d.id, kind: k }, `${c.name} under way in ${provName(d.id)}.`)}
                onContext={(e) => demolish(k, e)} />
              {lv > 0 && <span class="slot-lv">{lv}</span>}
              {b && <svg class="slot-ring" viewBox="0 0 36 36"><circle cx="18" cy="18" r="16.5" pathLength="100" stroke-dasharray={`${(1 - b.months / Math.max(1, b.total)) * 100} 100`} /></svg>}
            </div>
          );
        })}
        <div class="slot">
          <Round icon="rail" size={58} tip={'Railway or road from here\nOpens the road tool'} onClick={() => { toggleRoads(true); setRoadBuild({ kind: 'rail', level: 1 }); store.set({ roads: { ...store.ui.roads, from: d.id } }); }} />
        </div>
        {d.garrison > 0 && (
          <div class="slot">
            <Round icon="army" size={58} badge={d.garrison} tip={garrisonTip(d.id, d.garrison, (d as any).garrisonCap)} onClick={() => selectUnits(v.units.filter((u) => u.prov === d.id && u.city && u.owner === v.player).map((u) => u.id))} />
          </div>
        )}
      </div>
    </div>
  );
}

/** The garrison's formations by name, and how many the town can quarter. */
function garrisonTip(prov: number, n: number, cap?: number) {
  const v = store.v!;
  const inTown = v.units.filter((u) => u.prov === prov && u.city);
  const byF = new Map<string, number>();
  for (const u of inTown) {
    const name = u.owner !== v.player ? `${v.nations[u.owner]?.adj ?? u.owner} troops` : v.formations?.find((f) => f.id === u.f)?.name ?? u.name;
    byF.set(name, (byF.get(name) ?? 0) + 1);
  }
  const list = [...byF].map(([name, k]) => `· ${name}${k > 1 ? ` (${k} divisions)` : ''}`).join('\n');
  return `Garrison: ${plural(n, 'division')} in the town${cap ? ` (room for ${cap})` : ''}\n${list}\nClick to select them · they leave with "Leave the town" in the army panel`;
}

function Order({ title, name, icon, sub, err, tip, prev, next, go }: { title: string; name: string; icon: string; sub: string; err: string | null; tip: string; prev: () => void; next: () => void; go: () => void }) {
  return (
    <div class={`cmd-plate order ${err ? 'blocked' : ''}`}>
      <div class="or-title">{title}</div>
      <div class="or-pick">
        <button onClick={prev} aria-label="Previous">‹</button>
        <span>{name}</span>
        <button onClick={next} aria-label="Next">›</button>
      </div>
      <button class="or-go" onClick={go} disabled={!!err} data-tip={`${tip}${err ? `\n⚠ ${err}` : '\nClick to order'}`}>
        <Icon name={icon} size={30} />
      </button>
      <div class="or-sub">{err && err.length < 34 ? err : sub}</div>
    </div>
  );
}

/** Someone else's province: what we know of it, the occupation, the forces there. */
function Foreign({ d }: { d: ProvinceDetail }) {
  const s = useStore();
  const v = s.v!;
  const lv = ['Unknown', 'Outdated', 'Estimated', 'Confirmed'].indexOf(d.intel);
  const ctrl = v.nations[d.controller];
  return (
    <div class="city-orders foreign">
      <div class="orders-row">
        <div class={`cmd-plate order info lv${lv}`}>
          <div class="or-title">Intelligence</div>
          <div class="or-big">{INTEL_WORD[lv] ?? d.intel}</div>
          <div class="or-sub">{d.seen >= 0 ? `Seen ${d.seen} day${d.seen === 1 ? '' : 's'} ago` : 'Never observed'}{d.cityVis < 3 ? ' · town not surveyed' : ''}</div>
        </div>
        {d.controller !== d.owner && ctrl ? (
          <div class="cmd-plate order info">
            <div class="or-title">Occupied</div>
            <div class="or-big"><img class="flag xs" src={flagURL(ctrl.flag)} alt="" /> {ctrl.name}</div>
            <div class="or-sub">Resistance {d.resistance}% · compliance {d.compliance}%</div>
          </div>
        ) : (
          <div class="cmd-plate order info">
            <div class="or-title">Diplomacy</div>
            <button class="or-go" onClick={() => store.set({ panel: 'diplomacy', diploTarget: d.owner })} data-tip="Open negotiations"><Icon name="diplomacy" size={30} /></button>
            <div class="or-sub">{v.nations[d.owner]?.name}</div>
          </div>
        )}
        <div class="cmd-plate order info">
          <div class="or-title">Forces present</div>
          {d.forces.length ? d.forces.slice(0, 3).map((f) => (
            <button class="or-force" disabled={f.owner !== v.player} onClick={() => selectUnits(f.units)}>
              <img class="flag xs" src={flagURL(v.nations[f.owner]?.flag ?? '')} alt="" /> {plural(f.count, 'division')}
            </button>
          )) : <div class="or-sub">None seen</div>}
          {d.battle && <button class="or-force bad" onClick={() => openBattle(d.battle!)}>Battle — day {d.battle.days}</button>}
        </div>
      </div>
    </div>
  );
}
