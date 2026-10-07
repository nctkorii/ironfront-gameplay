// Military (raising forces, production, our armies), Wars (our wars, battles, peace) and the Battle report.
import { useEffect, useState } from 'preact/hooks';
import { store, useStore, unitDef, provName } from '../../app/store';
import { act, applyUpdate, focusProvince, openBattle, selectUnits } from '../../app/controller';
import { call } from '../../engine';
import type { BattleView, BuildOption, Tag, View, WarView } from '../../types';
import { flagURL } from '../flags';
import { Icon } from '../icons';
import { fmtDate, fmtSpan, men, money, plural, signed } from '../fmt';
import { Bar, Empty, PanelShell, Section, Stat } from '../common';
import { natoSvg } from '../nato';

export function MilitaryPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const mine = v.units.filter((u) => u.owner === v.player);
  const byType: Record<string, number> = {};
  for (const u of mine) byType[u.type] = (byType[u.type] ?? 0) + 1;
  const stacks = new Map<string, typeof mine>();
  for (const u of mine) {
    const key = u.transit ? `sea:${u.transit.to}` : u.next > 0 ? `m:${u.prov}` : `s:${u.prov}`;
    const l = stacks.get(key) ?? [];
    l.push(u);
    stacks.set(key, l);
  }
  // one entry per ShipType / AirType in the engine (BB CR SUB CV TR · FTR BMB RCN NAV TRN)
  const shipNames = ['Battleships', 'Cruisers', 'Submarines', 'Carriers', 'Troopships'];
  const airNames = ['Fighter wings', 'Bomber wings', 'Reconnaissance wings', 'Maritime patrol wings', 'Transport wings'];
  const tally = (counts: number[], names: string[], kind: string) =>
    counts.map((c, i) => (c > 0 ? `${c} ${(names[i] ?? kind).toLowerCase()}` : '')).filter(Boolean).join(' · ') || 'none';
  const build = (b: BuildOption) => {
    const ud = unitDef(b.id);
    const desc = ud?.desc ?? s.cat!.ships.find((x) => x.id === b.id)?.desc ?? s.cat!.air.find((x) => x.id === b.id)?.desc ?? '';
    return (
      <button
        class="build-card"
        disabled={!!b.err}
        onClick={() => act('build', { kind: b.id }, `${b.name}: ${b.kind === 'land' ? 'assembling from the reserves' : 'laid down'} (${fmtSpan(b.days)}).`)}
        data-tip={`${b.name}\n${desc}\nCost ${money(b.cost)}${b.men ? ` · ${men(b.men)} men` : ''} · ${fmtSpan(b.days)}${b.industrial ? '\nBuilt in the factories: slower if industry is overstretched' : ''}${ud ? `\nSoft attack ${ud.soft ?? ud.atk} · hard attack ${ud.hard ?? 0} · defense ${ud.defense ?? ud.def} · breakthrough ${ud.breakthrough ?? 0}\nOrganisation ${ud.org ?? 0} · HP ${ud.hp ?? 0} · armour ${ud.armor ?? 0} · piercing ${ud.piercing ?? 0} · width ${ud.width ?? 0} · ${ud.speed} km/day` : ''}${b.err ? `\n⚠ ${b.err}` : ''}`}
      >
        {b.kind === 'land' ? <span class="bc-nato" dangerouslySetInnerHTML={{ __html: natoSvg(b.id) }} /> : <Icon name={b.kind === 'ship' ? 'ship' : 'air'} size={20} />}
        <span class="bc-name">{b.name}</span>
        <span class="bc-meta">{money(b.cost)} · {fmtSpan(b.days)}</span>
      </button>
    );
  };
  return (
    <PanelShell title="Military" icon="army" sub={`${mine.length} divisions`}>
      <div class="stat-grid">
        <Stat big icon="army" label="Divisions" value={String(mine.length)} />
        <Stat big icon="manpower" label="Men under arms" value={men(mine.reduce((a, u) => a + (unitDef(u.type)?.men ?? 12000) * (u.str / 100), 0))} />
        <Stat icon="manpower" label="Reserves available" value={men(me.manpower)} />
        <Stat icon="industry" label="Industrial capacity / mo" value={money(me.acc.capacity)} tip={`Factories can equip ${money(me.acc.capacity)} a month${me.acc.prodSpeed < 0.99 ? ` — orders exceed it: ships, aircraft and armour progress at ${Math.round(me.acc.prodSpeed * 100)}% speed` : ''}`} />
      </div>
      <div class="type-pills">
        {Object.entries(byType).map(([t, c]) => (
          <span class="type-pill">
            <span dangerouslySetInnerHTML={{ __html: natoSvg(t) }} /> {unitDef(t)?.name ?? t} <b>{c}</b>
          </span>
        ))}
      </div>
      <Section title="Raise divisions" extra="from trained reservists, at the capital (or from a province's panel)">
        <div class="build-grid">{me.build.filter((b) => b.kind === 'land').map(build)}</div>
      </Section>
      <Section title="Navy" extra={tally(me.navy, shipNames, 'ships')}>
        <div class="build-grid">{me.build.filter((b) => b.kind === 'ship').map(build)}</div>
      </Section>
      <Section title="Air force" extra={tally(me.air, airNames, 'wings')}>
        <div class="build-grid">{me.build.filter((b) => b.kind === 'air').map(build)}</div>
      </Section>
      <Section title="In production">
        {me.production.length === 0 && <Empty>Nothing in production.</Empty>}
        {me.production.map((it, i) => (
          <div class="queue-row">
            <span>{it.name}</span>
            <span class="muted">{it.prov > 0 ? provName(it.prov) : ''}</span>
            <Bar value={1 - it.days / Math.max(1, it.total)} max={1} tone="var(--brass)" />
            <span class="muted">{fmtSpan(it.days)}</span>
            <button class="btn tiny ghost" onClick={() => act('cancelBuild', { index: i })} data-tip="Cancel">
              <Icon name="close" size={12} />
            </button>
          </div>
        ))}
      </Section>
      <Section title="Our armies">
        {[...stacks].sort((a, b) => b[1].length - a[1].length).map(([key, us]) => {
          const u = us[0];
          const where = u.transit ? `At sea → ${provName(u.transit.to)}` : u.next > 0 ? `${provName(u.prov)} → ${provName(u.path?.[u.path.length - 1] ?? u.next)}` : provName(u.prov);
          return (
            <div class="queue-row clickable" onClick={() => { selectUnits(us.map((x) => x.id)); focusProvince(u.transit ? u.transit.to : u.prov, 14); }} key={key}>
              <span dangerouslySetInnerHTML={{ __html: natoSvg(u.transit ? 'sea' : u.type) }} />
              <span>{where}</span>
              <span class="muted">{plural(us.length, 'division')}</span>
              <span class={`chip s-${u.battle ? 'battle' : u.stance.toLowerCase()}`}>{u.battle ? 'Battle' : u.transit ? 'Convoy' : u.next > 0 ? 'Marching' : u.stance === 'Entrench' ? 'Dug in' : 'Resting'}</span>
            </div>
          );
        })}
      </Section>
    </PanelShell>
  );
}

export function WarsPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const mine = v.wars.filter((w) => w.attackers.includes(me) || w.defenders.includes(me));
  const others = v.wars.filter((w) => !mine.includes(w));
  const peace = s.ui.peaceWar ? v.wars.find((w) => w.id === s.ui.peaceWar) : null;
  const battles = (v.battlesNow ?? []).filter((b) => b.atk.includes(me) || b.def.includes(me));
  return (
    <PanelShell title="Wars" icon="wars" wide sub={mine.length ? `${mine.length} war${mine.length > 1 ? 's' : ''}, ${battles.length} battle${battles.length === 1 ? '' : 's'} raging` : 'at peace'}>
      {battles.length > 0 && (
        <Section title="Battles raging">
          {battles.map((b) => <BattleRow b={b} />)}
        </Section>
      )}
      {mine.length === 0 && <Empty>We are at peace.</Empty>}
      {mine.map((w) => <WarCard w={w} />)}
      {others.length > 0 && <Section title="Wars elsewhere">{others.map((w) => <WarCard w={w} compact />)}</Section>}
      {peace && <PeaceDialog war={peace} />}
    </PanelShell>
  );
}

function BattleRow({ b }: { b: BattleView }) {
  const v = store.v!;
  const me = v.player!;
  const ours = b.atk.includes(me);
  const good = ours ? b.progress : 100 - b.progress;
  return (
    <button class="battle-row" onClick={() => openBattle(b)}>
      <Icon name="battle" size={18} />
      <span class="bt-name">Battle of {provName(b.prov)}</span>
      <span class="bt-side">{ours ? 'we attack' : 'we defend'}</span>
      <span class="bt-bar"><i style={{ width: `${good}%`, background: good >= 50 ? 'var(--ok)' : 'var(--alarm)' }} /></span>
      <span class="bt-days">day {b.days}</span>
    </button>
  );
}

function WarCard({ w, compact }: { w: WarView; compact?: boolean }) {
  const s = useStore();
  const v = s.v!;
  const me = v.player!;
  const side = w.attackers.includes(me) ? 'A' : w.defenders.includes(me) ? 'D' : null;
  const my = side === 'D' ? -w.score : w.score;
  const leader = side === 'A' ? w.leaderA : side === 'D' ? w.leaderD : null;
  return (
    <div class={`war-card ${compact ? 'compact' : ''}`}>
      <div class="wc-title">
        {w.name} <span class="muted small">since {fmtDate(w.started)}</span>
        {w.total && <span class="stamp red">Total war</span>}
      </div>
      <div class="wc-sides">
        <div class="wc-side">{w.attackers.map((t) => v.nations[t] && <img class="flag sm" src={flagURL(v.nations[t].flag)} data-tip={v.nations[t].name} alt="" />)}</div>
        <span class="wc-vs">vs</span>
        <div class="wc-side">{w.defenders.map((t) => v.nations[t] && <img class="flag sm" src={flagURL(v.nations[t].flag)} data-tip={v.nations[t].name} alt="" />)}</div>
      </div>
      <div class="warscore" data-tip="War score: occupied territory and battles won">
        <i style={{ left: '50%', width: `${Math.abs(my) / 2}%`, transform: my < 0 ? 'translateX(-100%)' : '', background: my >= 0 ? 'var(--ok)' : 'var(--alarm)' }} />
        <span>{side ? `${signed(my, 0)} for us` : signed(w.score, 0)}</span>
      </div>
      {!compact && side && (
        <div class="wc-actions">
          {w.total ? (
            <div class="muted small">A total war — it ends only with a capitulation.</div>
          ) : leader === me ? (
            <button class="btn small" onClick={() => store.set({ peaceWar: w.id })}>
              Negotiate peace
            </button>
          ) : (
            <div class="muted small">{v.nations[leader!]?.name} leads our side and will make the peace.</div>
          )}
        </div>
      )}
    </div>
  );
}

interface PeaceQuote {
  done: boolean;
  cost: number;
  accept: boolean;
  enemyLeader: Tag;
  occupied: { id: number; owner: Tag; vp: number }[];
  score: number;
  view?: View;
}

function PeaceDialog({ war }: { war: WarView }) {
  const s = useStore();
  const v = s.v!;
  const [picked, setPicked] = useState<Set<number>>(new Set());
  const [rep, setRep] = useState(0);
  const [q, setQ] = useState<PeaceQuote | null>(null);
  useEffect(() => {
    let live = true;
    call<PeaceQuote>('peaceQuote', { war: war.id, cede: [...picked], rep }).then((r) => live && setQ(r));
    return () => {
      live = false;
    };
  }, [war.id, picked, rep, v.turn]);
  if (!q) return null;
  const lead = v.nations[q.enemyLeader];
  return (
    <div class="modal-back" onClick={() => store.set({ peaceWar: null })}>
      <div class="modal document" onClick={(e) => e.stopPropagation()}>
        <div class="doc-head">Peace conference</div>
        <div class="doc-sub">{war.name}</div>
        <div class="small">
          War score {signed(q.score, 0)} · our demands weigh {q.cost} ·{' '}
          {q.accept ? <b class="good">{lead?.name} will accept</b> : <b class="alarm">{lead?.name} will refuse</b>}
        </div>
        <Section title="Annex occupied provinces">
          <div class="peace-provs">
            {q.occupied.length === 0 && <div class="muted small">We occupy none of their territory.</div>}
            {q.occupied.map((p) => (
              <label class="check">
                <input
                  type="checkbox"
                  checked={picked.has(p.id)}
                  onChange={() => {
                    const n = new Set(picked);
                    n.has(p.id) ? n.delete(p.id) : n.add(p.id);
                    setPicked(n);
                  }}
                />
                {provName(p.id)} <span class="muted">({v.nations[p.owner]?.name}, {p.vp} VP)</span>
              </label>
            ))}
          </div>
        </Section>
        <Section title="Reparations for ten years">
          <div class="seg">
            {[0, 5, 10, 15, 20].map((x) => (
              <button class={`segb ${rep === x ? 'on' : ''}`} onClick={() => setRep(x)}>
                {x ? `${x}% of revenue` : 'None'}
              </button>
            ))}
          </div>
        </Section>
        <div class="modal-actions">
          <button class="btn ghost" onClick={() => store.set({ peaceWar: null })}>
            Cancel
          </button>
          <button
            class="btn primary"
            onClick={async () => {
              const r = await call<PeaceQuote>('peace', { war: war.id, cede: [...picked], rep });
              if (r.done) {
                applyUpdate(r.view);
                store.toast('Peace is signed.', 'good');
                store.set({ peaceWar: null });
              } else store.toast(`${lead?.name} rejects our terms.`, 'bad');
            }}
          >
            {q.cost ? 'Send our terms' : 'Offer white peace'}
          </button>
        </div>
      </div>
    </div>
  );
}

/** A battle day by day: the sides, the line, the odds, the losses — and orders for the divisions engaged. */
export function BattlePanel() {
  const s = useStore();
  const v = s.v!;
  const b = s.ui.battle;
  if (!b) return <PanelShell title="Battle" icon="battle"><Empty>The battle is over.</Empty></PanelShell>;
  const me = v.player!;
  const ours = b.atk.includes(me);
  const involved = ours || b.def.includes(me);
  const atkN = v.nations[b.attacker];
  const defN = v.nations[b.def[0]];
  const attackers = v.units.filter((u) => u.battle === b.id);
  const defenders = v.units.filter((u) => u.prov === b.prov && u.next <= 0 && b.def.includes(u.owner));
  const myUnits = [...attackers, ...defenders].filter((u) => u.owner === me);
  const odds = b.ratio > 1.5 ? 'Overwhelming' : b.ratio > 1.15 ? 'Favourable' : b.ratio > 0.9 ? 'Even' : b.ratio > 0.6 ? 'Unfavourable' : 'Hopeless';
  return (
    <PanelShell title={`Battle of ${provName(b.prov)}`} icon="battle" sub={`day ${b.days}`}>
      <div class="bt-sides">
        <div class="bt-sidecol atk">
          <img class="flag md" src={flagURL(atkN?.flag ?? '', 60, 40)} alt="" />
          <div class="bt-label">Attacker</div>
          <div class="bt-nat">{atkN?.name}</div>
          <div class="bt-count">{b.units} division{b.units === 1 ? '' : 's'}</div>
          <div class="bt-loss">{men(b.atkLoss)} lost</div>
        </div>
        <div class="bt-mid">
          <div class="bt-odds">{odds}</div>
          <div class="bt-ratio">{b.ratio.toFixed(2)}×</div>
        </div>
        <div class="bt-sidecol def">
          <img class="flag md" src={flagURL(defN?.flag ?? '', 60, 40)} alt="" />
          <div class="bt-label">Defender</div>
          <div class="bt-nat">{defN?.name}</div>
          <div class="bt-count">{b.defenders} division{b.defenders === 1 ? '' : 's'}</div>
          <div class="bt-loss">{men(b.defLoss)} lost</div>
        </div>
      </div>
      <div class="bt-front" data-tip="How far the attack has broken into the defence: at 100% the defenders give way">
        <div class="bt-front-bar" style={{ '--a': atkN?.color ?? '#a33', '--d': defN?.color ?? '#339' } as any}>
          <i style={{ width: `${b.progress}%` }} />
        </div>
        <div class="bt-front-l">
          <span>Line held</span>
          <span>{Math.round(b.progress)}% broken in</span>
          <span>Breakthrough</span>
        </div>
      </div>
      <div class="small muted">The battle is fought day by day. Divisions may be thrown in or pulled out at any time: select them and right-click the contested province to reinforce, or order them elsewhere to break off.</div>
      {involved && myUnits.length > 0 && (
        <Section title="Our divisions engaged">
          {myUnits.map((u) => (
            <div class="queue-row clickable" onClick={() => selectUnits([u.id])}>
              <span dangerouslySetInnerHTML={{ __html: natoSvg(u.type) }} />
              <span>{u.name}</span>
              <Bar value={u.str} />
              <span class="muted">{Math.round(u.str)}%</span>
            </div>
          ))}
          <div class="btn-row">
            <button class="btn" onClick={() => { selectUnits(myUnits.map((u) => u.id)); focusProvince(b.prov, 10); }}>
              <Icon name="army" size={15} /> Select them
            </button>
            {ours && (
              <button class="btn danger" onClick={() => act('stance', { units: attackers.filter((u) => u.owner === me).map((u) => u.id), stance: 'Idle' }, 'The attack is called off; the divisions fall back.')}>
                Call off the attack
              </button>
            )}
          </div>
        </Section>
      )}
      <button class="btn ghost" onClick={() => focusProvince(b.prov, 10)}>
        <Icon name="locate" size={15} /> Show the battlefield
      </button>
    </PanelShell>
  );
}
