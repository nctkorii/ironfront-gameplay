// Occupied territory (how each occupied country is ruled, and the resistance it breeds) and the benchmark results.
import { store, useStore, provName } from '../../app/store';
import { act, focusProvince } from '../../app/controller';
import type { OccupationView } from '../../types';
import { flagURL } from '../flags';
import { Bar, Empty, PanelShell, Section, useCall } from '../common';
import { benchState } from '../../app/bench';

export function OccupationPanel() {
  const s = useStore();
  const v = s.v!;
  const data = useCall<OccupationView[]>('occupation', {}, [v.day, s.version]);
  const pol = s.cat!.occPolicies;
  return (
    <PanelShell title="Occupied Territory" icon="fort" sub="Control is not ownership: these lands keep their lawful owners until a treaty says otherwise">
      {!data && <div class="muted">Reading the reports of the military governors…</div>}
      {data && !data.length && <Empty>We occupy no foreign territory.</Empty>}
      {data?.map((o) => {
        const n = v.nations[o.owner];
        return (
          <Section title={`${n?.name ?? o.owner} (${o.provinces.length} provinces)`} extra={<img class="flag xs" src={flagURL(n?.flag ?? '')} alt="" />}>
            <div class="occ-policies">
              {Object.entries(pol).map(([id, p]) => (
                <button class={`chip ${o.policy === id ? 'on' : ''}`} onClick={() => act('occPolicy', { owner: o.owner, policy: id }, `${p.name} in the occupied lands of ${n?.name}.`)} data-tip={`${p.name}\n${p.desc}\nExtraction ${Math.round(p.extract * 100)}% of output · resistance ×${p.resist}`}>{p.name}</button>
              ))}
            </div>
            {o.provinces.map((p) => (
              <button class="list-row" onClick={() => focusProvince(p.id, 20)} data-tip={`${provName(p.id)}\nResistance ${p.resistance}% · compliance ${p.compliance}%\nWe take ${p.extract}% of its output\nGarrison: ${p.garrison} division${p.garrison === 1 ? '' : 's'}${p.core ? '\nOur own people live here' : ''}`}>
                <span class="lr-name">{provName(p.id)}</span>
                <span class="muted small">res.</span><Bar value={p.resistance} tone={p.resistance > 60 ? 'var(--alarm)' : 'var(--warn)'} />
                <span class="muted small">comp.</span><Bar value={p.compliance} tone="var(--ok)" />
                <span class="lr-right">{p.extract}% · {p.garrison} div.</span>
              </button>
            ))}
          </Section>
        );
      })}
    </PanelShell>
  );
}

export function BenchPanel() {
  useStore();
  const r = benchState.results;
  return (
    <PanelShell title="Performance test" icon="settings" wide sub={benchState.running ? `Running: ${benchState.running}…` : r.length ? 'Finished' : 'Waiting'}>
      <p class="muted small">Frame times while the camera flies a fixed path (and the clock runs, where marked). GPU time is shown where the browser exposes timer queries. Results depend on the machine: run the same test on slower computers.</p>
      <table class="bench">
        <thead><tr><th>Scenario</th><th>FPS</th><th>p50 ms</th><th>p95 ms</th><th>&gt;33 ms</th><th>CPU ms</th><th>GPU ms</th><th>Draws</th><th>Triangles</th><th>Engine ms/day</th><th>Units</th><th>DPR</th></tr></thead>
        <tbody>
          {r.map((x) => (
            <tr class={x.fps >= 55 ? 'good' : x.fps >= 30 ? 'even' : 'bad'}>
              <td>{x.scenario}</td><td>{x.fps}</td><td>{x.p50}</td><td>{x.p95}</td><td>{x.slow}%</td><td>{x.cpu}</td><td>{x.gpu ?? '—'}</td><td>{x.calls}</td><td>{(x.tris / 1000).toFixed(0)}k</td><td>{x.dayMs ?? '—'}</td><td>{x.units}</td><td>{x.dpr}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <div class="muted small">{benchState.note}</div>
      <button class="btn small" onClick={() => store.set({ panel: null })}>Close</button>
    </PanelShell>
  );
}
