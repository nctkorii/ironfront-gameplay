// Battle plans: the bar shown while a front is drawn (top centre), and the plan panel (bottom centre, in the army
// panel's place) — the plan's state, its readiness, its front and objective, the commands, and for every division
// what it is doing and why, as the engine decided it (the same code gives the orders and writes the reasons).
import { store, useStore, provName } from '../app/store';
import { cancelPlanDraft, closePlan, confirmPlanDraft, focusProvince, planAssign, planCommand, planRemove, planReturn, planSetEnemy, planSetLanding, planSetMode, planStopUnit, selectUnits, startPlan } from '../app/controller';
import type { PlanTask, PlanUnitView, PlanView } from '../types';
import { Icon } from './icons';
import { Bar } from './common';
import { plural } from './fmt';

const STATUS_LABEL: Record<PlanView['status'], string> = { Preparing: 'Preparing', Executing: 'Executing', Paused: 'Paused', Completed: 'Objective taken', FallingBack: 'Falling back' };
const STATUS_TIP: Record<PlanView['status'], string> = {
  Preparing: 'Preparing: the divisions move up to their places along the front and wait there. Readiness builds while they stand in place, supplied.\nNo attacks until the plan is executed.',
  Executing: 'Executing: each division attacks the enemy province in front of it when it is fit to (supplied, organisation 50% or more), together with the rest of the line; the front moves on as provinces fall.',
  Paused: 'Paused: no new attacks. Battles already joined are fought out; divisions on the way to the line finish their march. Readiness builds again meanwhile.',
  Completed: 'The objective is taken: the divisions hold the new line. Set a new objective to go on.',
  FallingBack: 'Falling back: attacks are called off and every division retires to its place on the fallback line, to dig in there. "Back to the front" prepares the plan again.',
};

/** Each task: a short label, an icon and a tone for the list. */
const TASK: Record<PlanTask, { label: string; icon: string; tone: string }> = {
  Unassigned: { label: 'Waiting for a place', icon: 'info', tone: '' },
  ToPosition: { label: 'Moving up', icon: 'march', tone: 'move' },
  InPosition: { label: 'In position', icon: 'check', tone: 'ok' },
  Advancing: { label: 'Advancing', icon: 'next', tone: 'attack' },
  Attacking: { label: 'Attacking', icon: 'target', tone: 'attack' },
  Fighting: { label: 'In battle', icon: 'battle', tone: 'attack' },
  Defending: { label: 'Defending', icon: 'fort', tone: 'attack' },
  Recovering: { label: 'Recovering', icon: 'rest', tone: 'warn' },
  NoSupply: { label: 'Out of supply', icon: 'goods', tone: 'bad' },
  Blocked: { label: 'Blocked', icon: 'stop', tone: 'bad' },
  NoTarget: { label: 'No target', icon: 'info', tone: '' },
  Manual: { label: 'Manual orders', icon: 'flag', tone: 'manual' },
  Retreating: { label: 'Falling back', icon: 'undo', tone: 'warn' },
  AtSea: { label: 'At sea', icon: 'ship', tone: 'move' },
  Holding: { label: 'Holding', icon: 'trench', tone: 'ok' },
  Stalled: { label: 'Attack stalled', icon: 'stop', tone: 'bad' },
  Waiting: { label: 'Ready, waiting', icon: 'reserve', tone: 'warn' },
  Embarking: { label: 'Embarking', icon: 'ship', tone: 'move' },
  Landing: { label: 'Landing', icon: 'battle', tone: 'attack' },
  DugIn: { label: 'Dug in', icon: 'trench', tone: 'ok' },
};

/** A list of provinces, each a link to it on the map. */
function Provs({ ids, sep = ', ' }: { ids: number[]; sep?: string }) {
  return <>{ids.map((x, i) => <><button class="linkish" onClick={() => focusProvince(x)}>{provName(x)}</button>{i < ids.length - 1 ? sep : ''}</>)}</>;
}

/** While a plan is being drawn: what to do, what the engine makes of it, confirm or cancel. */
export function PlanBar() {
  const s = useStore();
  const d = s.ui.planDraft;
  if (!d) return null;
  const plan = d.edit ? s.v?.plans?.find((p) => p.id === d.edit) : undefined;
  const shown = d.enemy ? d.shown : d.front;
  const fb = d.mode === 'fallback';
  const enemyName = d.enemies.find((e) => e.tag === d.enemy)?.name;
  const hasFront = d.front.length > 0 || !!d.enemy;
  return (
    <div class="plan-bar card-panel" role="dialog" aria-label="Battle plan">
      <div class="pb-title">
        <Icon name="target" size={16} />
        <b>{plan ? `Redraw: ${plan.name}` : 'New battle plan'}</b>
        <span class="muted">{plural(d.units.length, 'division')}</span>
      </div>
      <div class="pb-kinds" role="group" aria-label="Kind of front">
        <button class={`chip ${!d.enemy && !d.landing ? 'on' : ''}`} onClick={() => { if (d.enemy) planSetEnemy(d.enemy); else if (d.landing) planSetLanding(false); }} data-tip="Draw the front by hand: click enemy provinces along the border">Drawn front</button>
        {d.enemies.map((e) => (
          <button class={`chip ${d.enemy === e.tag ? 'on' : ''}`} onClick={() => planSetEnemy(e.tag)} data-tip={`The whole border with ${e.name} (${plural(e.count, 'province')} now): the front follows the border wherever it runs, and each division keeps to the theatre it stands in`}>
            Whole border: {e.name}
          </button>
        ))}
        <button class={`chip ${d.landing ? 'on' : ''}`} onClick={() => planSetLanding(!d.landing)} data-tip="A landing: choose enemy coast; the divisions embark at a harbour of ours, cross by sea (troopships needed) and take the shore, then go on overland">
          <Icon name="ship" size={12} /> Landing
        </button>
      </div>
      <ol class="pb-steps">
        <li class={hasFront ? 'done' : fb ? '' : 'now'}>
          <b>{d.landing ? 'Shore' : 'Front'}</b>{' '}
          {d.enemy ? <><span>— the whole border with {enemyName}:</span> <span class="pb-val">{shown.length ? plural(shown.length, 'province') : '…'}</span></>
            : d.landing ? <><span>— click the enemy coast to land on (lit amber).</span>{' '}<span class="pb-val">{shown.length ? <><Provs ids={shown} />{d.port ? <><span> · embarking at </span><Provs ids={[d.port]} /></> : ''}</> : 'none yet'}</span></>
            : <><span>— click enemy provinces along the border (lit amber); shift-drag paints.</span>{' '}<span class="pb-val">{shown.length ? <Provs ids={shown} /> : 'none yet'}</span></>}
        </li>
        <li class={d.objectives.length ? 'done' : hasFront && !fb ? 'now' : ''}>
          <b>Objectives</b> — right-click the province to take; shift+right-click adds the next one after it (optional: without one the divisions hold the line).{' '}
          <span class="pb-val">{d.objectives.length ? <Provs ids={d.objectives} sep=" → " /> : 'none'}</span>
        </li>
        <li class={d.fallback.length ? 'done' : fb ? 'now' : ''}>
          <b>Fallback line</b> — optional: provinces of ours to retire to and dig in on.{' '}
          <button class={`btn tiny ${fb ? '' : 'ghost'}`} onClick={() => planSetMode(fb ? 'front' : 'fallback')} data-tip={fb ? 'Back to drawing the front' : 'Draw the fallback line: click provinces of ours'}>
            {fb ? 'Done' : 'Draw'}
          </button>{' '}
          <span class="pb-val">{d.fallback.length ? <Provs ids={d.fallback} /> : 'none'}</span>
        </li>
      </ol>
      {d.error ? <div class="pb-error">{d.error}</div> : hasFront && (
        <div class="pb-ok">{d.objectives.length && d.axis.length ? <><span>Axis of attack:</span> <Provs ids={d.axis} sep=" → " />{d.legs.length ? <span> · then {d.legs.map((l) => provName(l[l.length - 1])).join(' → ')}</span> : ''}</> : d.enemy ? `A front along the whole border, to be held` : `A ${shown.length}-province front, to be held`}</div>
      )}
      <div class="pb-actions">
        <button class="btn small" disabled={!hasFront || !!d.error} onClick={() => confirmPlanDraft()} data-tip="Make the plan (Enter): the divisions move up to their places along the front">
          <Icon name="check" size={14} /> {plan ? 'Save' : 'Confirm'} <kbd>Enter</kbd>
        </button>
        <button class="btn small ghost" disabled={!hasFront && !d.objectives.length && !d.fallback.length} onClick={() => store.set({ planDraft: { ...d, front: [], enemy: null, objectives: [], fallback: [], axis: [], legs: [], shown: [], port: 0, error: null, mode: 'front' } })} data-tip="Start the drawing again">Clear</button>
        <button class="btn small ghost" onClick={() => cancelPlanDraft()} data-tip="Leave the drawing mode without making a plan (Esc)">Cancel <kbd>Esc</kbd></button>
      </div>
    </div>
  );
}

function pct(x: number) {
  return `${Math.round(x * 100)}%`;
}

/** The plan open in the plan panel. */
export function PlanPanel() {
  const s = useStore();
  const v = s.v!;
  const p = v.plans?.find((x) => x.id === s.ui.planOpen);
  if (!p || s.ui.planDraft) return null;
  const byId = new Map(v.units.map((u) => [u.id, u]));
  const counts = new Map<PlanTask, number>();
  for (const u of p.units) counts.set(u.task, (counts.get(u.task) ?? 0) + 1);
  const sel = new Set(s.ui.selectedUnits);
  const free = s.ui.selectedUnits.filter((id) => byId.get(id)?.owner === v.player && byId.get(id)?.plan !== p.id);
  const running = p.status === 'Executing';
  const back = p.status === 'FallingBack';
  const prepDays = Math.ceil(14 / (p.speed || 1));
  const enemyName = p.enemy ? v.nations[p.enemy]?.name ?? p.enemy : null;
  const ahead = p.axis.map((x, i) => ({ x, f: p.forecast?.[i] })).filter((a) => a.f != null && v.prov[a.x]?.[1] !== v.player);
  const readyTip = [
    `Readiness ${pct(p.readiness)}: it builds while the divisions stand supplied in their places (full in ${plural(prepDays, 'day')}) and wears off as the offensive advances.`,
    `Attack bonus for every division of the plan: +${pct(p.bonus)} (up to +${pct(p.cap)} at full readiness); on defence ${p.fullDefence ? 'the same' : 'half'}.`,
    ...(p.planning ?? []),
  ].join('\n');
  return (
    <div class="card-panel army-panel plan-panel">
      <button class="cp-close" onClick={() => closePlan()} aria-label="Close" data-tip="Close the plan (it carries on)">
        <Icon name="close" size={15} />
      </button>
      <div class="pp-head">
        <Icon name="target" size={20} />
        <div class="pp-titles">
          <div class="pp-name">{p.name}</div>
          <div class="pp-sub">
            <span class={`pp-status s-${p.status.toLowerCase()}`} data-tip={STATUS_TIP[p.status]}>{STATUS_LABEL[p.status]}</span>
            {' · '}{plural(p.units.length, 'division')}
            {p.taken > 0 && ` · ${plural(p.taken, 'province')} taken`}
          </div>
        </div>
        <div class="pp-ready" data-tip={readyTip}>
          <span>Readiness {pct(p.readiness)} · attack +{pct(p.bonus)}</span>
          <Bar value={p.readiness * 100} tone="var(--brass-2)" />
        </div>
      </div>
      <div class="pp-cmds">
        {running ? (
          <button class="btn small" onClick={() => planCommand(p.id, 'pause')} data-tip="Pause: no new attacks (battles already joined are fought out)"><Icon name="pause" size={14} /> Pause</button>
        ) : back ? (
          <button class="btn small" onClick={() => planCommand(p.id, 'front')} data-tip="Back to the front: the divisions leave the fallback line and take up their places along the front again (the plan is prepared again)"><Icon name="next" size={14} /> Back to the front</button>
        ) : (
          <button class="btn small" disabled={p.status === 'Completed' || !p.objective || !p.units.length} onClick={() => planCommand(p.id, p.status === 'Paused' ? 'resume' : 'execute')}
            data-tip={!p.objective ? 'Set an objective first: a plan with no objective holds the line' : p.status === 'Completed' ? 'The objective is taken: set a new one' : `Execute: the divisions attack towards the objective (readiness ${pct(p.readiness)}, attack +${pct(p.bonus)})`}>
            <Icon name="play" size={14} /> {p.status === 'Paused' ? 'Resume' : 'Execute'}
          </button>
        )}
        {!back && (
          <button class="btn small ghost" disabled={!p.fallback?.length} onClick={() => planCommand(p.id, 'fallback')}
            data-tip={p.fallback?.length ? 'Fall back: call off the attacks; every division retires to its place on the fallback line and digs in there' : 'Draw a fallback line first (Edit)'}>
            <Icon name="undo" size={14} /> Fall back
          </button>
        )}
        <button class="btn small ghost" onClick={() => startPlan(p.id)} data-tip="Redraw the front, the objectives or the fallback line (the divisions keep their plan)"><Icon name="line" size={14} /> Edit</button>
        <button class="btn small ghost" disabled={!free.length} onClick={() => planAssign(p.id, free)}
          data-tip={free.length ? `Assign the ${plural(free.length, 'selected division')} to this plan (out of any other)` : 'Select divisions on the map to assign them to this plan'}>
          <Icon name="plus" size={14} /> Assign selected
        </button>
        <button class="btn small ghost" onClick={() => selectUnits(p.units.map((u) => u.id))} data-tip="Select every division of the plan"><Icon name="army" size={14} /> Select all</button>
        <button class="btn small danger" onClick={() => { if (confirm(`Cancel ${p.name}? Its divisions keep their current orders and are free again.`)) planCommand(p.id, 'cancel'); }} data-tip="Cancel the plan: its divisions keep their current orders and are free again">
          <Icon name="close" size={14} /> Cancel plan
        </button>
      </div>
      <div class="pp-body">
        <div class="pp-side">
          <div class="pp-field" data-tip={p.enemy ? 'The front: the whole border with this nation. It follows the border wherever it runs; each division keeps to the theatre it stands in.' : p.landing ? 'The front: the enemy coast to be taken from the sea. Once a beachhead is ours the offensive goes on overland.' : 'The front: the enemy provinces along the border that the plan\'s divisions face. It moves with the fighting.'}>
            <span class="pp-k">{p.landing ? 'Landing' : 'Front'}</span>
            <span class="pp-v">
              {p.enemy && <span>Whole border with {enemyName}:</span>}
              {p.front.length ? <Provs ids={p.front} /> : <i>none left</i>}
              {p.landing && p.port > 0 && <><span>· embarking at</span> <Provs ids={[p.port]} /></>}
            </span>
          </div>
          <div class="pp-field" data-tip="The provinces the offensive is to take, in turn. The arrows on the map are the axes of attack.">
            <span class="pp-k">Objective</span>
            <span class="pp-v">{p.objective ? <Provs ids={[p.objective, ...(p.next ?? [])]} sep=" → " /> : <i>none: holding the line</i>}</span>
          </div>
          {p.fallback?.length > 0 && (
            <div class="pp-field" data-tip="The fallback line: provinces of ours to retire to and dig in on (Fall back).">
              <span class="pp-k">Fallback</span>
              <span class="pp-v"><Provs ids={p.fallback} /></span>
            </div>
          )}
          {p.oddsAt > 0 && !back && p.status !== 'Completed' && (
            <div class="pp-field" data-tip="The engine's own estimate for the next attack at the spearhead (the divisions facing the province nearest the objective, with the planning bonus): attack ÷ defence. Below 0.8× the plan calls an attack risky — it warns, and attacks anyway.">
              <span class="pp-k">Spearhead</span>
              <span class="pp-v"><Provs ids={[p.oddsAt]} />{' '}{p.odds > 0 ? <b class={`pp-odds ${p.odds >= 1.5 ? 'good' : p.odds >= 0.8 ? 'fair' : 'bad'}`}>{p.odds.toFixed(2)}×</b> : <b class="pp-odds good">open</b>}</span>
            </div>
          )}
          {ahead.length > 0 && (
            <div class="pp-field" data-tip="The supply to expect along the axis once it is taken (the engine's supply network, with the axis counted as ours and its railways not yet converted). Below 30% a division goes out of supply.">
              <span class="pp-k">Supply ahead</span>
              <span class="pp-v pp-fc">{ahead.map((a) => <span class={a.f! < 0.3 ? 'bad' : a.f! < 0.6 ? 'fair' : 'good'}><span>{provName(a.x)}</span> {pct(a.f!)}</span>)}</span>
            </div>
          )}
          {p.warnings?.length > 0 && <div class="pp-warn">{p.warnings.map((w) => <div><Icon name="stop" size={11} /> <span>{w}</span></div>)}</div>}
          {p.note && <div class="pp-note">{p.note}</div>}
          <div class="pp-counts">
            {[...counts.entries()].map(([t, n]) => <span class={`pp-chip t-${TASK[t].tone}`} data-tip={TASK[t].label}><Icon name={TASK[t].icon} size={11} /> {n} {TASK[t].label.toLowerCase()}</span>)}
          </div>
        </div>
        <div class="pp-units" role="table" aria-label="Divisions of the plan">
          {p.units.map((pu) => <PlanUnitRow plan={p} pu={pu} name={byId.get(pu.id)?.name ?? `#${pu.id}`} on={sel.has(pu.id)} org={byId.get(pu.id)?.org} sup={byId.get(pu.id)?.sup} today={v.day} />)}
          {!p.units.length && <div class="muted">No divisions: select some and assign them to the plan.</div>}
        </div>
      </div>
      <div class="ac-hint">K: new plan for the selection · click a division to select it · Stop takes it under your orders · Return gives it back to the plan · the plan warns about risky attacks but makes them</div>
    </div>
  );
}

function PlanUnitRow({ plan, pu, name, on, org, sup, today }: { plan: PlanView; pu: PlanUnitView; name: string; on: boolean; org?: number; sup?: number; today: number }) {
  const t = TASK[pu.task] ?? TASK.Unassigned;
  const ago = pu.lastDay >= 0 ? today - pu.lastDay : -1;
  const lastTone = pu.last?.startsWith('Took ') ? 'ok' : pu.last?.startsWith('The attack on ') ? 'bad' : '';
  return (
    <div class={`pp-row t-${t.tone} ${on ? 'on' : ''} ${pu.risky ? 'risky' : ''}`} role="row">
      <span class="pp-task" data-tip={t.label}><Icon name={t.icon} size={14} /></span>
      <button class="pp-unit" onClick={() => selectUnits([pu.id])} data-tip={`${name}\nOrganisation ${org ?? '?'}% · supply ${sup != null ? Math.round(sup * 100) : '?'}%\nClick to select it`}>
        <b>{name}</b>
        <span class="pp-tgt">{pu.target ? `→ ${provName(pu.target)}` : pu.stage && plan.status === 'FallingBack' ? `→ ${provName(pu.stage)}` : ''}</span>
      </button>
      <span class="pp-why" role="cell">
        <span class={`pp-lbl t-${t.tone}`}>{t.label}{pu.risky ? ' — risky' : ''}</span> {pu.reason}
        {pu.last && ago >= 0 && ago <= 60 && <span class={`pp-last t-${lastTone}`} data-tip="How its last battle ended, and why: the engine's reason, its own estimate before the attack, the casualties on each side and what told against us">{`${ago === 0 ? 'Today' : ago === 1 ? 'Yesterday' : `${ago} days ago`}: ${pu.last}`}</span>}
      </span>
      <span class="pp-acts">
        {pu.manual ? (
          <button class="btn tiny" onClick={() => planReturn([pu.id])} data-tip="Return it to the plan: the plan gives it its orders again">Return</button>
        ) : (
          <button class="btn tiny ghost" onClick={() => planStopUnit(pu.id)} data-tip="Stop it and take it under your own orders (manual override): the plan leaves it alone until you return it">Stop</button>
        )}
        <button class="btn tiny ghost" onClick={() => planRemove(plan.id, [pu.id])} data-tip="Take it out of the plan (its current orders stand)" aria-label="Remove from the plan">×</button>
      </span>
    </div>
  );
}
