// The intelligence service. Left: our agents — where they are, what position they hold in the target's institutions,
// their networks and missions — and the candidates we could recruit. Right: the dossier of the agent selected:
// traits, cover, loyalty, and the orders: deploy to a country, missions with their duration and risk, recall.
import { useEffect, useState } from 'preact/hooks';
import { store, useStore, provName } from '../../app/store';
import { tryCall } from '../../engine';
import type { SpiesView, SpyView, Tag } from '../../types';
import { flagURL } from '../flags';
import { Icon } from '../icons';
import { money, plural } from '../fmt';
import { Bar, Empty, PanelShell, Section, useCall } from '../common';
import { portraitUrl } from '../portrait';

const STATUS: Record<string, string> = {
  Training: 'In training', Travelling: 'Travelling', Infiltrating: 'Seeking a post', Active: 'In place', Expelled: 'Lying low', Captured: 'Captured', Dead: 'Dead', Retired: 'Retired',
};
const SPECIALTY: Record<string, string> = { military: 'Military', political: 'Political', industrial: 'Industrial', counterintelligence: 'Counter-intelligence' };
const CI_LEVELS = ['None', 'Routine', 'Vigilant', 'Relentless'];

function riskTone(p: number) {
  return p < 10 ? 'good' : p < 25 ? 'even' : 'bad';
}

export function SpiesPanel() {
  const s = useStore();
  const v = s.v!;
  const [data, setData] = useState<SpiesView | null>(null);
  const [selId, setSel] = useState(0);
  const [target, setTarget] = useState<Tag>('');
  const [sabProv, setSabProv] = useState(0);
  const loaded = useCall<SpiesView>('spies', {}, [v.day]);
  useEffect(() => setData(null), [loaded]);
  const d = data ?? loaded;
  if (!d) return <PanelShell title="Intelligence" icon="locate" wide>Opening the files…</PanelShell>;
  const run = async (method: string, args: object, ok?: string) => {
    const res = await tryCall<SpiesView>(method, args);
    if (!res.ok) { store.toast(res.error ?? 'That cannot be done.', 'bad'); return; }
    setData(res.data);
    if (ok) store.toast(ok, 'good');
    store.bump();
  };
  const view = d;
  const cur = view.agents.find((a) => a.id === selId) ?? view.agents[0];
  return (
    <PanelShell title="Intelligence Service" icon="locate" wide sub={`${view.agents.length}/${view.max} agents · ${money(view.upkeep)} a month`}>
      <div class="spy-layout">
        <div class="spy-roster">
          <Section title="Our agents" extra={<span class="muted small">{view.agents.length} of {view.max}</span>}>
            {!view.agents.length && <Empty>No agents. Recruit one from the candidates below.</Empty>}
            {view.agents.map((a) => (
              <button class={`spy-row ${cur?.id === a.id ? 'on' : ''}`} onClick={() => setSel(a.id)}>
                <img class="spy-face" src={portraitUrl('spy:' + a.id + a.name, v.player!, { civil: true })} alt="" />
                <div class="spy-mid">
                  <div class="spy-name">“{a.codename}” <span class="muted">{a.name}</span></div>
                  <div class="spy-sub">
                    {a.target ? <><img class="flag xs" src={flagURL(v.nations[a.target]?.flag ?? '')} alt="" /> {v.nations[a.target]?.name}</> : 'At home'}
                    {' · '}{STATUS[a.status] ?? a.status}{a.position ? ` · ${a.position}` : ''}
                  </div>
                  {a.mission !== 'None' && a.total > 0 && <Bar value={a.total - a.days} max={a.total} tone="var(--brass)" />}
                </div>
                <div class="spy-right">
                  <span class="spy-level" data-tip="Seniority of the post (1 junior … 3 the inner circle)">{'◆'.repeat(a.level)}{'◇'.repeat(3 - a.level)}</span>
                  <span class="muted small" data-tip="Informants in the agent's network">{a.network} inf.</span>
                </div>
              </button>
            ))}
          </Section>
          <Section title="Candidates" extra={<span class="muted small">a new list each month</span>}>
            {view.pool.map((c, i) => (
              <div class="spy-cand">
                <img class="spy-face" src={portraitUrl('cand:' + c.name + c.codename, v.player!, { civil: true })} alt="" />
                <div class="spy-mid">
                  <div class="spy-name">{c.name} <span class="muted">— {SPECIALTY[c.specialty]}</span></div>
                  <div class="spy-sub">Skill {c.skill}/10 · loyalty {c.loyalty} · cover: {c.cover} ({c.coverQ})</div>
                  <div class="spy-traits">{c.traits.map((t) => <span class="trait" data-tip={s.cat?.spyTraits[t]?.desc}>{s.cat?.spyTraits[t]?.name ?? t}</span>)}</div>
                </div>
                <button class="btn small" disabled={view.agents.length >= view.max || view.treasury < c.cost} onClick={() => run('recruitSpy', { index: i }, `${c.name} begins training (${c.days} days).`)} data-tip={`Recruit for ${money(c.cost)}; training ${c.days} days`}>
                  Recruit {money(c.cost)}
                </button>
              </div>
            ))}
          </Section>
          <Section title="Counter-intelligence at home">
            <div class="ci-row">
              {CI_LEVELS.map((l, i) => <button class={`chip ${view.counterIntel === i ? 'on' : ''}`} onClick={() => run('counterIntel', { level: i })}>{l}</button>)}
              <span class="muted small" data-tip="How hard foreign agents find it to work in our country">Security ×{view.security.toFixed(2)}</span>
            </div>
          </Section>
          {view.lost.length > 0 && (
            <Section title="Lost">
              {view.lost.map((a) => <div class="muted small">“{a.codename}” ({a.name}) — {STATUS[a.status]}{a.target ? ` in ${v.nations[a.target]?.name}` : ''}</div>)}
            </Section>
          )}
        </div>
        <div class="spy-dossier">
          {!cur && <Empty>Select an agent.</Empty>}
          {cur && <Dossier a={cur} view={view} target={target} setTarget={setTarget} sabProv={sabProv} setSabProv={setSabProv} run={run} />}
        </div>
      </div>
    </PanelShell>
  );
}

function Dossier({ a, view, target, setTarget, sabProv, setSabProv, run }: { a: SpyView; view: SpiesView; target: Tag; setTarget: (t: Tag) => void; sabProv: number; setSabProv: (p: number) => void; run: (m: string, args: object, ok?: string) => void }) {
  const s = useStore();
  const v = s.v!;
  const missions = s.cat?.spyMissions ?? {};
  const tgtProvs = a.target ? v.prov.map((r, id) => (r && r[1] === a.target ? id : 0)).filter(Boolean) : [];
  return (
    <div class="dossier-card">
      <div class="dc-head">
        <img class="spy-face big" src={portraitUrl('spy:' + a.id + a.name, v.player!, { civil: true })} alt="" />
        <div>
          <div class="dc-code">“{a.codename}”</div>
          <div class="dc-name">{a.name}</div>
          <div class="muted small">{SPECIALTY[a.specialty]} · skill {a.skill}/10 · {plural(Math.round(a.exp), 'mission')} done</div>
        </div>
      </div>
      <div class="dc-grid">
        <div class="kv"><span>Loyalty</span><b class={a.loyalty < 40 ? 'bad' : ''}>{a.loyalty}</b></div>
        <div class="kv"><span>Cover</span><b>{a.cover} ({a.coverQ})</b></div>
        <div class="kv"><span>Status</span><b>{STATUS[a.status]}{a.status === 'Training' || a.status === 'Travelling' || a.status === 'Expelled' ? ` (${Math.ceil(a.days)}d)` : ''}</b></div>
        <div class="kv"><span>Network</span><b>{a.network} informants</b></div>
        {a.position && <div class="kv wide"><span>Post</span><b>{a.position}</b></div>}
        {a.target && <div class="kv"><span>Risk of discovery</span><b class={riskTone(a.risk * 30)}>{a.risk.toFixed(2)}%/day</b></div>}
      </div>
      <div class="spy-traits">{a.traits.map((t) => <span class="trait" data-tip={s.cat?.spyTraits[t]?.desc}>{s.cat?.spyTraits[t]?.name ?? t}</span>)}</div>
      {(a.status === 'Active' || a.status === 'Expelled') && (
        <div class="dc-sec">
          <div class="dc-title">Deploy</div>
          <div class="deploy-row">
            <select class="select" value={target} onChange={(e) => setTarget((e.target as HTMLSelectElement).value)}>
              <option value="">— choose a country —</option>
              <option value={v.player!}>Home (counter-intelligence)</option>
              {view.targets.map((t) => <option value={t.tag}>{v.nations[t.tag]?.name}{t.enemy ? ' ⚔' : ''} — security ×{t.security.toFixed(1)}{t.net ? `, network ${t.net}` : ''}</option>)}
            </select>
            <button class="btn small" disabled={!target} onClick={() => run('deploySpy', { id: a.id, target: target === v.player ? null : target }, target === v.player ? 'The agent turns to counter-intelligence.' : `“${a.codename}” leaves for ${v.nations[target]?.name}.`)}>Send</button>
          </div>
        </div>
      )}
      {a.status === 'Active' && (
        <div class="dc-sec">
          <div class="dc-title">Missions {a.mission !== 'None' && <span class="muted">— now: {missions[a.mission]?.name ?? a.mission}{a.total > 0 ? ` (${Math.ceil(a.days)} of ${Math.round(a.total)} days left)` : ''}</span>}</div>
          {!a.target && (
            <>
              <button class="mission" onClick={() => run('spyMission', { id: a.id, mission: 'CounterIntel' })} data-tip={missions.CounterIntel?.desc}><b>{missions.CounterIntel?.name}</b><span>ongoing</span></button>
              <button class="mission" onClick={() => run('spyMission', { id: a.id, mission: 'HuntSpies' }, 'The hunt for foreign agents begins.')} data-tip={missions.HuntSpies?.desc}><b>{missions.HuntSpies?.name}</b><span>{missions.HuntSpies?.days} days</span></button>
            </>
          )}
          {a.target && !a.position && <div class="muted small">The agent must first get themselves taken on inside an institution (a ministry, the general staff, a party office, a munitions trust). Meanwhile they build a network.</div>}
          {a.target && a.position && Object.entries(a.missionRisks ?? {}).map(([m, risk]) => {
            if (m === 'HuntSpies') return null;
            const def = missions[m];
            if (!def) return null;
            const needsProv = m === 'Sabotage';
            return (
              <div class="mission">
                <b data-tip={def.desc}>{def.name}</b>
                <span>{def.days ? `${def.days} days` : 'ongoing'}</span>
                <span class={`risk ${riskTone(risk)}`} data-tip="Chance of discovery over the whole mission">{risk}% risk</span>
                {needsProv && (
                  <select class="select small" value={sabProv} onChange={(e) => setSabProv(+(e.target as HTMLSelectElement).value)}>
                    <option value={0}>— target —</option>
                    {tgtProvs.map((id) => <option value={id}>{provName(id)}{(v.prov[id]?.[4] ?? 0) > 0 ? ` (${v.prov[id]![4]} factories)` : ''}</option>)}
                  </select>
                )}
                <button class="btn small" disabled={needsProv && !sabProv} onClick={() => run('spyMission', { id: a.id, mission: m, prov: needsProv ? sabProv : 0 }, `“${a.codename}”: ${def.name.toLowerCase()} begins.`)}>Order</button>
              </div>
            );
          })}
        </div>
      )}
      <div class="dc-actions">
        {a.target && <button class="btn small" onClick={() => run('recallSpy', { id: a.id }, 'The agent is recalled.')}>Recall home</button>}
        <button class="btn small danger" onClick={() => confirm('Dismiss this agent from the service?') && run('dismissSpy', { id: a.id })}>Dismiss</button>
      </div>
      <div class="muted small dc-foot">
        Agents may be discovered: arrested (relations suffer), expelled, or turned — a turned agent keeps reporting, but what their masters want us to hear.
        <Icon name="help" size={12} />
      </div>
    </div>
  );
}
