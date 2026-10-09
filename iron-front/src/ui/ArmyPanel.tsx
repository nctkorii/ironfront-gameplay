// The army panel: the formation selected on the map. Across the left, its staff — up to three generals, the first in
// command — and the orders: stance (march, dig in, make camp), recall, move the selected divisions out of the force,
// and give command to the second general. To the right, cards for the next level down only: a corps shows its
// divisions, a division its brigades and regiments, a brigade its battalions, a battalion its companies; an army its
// corps. Clicking a general selects everything under his command.
import { store, useStore, provName, unitDef, leader as leaderOf } from '../app/store';
import { act, applyUpdate, deselectUnits, focusProvince, leaveTown, openBattle, openPlan, removeWaypoint, selectUnits, selectedUnitObjs, setStance, startPlan, stopSelected } from '../app/controller';
import { call, tryCall } from '../engine';
import type { DivisionCard, FormationDetail, LeaderMini, Update } from '../types';
import { flagURL } from './flags';
import { Icon } from './icons';
import { men, money, plural } from './fmt';
import { Bar, useCall } from './common';
import { natoSvg } from './nato';
import { portraitUrl } from './portrait';
import { armImage } from './unitImage';
import { zh } from '../i18n';

/** The levels of command in Chinese (where "Army" alone would read as the land forces). */
const LEVEL_ZH: Record<string, string> = { Corps: '军', Army: '集团军', 'Army Group': '集团军群' };
const levelText = (x: string) => (zh ? LEVEL_ZH[x] ?? x : x);

type Posture = 'Idle' | 'March' | 'ForcedMarch' | 'Entrench' | 'Encamp' | 'Recon' | 'Reserve' | 'Redeploy';

const STANCES: { id: Posture; icon: string; label: string; tip: string }[] = [
  { id: 'Idle', icon: 'flag', label: 'Normal', tip: 'Normal posture: standard movement and combat.\nTroops left in place scrape out foxholes slowly.' },
  { id: 'March', icon: 'march', label: 'March', tip: 'Marching order: formed up in columns, ready to move off at once.\nColumns caught on the road defend at −20%.' },
  { id: 'ForcedMarch', icon: 'forced', label: 'Forced march', tip: 'Forced march: +30% speed on roads and across country.\nCohesion −1.5 a day on the move; attack −10%, defence −15%. Back to normal on arrival.' },
  { id: 'Entrench', icon: 'trench', label: 'Entrench', tip: 'Dig in: a trench level every six days (+15% defence each, +10% while dug in).\nNo movement. Leaving the trenches takes a day.' },
  { id: 'Encamp', icon: 'rest', label: 'Encamp', tip: 'Make camp: rest and refit — cohesion and strength recover fastest, replacements arrive twice as quickly.\nSurprised in camp the troops defend at −10%; breaking camp takes a day.' },
  { id: 'Recon', icon: 'recon', label: 'Reconnaissance', tip: 'Reconnaissance: patrols watch two provinces out, in war and peace.\nAttack −20%, defence −10%.' },
  { id: 'Reserve', icon: 'reserve', label: 'Reserve', tip: 'Reserve: halt and stand ready. The force moves up by itself to any battle our side fights within four days\' march,\nand lends the defence of neighbouring provinces more support.' },
  { id: 'Redeploy', icon: 'train', label: 'Strategic redeployment', tip: 'Strategic redeployment: by rail and road through friendly territory at top speed (rail ×1.5, roads ×1.6, entraining twice as fast).\nNot from the front line or when cut off. On arrival the troops need a day and a half to sort themselves out, cohesion at most 45%.\nAttack −30%, defence −25% while under way.' },
];

const GROUP_MODES: { id: 'group' | 'spread' | 'concentrate'; label: string; tip: string }[] = [
  { id: 'group', label: 'Group', tip: 'Group move: all to the same place, each formation to its own spot around it' },
  { id: 'spread', label: 'Spacing', tip: 'Maintain spacing: each formation to its own province — the one clicked and its neighbours' },
  { id: 'concentrate', label: 'Concentrate', tip: 'Concentrate: every formation to the very same spot' },
];

function Portrait({ l, tag, size, lead, onClick, tip }: { l: LeaderMini | null; tag: string; size: number; lead?: boolean; onClick?: () => void; tip?: string }) {
  const v = store.v!;
  return (
    <button class={`portrait ${lead ? 'lead' : ''} ${l ? '' : 'vacant'}`} style={{ width: size, height: size * 1.12 }} onClick={onClick} data-tip={tip}>
      {l ? <img src={portraitUrl(l.id, l.tag || tag, { year: v.date.y })} alt="" /> : <Icon name="plus" size={size * 0.35} />}
      {l && <span class="p-stars">{'★'.repeat(Math.max(1, l.skill))}</span>}
    </button>
  );
}

function leaderTip(l: LeaderMini, role: string) {
  return `${l.name}\n${role}\nTrait: ${l.traitName}${l.fx.length ? ` (${l.fx.join(', ')})` : ''}\nSkill ${'★'.repeat(Math.max(1, l.skill))}: +${Math.max(1, l.skill) * 3}% to the troops under command`;
}

function status(d: DivisionCard) {
  if (d.battle) return 'In battle';
  if (d.moving) return 'On the move';
  if (d.city) return 'In garrison';
  return d.stance === 'Entrench' ? `Dug in${d.ent ? ` (${d.ent})` : ''}` : d.stance === 'Encamp' ? 'In camp' : d.stance === 'March' ? 'March order' : 'Halted';
}

export function ArmyPanel() {
  const s = useStore();
  const v = s.v!;
  const sel = selectedUnitObjs();
  const focus = s.ui.armyFocus;
  const own = sel.length > 0 && sel.every((u) => u.owner === v.player);
  const fid = focus.formation || sel[0]?.f || 0;
  const detail = useCall<FormationDetail>(fid ? 'formation' : null, { id: fid }, [fid, v.day, sel.map((u) => `${u.id}:${u.prov}:${u.next}:${u.stance}:${u.city ? 1 : 0}:${u.transit ? 1 : 0}`).join(), v.formations?.length, JSON.stringify(v.formations?.find((f) => f.id === fid)?.staff ?? [])]);
  if (!sel.length && !fid) return null;
  if (!own && sel.length) return <ForeignForce />;
  const f = detail && detail.id === fid ? detail : null;
  const owner = v.nations[f?.owner ?? sel[0]?.owner ?? v.player!];
  const chosen = new Set(s.ui.selectedUnits);
  const divs = f?.divisions ?? [];
  const here = sel[0]?.prov ?? divs[0]?.prov ?? 0;
  const battle = v.battlesNow?.find((b) => sel.some((u) => u.battle === b.id));
  const stances = new Set(sel.map((u) => u.stance));
  const menTotal = divs.filter((d) => chosen.has(d.id) || !sel.length).reduce((a, d) => a + d.men, 0) || sel.reduce((a, u) => a + (unitDef(u.type)?.men ?? 12000) * u.str / 100, 0);
  const staff = f?.staff ?? [];
  const org = sel.length ? sel.reduce((a, u) => a + (u.org ?? 100), 0) / sel.length : 100;
  const sup = sel.length ? Math.min(...sel.map((u) => u.sup ?? 1)) : 1;
  const drillDiv = focus.division ? divs.find((d) => d.id === focus.division) : null;
  const setFocus = (p: Partial<typeof focus>) => store.set({ armyFocus: { ...focus, ...p } });
  const pickCommander = (lvl: number) => {
    // a commander selects everything under his command
    if (!f) return;
    if (lvl === 0 && f.level === 0) selectUnits(divs.map((d) => d.id), f.id);
  };
  return (
    <div class="card-panel army-panel">
      <button class="cp-close" onClick={() => deselectUnits()} aria-label="Close">
        <Icon name="close" size={15} />
      </button>
      <div class="ap-head" style={{ '--nation': owner?.color ?? '#777' } as any}>
        <img class="pc-flag" src={flagURL(owner?.flag ?? '', 66, 44)} alt="" />
        <div class="pc-titles">
          <div class="pc-name">
            {f ? <span class="ap-name" onDblClick={() => { const n = prompt('New name for the formation', f.name); if (n) act('renameFormation', { id: f.id, name: n }); }} data-tip="Double-click to rename">{f.name}</span> : plural(sel.length, 'division')}
            {f && <span class="ap-level">{levelText(f.levelName)}</span>}
          </div>
          <div class="pc-sub">
            {f?.parent && <button class="linkish" onClick={() => setFocus({ formation: f.parent!.id, division: 0 })}>{f.parent.name}</button>}
            {f?.parent ? ' · ' : ''}{men(menTotal)} men · {sel.some((u) => u.transit) ? 'at sea' : provName(here)}
          </div>
        </div>
        <div class="ap-meters">
          <span data-tip={`Organisation (cohesion) ${Math.round(org)}%\nFalls in battle, on forced marches and without supply; recovers at rest (fastest in camp).\nA force whose cohesion collapses breaks off the fight.`}><Icon name="stability" size={14} /><Bar value={org} tone="var(--steel-2)" /></span>
          <span data-tip={`Supply ${Math.round(sup * 100)}% (the worst-supplied division)\nWell-supplied troops fight, march and recover at full strength.\nBelow 30% they are out of supply: attrition, no replacements.`}><Icon name="goods" size={14} /><Bar value={sup * 100} /></span>
        </div>
      </div>
      <OrderLine />
      <PlanLine />
      {battle && (
        <button class="pc-battle" onClick={() => openBattle(battle)}>
          <Icon name="battle" size={16} /> Battle of {provName(battle.prov)} — day {battle.days}, odds {battle.ratio.toFixed(2)}×
        </button>
      )}
      <div class="ap-body">
        <div class="ap-staff">
          <div class="ap-staff-row">
            {[0, 1, 2].map((i) => {
              const l = staff[i] ?? null;
              return (
                <Portrait
                  l={l}
                  tag={f?.owner ?? v.player!}
                  size={i === 0 ? 62 : 44}
                  lead={i === 0}
                  onClick={() => (l ? pickCommander(i) : f && openAddGeneral(f))}
                  tip={l ? leaderTip(l, i === 0 ? `In command of the ${f?.name}` : i === 1 ? 'Second in command (takes over if appointed)' : 'Staff officer') : f ? 'Vacant — click to appoint a general to the staff' : ''}
                />
              );
            })}
          </div>
          <div class="ap-orders">
            {STANCES.map((st) => (
              <button class={`round small ${stances.size === 1 && stances.has(st.id) ? 'on' : ''}`} onClick={() => setStance(st.id)} data-tip={`${st.label}\n${st.tip}`}>
                <Icon name={st.icon} size={15} />
              </button>
            ))}
            <span class="ap-sep" />
            <button class="round small plan-btn" disabled={!sel.length || sel.some((u) => u.transit)} onClick={() => startPlan()} data-tip={"Battle plan (K): draw a front along the enemy border for these divisions, and an objective to attack towards.\nThey take up their places along the line, preparation builds an attack bonus, and on execution the plan gives every division its orders."}>
              <Icon name="target" size={15} />
            </button>
            <button class="round small" disabled={!sel.some((u) => u.next > 0 || u.gp > 0 || (u.order && (u.order.status === 'Active' || u.order.status === 'Blocked')))} onClick={() => stopSelected()} data-tip="Stop (Z): halt at once — the march ends where they stand">
              <Icon name="stop" size={15} />
            </button>
            {sel.some((u) => u.city) && (
              <button class="round small" onClick={() => leaveTown()} data-tip="Leave the town: the garrison marches out and deploys in the province">
                <Icon name="undo" size={15} />
              </button>
            )}
            <button class="round" disabled={!sel.length} onClick={() => detach()} data-tip={"Move the selected divisions out of this force\n(they form a new corps of their own where they stand)"}>
              <Icon name="undo" size={17} />
            </button>
            <button class="round" disabled={!f || staff.length < 2} onClick={() => f && act('appointCommander', { id: f.id }, 'Command passes to the second general.')} data-tip="Appoint the second general to command (authority passes to them; the old commander stays on the staff)">
              <Icon name="medal" size={17} />
            </button>
            <button class="round danger" disabled={!sel.length} onClick={() => recall()} data-tip={"Recall: stand the selected divisions down.\nThe men return to the reserves and half the value of their equipment is recovered.\nOnly on our own soil, out of battle."}>
              <Icon name="close" size={17} />
            </button>
          </div>
          <div class="ap-bonus muted small">{f?.bonus ? `Command bonus +${f.bonus}%` : 'No commander: no command bonus'}</div>
          {new Set(sel.map((u) => (u.f > 0 ? u.f : -u.id))).size > 1 && (
            <div class="ap-group" data-tip="How the selected formations move together (they stay separate formations)">
              {GROUP_MODES.map((m) => <button class={`chip ${s.ui.groupMode === m.id ? 'on' : ''}`} onClick={() => store.set({ groupMode: m.id })} data-tip={m.tip}>{m.label}</button>)}
            </div>
          )}
        </div>
        <div class="ap-cards">
          <div class="ap-crumbs">
            {f && <button class={`crumb ${!drillDiv ? 'on' : ''}`} onClick={() => setFocus({ division: 0, brigade: -1, battalion: -1 })}>{f.name}</button>}
            {drillDiv && <><span>›</span><button class={`crumb ${focus.brigade < 0 ? 'on' : ''}`} onClick={() => setFocus({ brigade: -1, battalion: -1 })}>{drillDiv.name}</button></>}
            {drillDiv && focus.brigade >= 0 && <><span>›</span><button class={`crumb ${focus.battalion < 0 ? 'on' : ''}`} onClick={() => setFocus({ battalion: -1 })}>{drillDiv.brigades[focus.brigade]?.name}</button></>}
            {drillDiv && focus.brigade >= 0 && focus.battalion >= 0 && <><span>›</span><span class="crumb on">{battalionName(focus.battalion)}</span></>}
          </div>
          {!f && <div class="muted">Reading the order of battle…</div>}
          {f && f.level > 0 && !drillDiv && <ChildFormations f={f} />}
          {f && f.level === 0 && !drillDiv && (
            <div class="cards">
              {divs.map((d) => (
                <DivisionCardView d={d} tag={f.owner} on={chosen.has(d.id)} onClick={(e) => {
                  const next = e.shiftKey || e.ctrlKey || e.metaKey ? (chosen.has(d.id) ? s.ui.selectedUnits.filter((x) => x !== d.id) : [...s.ui.selectedUnits, d.id]) : [d.id];
                  selectUnits(next, f.id);
                }} onOpen={() => setFocus({ division: d.id, brigade: -1, battalion: -1 })} />
              ))}
            </div>
          )}
          {drillDiv && focus.brigade < 0 && (
            <div class="cards">
              {drillDiv.brigades.map((b, i) => (
                <button class="ucard" onClick={() => setFocus({ brigade: i, battalion: -1 })} data-tip={`${b.name}\n${s.cat?.armNames[b.arm] ?? b.arm}: ${b.battalions} battalions (${b.companies.reduce((a, c) => a + c, 0)} companies)\nStrength ${b.str}%\nClick for its battalions`}>
                  <UnitPicture tag={f!.owner} arm={b.arm} />
                  <div class="uc-name">{b.name}</div>
                  <div class="uc-sub">{s.cat?.armNames[b.arm] ?? b.arm} · {b.battalions} bns</div>
                  <Bar value={b.str} />
                </button>
              ))}
            </div>
          )}
          {drillDiv && focus.brigade >= 0 && focus.battalion < 0 && (
            <div class="cards">
              {Array.from({ length: drillDiv.brigades[focus.brigade]?.battalions ?? 0 }, (_, k) => {
                const b = drillDiv.brigades[focus.brigade];
                return (
                  <button class="ucard small" onClick={() => setFocus({ battalion: k })} data-tip={`${battalionName(k)}, ${b.name}\n${b.companies[k]} companies · strength ${b.batStr[k]}%\nClick for its companies`}>
                    <UnitPicture tag={f!.owner} arm={b.arm} />
                    <div class="uc-name">{battalionName(k)}</div>
                    <div class="uc-sub">{b.companies[k]} coys</div>
                    <Bar value={b.batStr[k]} />
                  </button>
                );
              })}
            </div>
          )}
          {drillDiv && focus.brigade >= 0 && focus.battalion >= 0 && (
            <div class="cards">
              {Array.from({ length: drillDiv.brigades[focus.brigade]?.companies[focus.battalion] ?? 0 }, (_, k) => {
                const b = drillDiv.brigades[focus.brigade];
                const str = Math.max(0, Math.min(100, Math.round(b.batStr[focus.battalion] + ((k * 37) % 11) - 5)));
                return (
                  <div class="ucard tiny" data-tip={`${companyName(k)} Company — ${s.cat?.armNames[b.arm] ?? b.arm}\nStrength ${str}%`}>
                    <UnitPicture tag={f!.owner} arm={b.arm} />
                    <div class="uc-name">{companyName(k)} Coy</div>
                    <Bar value={str} />
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </div>
      <div class="ac-hint">Right-click: march, attack, enter a town or embark · shift+right-click: add a waypoint · right-click our own troops: formation orders · ctrl-click or shift-drag: select several · Z: stop · K: battle plan</div>
    </div>
  );
}

const STATE_LABEL: Record<string, string> = {
  Idle: 'Standing ready', Moving: 'On the move', Embarking: 'Embarking', Embarked: 'At sea', Disembarking: 'Landing', Garrisoned: 'In garrison',
  Entrenched: 'Dug in', Encamped: 'In camp', InCombat: 'In battle', Retreating: 'Falling back', Reorganizing: 'Getting under way',
};

/** The selection's standing order: what it is, where it stands, and the waypoints still to come (× takes one out). */
function OrderLine() {
  const s = useStore();
  const sel = selectedUnitObjs().filter((u) => u.owner === s.v?.player);
  if (!sel.length) return null;
  const lead = sel.find((u) => u.order) ?? sel[0];
  const o = lead.order;
  const live = o && (o.status === 'Active' || o.status === 'Blocked' || o.status === 'Queued');
  const state = STATE_LABEL[lead.state ?? 'Idle'] ?? '';
  return (
    <div class={`ap-order ${o?.status === 'Blocked' ? 'blocked' : o?.status === 'Failed' ? 'failed' : ''}`}>
      <span class="ao-state">{state}</span>
      {o && live && <span class="ao-desc">{o.desc ?? o.type}</span>}
      {o?.status === 'Blocked' && <span class="ao-why">halted — {o.reason}</span>}
      {o?.status === 'Failed' && <span class="ao-why">order abandoned — {o.reason}</span>}
      {o && live && o.route.length > 0 && (
        <span class="ao-route">
          {o.route.map(([prov, , , city], i) => (
            <span class="ao-wp" data-tip={`Waypoint ${i + 1}: ${city ? 'the town of ' : ''}${provName(prov)}\nClick × to take it out`}>
              {i + 1}. {provName(prov)}
              <button onClick={() => removeWaypoint(i)} aria-label="Remove waypoint">×</button>
            </span>
          ))}
        </span>
      )}
      {o && live && <button class="ao-clear" onClick={() => stopSelected()} data-tip="Clear the route and stop">Clear route</button>}
    </div>
  );
}

/** The battle plans the selection serves: name, state and a button to open the plan. */
function PlanLine() {
  const s = useStore();
  const v = s.v!;
  const sel = selectedUnitObjs().filter((u) => u.owner === v.player && u.plan);
  const ids = [...new Set(sel.map((u) => u.plan!))];
  if (!ids.length) return null;
  return (
    <div class="ap-plan">
      {ids.map((id) => {
        const p = v.plans?.find((x) => x.id === id);
        if (!p) return null;
        const n = sel.filter((u) => u.plan === id).length;
        const manual = p.units.filter((x) => x.manual && sel.some((u) => u.id === x.id)).length;
        return (
          <button class="ap-plan-chip" onClick={() => openPlan(id)} data-tip={`${p.name}: ${p.status.toLowerCase()}, readiness ${Math.round(p.readiness * 100)}%\n${plural(n, 'selected division')} in it${manual ? `, ${manual} under manual orders` : ''}\nClick to open the plan`}>
            <Icon name="target" size={13} /> {p.name} <i>{p.status}</i>
          </button>
        );
      })}
    </div>
  );
}

function battalionName(k: number) {
  return ['I', 'II', 'III', 'IV', 'V', 'VI'][k] + ' Bn';
}
function companyName(k: number) {
  return ['A', 'B', 'C', 'D', 'E', 'F'][k];
}

function UnitPicture({ tag, arm }: { tag: string; arm: string }) {
  const url = armImage(tag, arm);
  return <div class="uc-pic">{url ? <img src={url} alt="" /> : <span dangerouslySetInnerHTML={{ __html: natoSvg(arm === 'motinf' ? 'mot' : arm === 'hart' ? 'art' : arm) }} />}</div>;
}

function DivisionCardView({ d, tag, on, onClick, onOpen }: { d: DivisionCard; tag: string; on: boolean; onClick: (e: MouseEvent) => void; onOpen: () => void }) {
  const s = store;
  return (
    <div class={`ucard ${on ? 'on' : ''}`} onClick={onClick} onDblClick={onOpen}
      data-tip={`${d.name}\n${s.cat?.units.find((u) => u.id === d.type)?.name ?? d.type} · ${men(d.men)} men\nStrength ${d.str}% · organisation ${d.org}% · supply ${Math.round(d.sup * 100)}% · experience ${Math.round(d.exp * 100)}%\n${d.brigades.length} brigades/regiments: ${d.brigades.map((b) => s.cat?.armNames[b.arm] ?? b.arm).join(', ')}\n${status(d)}\nClick to select (shift adds) · double-click for its brigades`}>
      <UnitPicture tag={tag} arm={d.type} />
      <span class="uc-nato" dangerouslySetInnerHTML={{ __html: natoSvg(d.type) }} />
      <div class="uc-name">{d.name}</div>
      <div class="uc-bars">
        <Bar value={d.str} />
        <span class="org"><i style={{ width: `${d.org}%` }} /></span>
      </div>
      <div class={`uc-status s-${d.battle ? 'battle' : d.stance.toLowerCase()}`}>{status(d)}</div>
      <button class="uc-open" onClick={(e) => { e.stopPropagation(); onOpen(); }} aria-label="Open">›</button>
    </div>
  );
}

function ChildFormations({ f }: { f: FormationDetail }) {
  const v = store.v!;
  return (
    <div class="cards">
      {(f.children ?? []).map((c) => {
        const l = leaderOf(c.cmd);
        const ids = v.units.filter((u) => u.f === c.id).map((u) => u.id);
        return (
          <button class="ucard" onClick={() => { if (ids.length) selectUnits(ids, c.id); store.set({ armyFocus: { formation: c.id, division: 0, brigade: -1, battalion: -1 } }); }}
            data-tip={`${c.name}\n${plural(c.divs, 'division')}${l ? `\nCommanded by ${l.name} (${l.traitName})` : '\nNo commander'}\nClick to open`}>
            <div class="uc-pic">{l ? <img src={portraitUrl(l.id, l.tag || f.owner, { year: v.date.y })} alt="" /> : <Icon name="army" size={28} />}</div>
            <div class="uc-name">{c.name}</div>
            <div class="uc-sub">{s(c.level)} · {plural(c.divs, 'div.')}</div>
          </button>
        );
      })}
    </div>
  );
  function s(level: number) { return levelText(store.cat?.levels[level] ?? ''); }
}

async function detach() {
  const ids = store.ui.selectedUnits;
  const res = await tryCall<{ formation: number; view: Update }>('detach', { units: ids });
  if (!res.ok) { store.toast(res.error ?? 'Cannot detach', 'bad'); return; }
  applyUpdate(res.data.view);
  store.set({ armyFocus: { formation: res.data.formation, division: 0, brigade: -1, battalion: -1 } });
  store.toast('The divisions form a new corps.', 'info');
}

async function recall() {
  const ids = store.ui.selectedUnits;
  if (!confirm(`Stand down ${plural(ids.length, 'division')}? The men return to the reserves.`)) return;
  const res = await tryCall<{ refund: number; view: Update }>('recall', { units: ids });
  if (!res.ok) { store.toast(res.error ?? 'Cannot recall them', 'bad'); return; }
  applyUpdate(res.data.view);
  store.set({ selectedUnits: [] });
  store.toast(`Stood down. ${money(res.data.refund)} of equipment recovered.`, 'good');
}

/** A menu of free generals to put on this formation's staff. */
async function openAddGeneral(f: FormationDetail) {
  const free = (f.free ?? []).filter((x) => x.leader);
  if (!free.length) { store.toast('No free generals — hire one in the Government panel.', 'bad'); return; }
  store.set({
    menu: {
      x: window.innerWidth / 2 - 120, y: window.innerHeight - 330, title: `Appoint to the staff of the ${f.name}`,
      items: free.map((x) => ({
        label: `${x.leader!.name} ${'★'.repeat(Math.max(1, x.leader!.skill))}`,
        hint: `${x.leader!.traitName}${x.on ? ` — now with ${x.on}` : ''}`,
        run: () => act('addCommander', { id: f.id, general: x.leader!.id, lead: f.staff.length === 0 }, `${x.leader!.name} joins the staff.`),
      })),
    },
  });
}

/** Foreign troops: what can be seen of them. */
function ForeignForce() {
  const s = useStore();
  const v = s.v!;
  const sel = selectedUnitObjs();
  const owner = v.nations[sel[0].owner];
  const f = sel[0].f ? v.formations?.find((x) => x.id === sel[0].f) : undefined;
  const cmd = f?.cmd ? v.leaders?.[f.cmd] : null;
  return (
    <div class="card-panel army-panel foreign">
      <button class="cp-close" onClick={() => deselectUnits()} aria-label="Close"><Icon name="close" size={15} /></button>
      <div class="ap-head" style={{ '--nation': owner?.color ?? '#777' } as any}>
        <img class="pc-flag" src={flagURL(owner?.flag ?? '', 66, 44)} alt="" />
        <div class="pc-titles">
          <div class="pc-name">{f?.name ?? plural(sel.length, 'division')}</div>
          <div class="pc-sub">{owner?.name} · {provName(sel[0].prov)}{cmd ? ` · ${cmd.name}` : ''}</div>
        </div>
      </div>
      <div class="cards">
        {sel.map((u) => (
          <div class="ucard" data-tip={`${u.name}\nStrength ${Math.round(u.str)}%`}>
            <UnitPicture tag={u.owner} arm={u.type} />
            <div class="uc-name">{u.name}</div>
            <Bar value={u.str} />
          </div>
        ))}
      </div>
      <button class="btn small ghost" onClick={() => focusProvince(sel[0].prov, 12)}><Icon name="locate" size={14} /> Centre</button>
    </div>
  );
}

export async function recallRefreshed() {
  applyUpdate(await call<Update>('lite'));
}
