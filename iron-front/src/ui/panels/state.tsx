// Government (the cabinet, the generals, elections) and Laws (laws, stability, war support, the national situation).
import { useState } from 'preact/hooks';
import { useStore } from '../../app/store';
import { act, applyUpdate } from '../../app/controller';
import { tryCall } from '../../engine';
import type { LeaderView, LeadersView } from '../../types';
import { Icon } from '../icons';
import { fmtMonth, plural } from '../fmt';
import { Empty, Meter, PanelShell, Section, useCall } from '../common';

const PARTY_COL = ['#4a86c8', '#3f6b9a', '#c8453a', '#6a5a3a'];
export const IDE_COL = ['#4a86c8', '#9a7ac0', '#c8453a', '#6a5a3a'];

function initials(name: string) {
  const parts = name.replace(/[^A-Za-zÀ-ž .-]/g, '').split(' ').filter((p) => p && p[0] === p[0].toUpperCase());
  return (parts[0]?.[0] ?? '') + (parts[parts.length - 1]?.[0] ?? '');
}

/** A service-record card for a minister or general. */
function LeaderCard({ l, office, compact, party }: { l: LeaderView; office?: string; compact?: boolean; party?: string[] }) {
  const s = useStore();
  return (
    <div class={`leader ${compact ? 'compact' : ''}`} data-tip={`${l.name}\n${l.traitName}${l.skill ? ` · skill ${l.skill}` : ''}\n${l.fx.join('\n')}${l.party >= 0 && party ? `\n${party[l.party]} party` : ''}\nIn service ${l.from}–${l.to}${l.generated ? '' : ' (historical)'}`}>
      <div class="ld-photo" style={{ '--party': l.party >= 0 ? PARTY_COL[l.party] : '#5a5a4a' } as any}>
        <span>{initials(l.name)}</span>
      </div>
      <div class="ld-body">
        {office && <div class="ld-office">{s.cat!.offices[office] ?? office}</div>}
        <div class="ld-name">{l.name}</div>
        <div class="ld-trait">
          {l.skill > 0 && <span class="ld-stars">{'★'.repeat(l.skill)}</span>}
          {l.traitName}
        </div>
        {!compact && <div class="ld-fx">{l.fx.join(' · ')}</div>}
      </div>
    </div>
  );
}

export function GovernmentPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const [tick, setTick] = useState(0);
  const data = useCall<LeadersView>('leaders', {}, [v.turn, tick, me.pp > 0]);
  const [open, setOpen] = useState<string | null>(null);
  const parties = s.cat!.parties;
  const run = async (method: string, args: object) => {
    const res = await tryCall<{ view: any }>(method, args);
    if (!res.ok) s.toast(res.error ?? 'Not possible.', 'bad');
    else if (res.data?.view) applyUpdate(res.data.view);
    setTick((t) => t + 1);
  };
  if (!data) return <PanelShell title="Government" icon="cabinet" wide><Empty>Summoning the cabinet…</Empty></PanelShell>;
  const head = data.cabinet.head?.holder;
  return (
    <PanelShell title="Government" icon="cabinet" wide sub={`${s.cat!.govNames[me.gov]} · ${me.pp.toFixed(0)} political power`}>
      <div class="gov-top">
        {head && <LeaderCard l={head} office="head" party={parties} />}
        <div class="gov-elect">
          {data.democracy ? (
            <>
              <div class="ge-title"><Icon name="ballot" size={16} /> Democracy</div>
              <div class="ge-line">Governing party: <b style={{ color: PARTY_COL[data.ruling] }}>{parties[data.ruling]}s</b></div>
              <div class="ge-line">Next general election: <b>{data.nextElection ? fmtMonth(data.nextElection) : '—'}</b></div>
              <div class="ge-note">The voters choose the head of government; ministers come from the governing party. A nation at total war may postpone the vote (the United States never does).</div>
            </>
          ) : (
            <>
              <div class="ge-title"><Icon name="politics" size={16} /> {s.cat!.govNames[me.gov]}</div>
              <div class="ge-note">No elections decide the government here: the head of government is appointed (at a cost in political power).</div>
            </>
          )}
          <div class="ge-parties">
            {data.pop.map((p, i) => (
              <div class="gp-row">
                <span class="gp-name" style={{ color: PARTY_COL[i] }}>{parties[i]}</span>
                <span class="gp-bar"><i style={{ width: `${p}%`, background: PARTY_COL[i] }} /></span>
                <span class="gp-v">{p.toFixed(0)}%</span>
              </div>
            ))}
          </div>
        </div>
      </div>
      <Section title="The cabinet" extra="click a post to replace its holder">
        <div class="cabinet">
          {Object.entries(data.cabinet).filter(([o]) => o !== 'head' || !data.democracy).map(([office, c]) => (
            <div class={`cab-post ${open === office ? 'open' : ''}`}>
              <button class="cab-card" onClick={() => setOpen(open === office ? null : office)}>
                {c.holder ? <LeaderCard l={c.holder} office={office} compact party={parties} /> : <Empty>Vacant</Empty>}
              </button>
              {open === office && (
                <div class="cab-cands">
                  {c.candidates.length === 0 && <div class="muted small">No one else is available for this post.</div>}
                  {c.candidates.map((cand) => (
                    <button class="cand" disabled={!!cand.err} onClick={() => run('appoint', { office, id: cand.row.id })} data-tip={cand.err ?? `Appoint for ${c.cost} political power`}>
                      <LeaderCard l={cand.row} compact party={parties} />
                      <span class="cand-cost">{c.cost} PP</span>
                    </button>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
      </Section>
      <Section title="Generals" extra={`${data.generals.length} of ${data.maxGenerals} commands · hire for ${data.hireCost} PP`}>
        {data.generals.length === 0 && <Empty>No general holds a command. Hire one and give him a division: he lends his skill to every division fighting beside it.</Empty>}
        <div class="generals">
          {data.generals.map((g) => (
            <div class="gen-row">
              <LeaderCard l={g.row} compact party={parties} />
              <div class="gen-cmd">{g.unit ? <>Commands the <b>{g.unit.name}</b></> : <span class="muted">Awaiting a command — select a division and assign him</span>}</div>
              <button class="btn tiny ghost" onClick={() => run('dismissGeneral', { id: g.row.id })}>Retire</button>
            </div>
          ))}
        </div>
        <div class="gen-hire">
          {data.candidates.map((c) => (
            <button class="cand" disabled={data.generals.length >= data.maxGenerals || data.pp < data.hireCost} onClick={() => run('hireGeneral', { id: c.id })}>
              <LeaderCard l={c} compact party={parties} />
              <span class="cand-cost">Hire</span>
            </button>
          ))}
        </div>
      </Section>
    </PanelShell>
  );
}

export function LawsPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const n = v.nations[v.player!];
  const ideologies = s.cat!.ideologies;
  const faction = v.factions.find((f) => f.id === n.faction);
  return (
    <PanelShell title="Laws & the Nation" icon="laws" sub={`${me.pp.toFixed(0)} political power`}>
      <div class="two-col">
        <Meter label="Stability" icon="stability" value={me.stability} target={me.acc.stabilityTarget} rows={me.stabRows} />
        <Meter label="War support" icon="warSupport" value={me.warSupport} target={me.acc.warSupportTarget} rows={me.wsRows} />
      </div>
      <Section title="Public opinion">
        <div class="ide-bar">
          {me.pop.map((p, i) => <i style={{ width: `${p}%`, background: IDE_COL[i] }} data-tip={`${ideologies[i]}: ${p.toFixed(1)}%`} />)}
        </div>
        <div class="ide-legend">
          {me.pop.map((p, i) => (
            <span>
              <b style={{ background: IDE_COL[i] }} />
              {ideologies[i]} {p.toFixed(0)}%
            </span>
          ))}
        </div>
        <div class="muted small">Should stability fall below 20% while another ideology is popular, revolution may follow.</div>
      </Section>
      {s.cat!.lawCategories.map((cat) => (
        <Section title={cat.name}>
          <div class="law-options" data-tip={cat.desc}>
            {me.lawList.filter((l) => l.cat === cat.id).map((l) => (
              <button
                class={`law ${l.active ? 'on' : ''}`}
                disabled={!l.active && !!l.err}
                onClick={() => !l.active && act('law', { id: l.id }, `${l.name} enacted.`)}
                data-tip={`${l.name}\n${l.desc}\n${l.fx.join('\n')}${l.active ? '\n✓ In force' : `\nCost: ${l.cost} political power${l.err ? `\n⚠ ${l.err}` : ''}`}`}
              >
                {l.active && <Icon name="check" size={13} />}
                {l.name}
              </button>
            ))}
          </div>
        </Section>
      ))}
      <Section title="National situation">
        {me.modifiers.length === 0 && <div class="muted small">Nothing out of the ordinary.</div>}
        {me.modifiers.map((m) => (
          <div class="modifier">
            {m.name}
            <span class="muted">{m.months < 0 ? 'lasting' : plural(m.months, 'month')}</span>
          </div>
        ))}
      </Section>
      <Section title="Alliances & obligations">
        <div class="small">{faction ? <>Member of the <b>{faction.name}</b>: {faction.members.map((t) => v.nations[t]?.name).join(', ')}</> : 'No alliance.'}</div>
        {me.reparations.map((r) => (
          <div class="small alarm">
            Paying {Math.round(r.share * 100)}% of revenue to {v.nations[r.to]?.name}{r.months > 0 ? ` for ${Math.ceil(r.months / 12)} more years` : ''}
          </div>
        ))}
        {me.guarantees.length > 0 && <div class="small">We guarantee: {me.guarantees.map((t) => v.nations[t]?.name).join(', ')}</div>}
        {me.wargoals.length > 0 && <div class="small">War goals against: {me.wargoals.map((t) => v.nations[t]?.name).join(', ')}</div>}
      </Section>
    </PanelShell>
  );
}
