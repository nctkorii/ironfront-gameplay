// Economy (the budget, debt, oil and construction) and Trade (contracts with other nations, and the world market).
import { useEffect, useState } from 'preact/hooks';
import { store, useStore, provName } from '../../app/store';
import { act, applyUpdate, focusProvince } from '../../app/controller';
import { call, tryCall } from '../../engine';
import type { Tag, TradeMarket, TradeQuoteView } from '../../types';
import { flagURL } from '../flags';
import { Icon } from '../icons';
import { barrels, fmtDate, money, moneySigned, plural } from '../fmt';
import { Bar, Empty, KV, PanelShell, Section, Stat, Tabs, useCall } from '../common';

function BudgetRow({ label, value, max, tone }: { label: string; value: number; max: number; tone: 'in' | 'out' }) {
  if (!value) return null;
  return (
    <div class={`budget-row ${tone}`}>
      <span class="br-l">{label}</span>
      <span class="br-bar"><i style={{ width: `${Math.min(100, (Math.abs(value) / Math.max(1, max)) * 100)}%` }} /></span>
      <span class="br-v">{tone === 'in' ? '+' : '−'}{money(Math.abs(value))}</span>
    </div>
  );
}

export function EconomyPanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const a = me.acc;
  const income = [a.tax, a.tariffs, a.oilIncome, a.goldIncome, a.tradeIn, a.repIn];
  const spend = [a.civil, a.army, a.navy, a.air, a.construction, a.production, a.interest, a.repOut, a.oilImports, a.tradeOut, a.intel];
  const max = Math.max(...income, ...spend, 1);
  return (
    <PanelShell title="Economy" icon="economy" sub={`${money(a.gdp)} a year`}>
      <div class="stat-grid">
        <Stat big icon="money" label="Treasury" value={money(me.treasury)} tone={me.treasury < 0 ? 'bad' : undefined} />
        <Stat big icon="economy" label="Net / month" value={moneySigned(a.net)} tone={a.net < 0 ? 'bad' : 'good'} />
        <Stat icon="industry" label="GDP / year" value={money(a.gdp)} />
        <Stat icon="ledger" label="Revenue / month" value={money(a.revenue)} />
        <Stat icon="laws" label="Debt" value={money(me.debt)} tone={me.debt > a.gdp * 0.6 ? 'bad' : undefined} tip={`${((me.debt / Math.max(1, a.gdp)) * 100).toFixed(0)}% of GDP`} />
        <Stat icon="up" label="Inflation / yr" value={`${(a.inflation * 100).toFixed(1)}%`} tone={a.inflation > 0.1 ? 'bad' : undefined} tip={`Prices ×${(v.cpi * me.priceLevel).toFixed(2)} of 1900`} />
      </div>
      <Section title="Income">
        <BudgetRow label="Taxes" value={a.tax} max={max} tone="in" />
        <BudgetRow label="Customs duties" value={a.tariffs} max={max} tone="in" />
        <BudgetRow label="Oil sales" value={a.oilIncome} max={max} tone="in" />
        <BudgetRow label="Gold" value={a.goldIncome} max={max} tone="in" />
        <BudgetRow label="Export contracts" value={a.tradeIn} max={max} tone="in" />
        <BudgetRow label="Reparations received" value={a.repIn} max={max} tone="in" />
      </Section>
      <Section title="Expenditure">
        <BudgetRow label="Civil administration" value={a.civil} max={max} tone="out" />
        <BudgetRow label="Army" value={a.army} max={max} tone="out" />
        <BudgetRow label="Navy" value={a.navy} max={max} tone="out" />
        <BudgetRow label="Air force" value={a.air} max={max} tone="out" />
        <BudgetRow label="Construction" value={a.construction} max={max} tone="out" />
        <BudgetRow label="Military production" value={a.production} max={max} tone="out" />
        <BudgetRow label="Interest" value={a.interest} max={max} tone="out" />
        <BudgetRow label="Reparations paid" value={a.repOut} max={max} tone="out" />
        <BudgetRow label="Oil on the world market" value={a.oilImports} max={max} tone="out" />
        <BudgetRow label="Import contracts" value={a.tradeOut} max={max} tone="out" />
        <BudgetRow label="Intelligence" value={a.intel} max={max} tone="out" />
      </Section>
      <div class="btn-row">
        <button class="btn" disabled={!!me.bondErr} onClick={() => act('bonds', {}, 'War bonds sold.')} data-tip={me.bondErr ?? `Borrow ${money(me.bondSize)}`}>
          <Icon name="money" size={15} /> Issue bonds ({money(me.bondSize)})
        </button>
        <button class="btn" disabled={me.debt <= 0 || me.treasury <= 0} onClick={() => act('repay', {}, 'Debt repaid.')}>
          Repay debt
        </button>
      </div>
      {a.note && <div class="note alarm">{a.note}</div>}
      <Section title="Oil" extra={`$${v.oilPrice.toFixed(2)} a barrel`}>
        <KV k="Produced / month (contracts included)" v={barrels(a.oilProd)} />
        <KV k="Consumed / month" v={barrels(a.oilUse)} />
        {a.oilShortage && <div class="note alarm">Oil shortage — tanks, lorries, ships and aircraft are crippled. Sign an oil contract in the Trade department.</div>}
      </Section>
      <Section title="Construction" extra={`${me.constructions.length}/${me.slots} projects at once`}>
        {me.constructions.length === 0 && <Empty>Nothing under construction. Select a province to build factories, fortifications or urban development.</Empty>}
        {me.constructions.map((c) => (
          <div class="queue-row clickable" onClick={() => focusProvince(c.prov, 16)}>
            <Icon name={c.kind === 'Factory' ? 'factory' : c.kind === 'Fort' ? 'fort' : 'build'} size={15} />
            <span>{c.kind === 'Factory' ? 'Factory' : c.kind === 'Fort' ? 'Fortifications' : 'Development'}</span>
            <span class="muted">{provName(c.prov)}</span>
            <Bar value={1 - c.months / c.total} max={1} tone="var(--brass)" />
            <span class="muted">{Math.ceil(c.months)} mo</span>
          </div>
        ))}
        {me.roadProjects.map((r) => (
          <div class="queue-row">
            <Icon name={r.rail ? 'rail' : 'road'} size={15} />
            <span>{r.rail ? (r.level === 2 ? 'Double track' : 'Railway') : s.cat!.roadNames[r.level]}</span>
            <span class="muted">{provName(r.a)} – {provName(r.b)}</span>
            <Bar value={r.done / Math.max(1, r.total)} max={1} tone="var(--brass)" />
          </div>
        ))}
      </Section>
    </PanelShell>
  );
}

const GOOD_ICON = ['oil', 'coal', 'iron', 'goods'];
const GOOD_UNIT = (g: number, n: number) => (g === 0 ? barrels(n) : g === 3 ? money(n) : `${n} shipment${n === 1 ? '' : 's'}`);

export function TradePanel() {
  const s = useStore();
  const v = s.v!;
  const me = v.me!;
  const player = v.player!;
  const [tab, setTab] = useState<'contracts' | 'market' | 'world'>('contracts');
  const market = useCall<TradeMarket>('tradeMarket', {}, [v.turn, me.trade.length]);
  const goods = s.cat!.goods;
  return (
    <PanelShell title="Trade" icon="trade" wide sub={`${me.trade.length} contract${me.trade.length === 1 ? '' : 's'} · oil $${v.oilPrice.toFixed(2)}/bbl`}>
      <Tabs
        value={tab}
        onChange={setTab}
        options={[
          { id: 'contracts', label: 'Our contracts', icon: 'ledger' },
          { id: 'market', label: 'Market', icon: 'trade' },
          { id: 'world', label: 'World trade', icon: 'globe' },
        ]}
      />
      {tab === 'contracts' && (
        <>
          <div class="stat-grid">
            <Stat icon="up" label="Export income / mo" value={money(me.acc.tradeIn)} tone="good" />
            <Stat icon="money" label="Import bill / mo" value={money(me.acc.tradeOut)} />
            <Stat icon="oil" label="Oil balance / mo" value={barrels(me.acc.oilProd - me.acc.oilUse)} tone={me.acc.oilProd < me.acc.oilUse ? 'bad' : undefined} />
          </div>
          {me.trade.length === 0 && <Empty>No contracts yet. Buy the oil, coal and iron ore our industry lacks, or sell what we have to spare — open the Market tab to find partners.</Empty>}
          {me.trade.map((d) => {
            const buying = d.importer === player;
            const other = v.nations[buying ? d.exporter : d.importer];
            return (
              <div class={`deal ${buying ? 'buy' : 'sell'} ${d.suspended ? 'suspended' : ''}`}>
                <Icon name={GOOD_ICON[d.good]} size={20} />
                <div class="deal-body">
                  <div class="deal-title">{buying ? 'Buying' : 'Selling'} {d.desc} a month</div>
                  <div class="deal-sub">
                    <img class="flag xs" src={flagURL(other?.flag ?? '')} alt="" /> {buying ? 'from' : 'to'} {other?.name} · until {fmtDate(d.until)}
                    {d.suspended && <b class="alarm"> · deliveries suspended (blockade)</b>}
                  </div>
                </div>
                <div class={`deal-price ${buying ? 'out' : 'in'}`}>{buying ? '−' : '+'}{money(d.price)}<small>/mo</small></div>
                <button class="btn tiny ghost" onClick={() => confirm('Cancel this contract? Relations will suffer.') && act('cancelTrade', { id: d.id }, 'Contract cancelled.')}>
                  Cancel
                </button>
              </div>
            );
          })}
          <ContractDesk market={market} />
        </>
      )}
      {tab === 'market' && (
        <>
          {!market && <Empty>Reading the markets…</Empty>}
          {market && (
            <>
              <div class="small muted">Surplus each nation could sell and shortfall it would buy (a month). Click a row to open a contract with them.</div>
              <table class="table market">
                <thead>
                  <tr>
                    <th>Nation</th>
                    {goods.map((g, i) => <th><Icon name={GOOD_ICON[i]} size={14} /> {g}</th>)}
                    <th>Relations</th>
                  </tr>
                </thead>
                <tbody>
                  {market.nations.filter((n) => n.spare.some((x) => x > 0) || n.need.some((x) => x > 0)).map((n) => (
                    <tr class={n.can ? 'blocked' : ''} onClick={() => { store.set({ diploTarget: n.tag }); setTab('contracts'); }} data-tip={n.can ?? `Trade with ${v.nations[n.tag]?.name}`}>
                      <td><img class="flag xs" src={flagURL(v.nations[n.tag]?.flag ?? '')} alt="" /> {v.nations[n.tag]?.name}</td>
                      {n.spare.map((x, i) => (
                        <td>
                          {x > 0 && <span class="good">sells {GOOD_UNIT(i, x)}</span>}
                          {n.need[i] > 0 && <span class="alarm">needs {GOOD_UNIT(i, n.need[i])}</span>}
                        </td>
                      ))}
                      <td class={n.rel >= 0 ? 'good' : 'alarm'}>{n.rel > 0 ? '+' : ''}{n.rel}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </>
          )}
        </>
      )}
      {tab === 'world' && (
        <>
          {!market && <Empty>Reading the markets…</Empty>}
          {market && market.world.length === 0 && <Empty>No contracts between nations yet.</Empty>}
          {market?.world.map((d) => (
            <div class="deal world">
              <Icon name={GOOD_ICON[d.good]} size={18} />
              <div class="deal-body">
                <div class="deal-title">
                  <img class="flag xs" src={flagURL(v.nations[d.exporter]?.flag ?? '')} alt="" /> {v.nations[d.exporter]?.name} → <img class="flag xs" src={flagURL(v.nations[d.importer]?.flag ?? '')} alt="" /> {v.nations[d.importer]?.name}
                </div>
                <div class="deal-sub">{d.desc} a month · until {fmtDate(d.until)}</div>
              </div>
              <div class="deal-price">{money(d.price)}<small>/mo</small></div>
            </div>
          ))}
        </>
      )}
    </PanelShell>
  );
}

/** Draw up a contract: partner, good, direction, amount, price and term — with the other side's answer shown live. */
function ContractDesk({ market }: { market: TradeMarket | null }) {
  const s = useStore();
  const v = s.v!;
  const player = v.player!;
  const [partner, setPartner] = useState<Tag>(s.ui.diploTarget && s.ui.diploTarget !== player ? s.ui.diploTarget : 'USA');
  const [good, setGood] = useState(0);
  const [buy, setBuy] = useState(true);
  const [amount, setAmount] = useState(20000);
  const [premium, setPremium] = useState(0.05);
  const [months, setMonths] = useState(24);
  const [q, setQ] = useState<TradeQuoteView | null>(null);
  useEffect(() => {
    if (s.ui.diploTarget && s.ui.diploTarget !== player) setPartner(s.ui.diploTarget);
  }, [s.ui.diploTarget]);
  useEffect(() => {
    setAmount(good === 0 ? 20000 : good === 3 ? 500000 : 1);
  }, [good]);
  useEffect(() => {
    let live = true;
    call<TradeQuoteView>('tradeQuote', { partner, good, buy, amount, premium, months }).then((r) => live && setQ(r));
    return () => {
      live = false;
    };
  }, [partner, good, buy, amount, premium, months, v.turn]);
  const nations = Object.values(v.nations).filter((n) => n.alive && n.tag !== player).sort((a, b) => (b.major ? 1 : 0) - (a.major ? 1 : 0) || a.name.localeCompare(b.name));
  const steps = good === 0 ? [10000, 20000, 50000, 100000, 200000, 500000] : good === 3 ? [100000, 250000, 500000, 1000000, 2500000] : [1, 2, 3];
  const sign = async () => {
    const res = await tryCall<{ done: boolean; error?: string; view?: any }>('trade', { partner, good, buy, amount, premium, months });
    if (res.data?.done) {
      applyUpdate(res.data.view);
      s.toast('The contract is signed.', 'good');
    } else s.toast(res.data?.error ?? res.error ?? 'They will not sign.', 'bad');
  };
  void market;
  return (
    <Section title="Draw up a contract">
      <div class="desk">
        <label class="field">
          <span>Partner</span>
          <select class="select" value={partner} onChange={(e) => setPartner((e.target as HTMLSelectElement).value)}>
            {nations.map((n) => <option value={n.tag}>{n.name}</option>)}
          </select>
        </label>
        <div class="field">
          <span>We</span>
          <div class="seg">
            <button class={`segb ${buy ? 'on' : ''}`} onClick={() => setBuy(true)}>Buy</button>
            <button class={`segb ${!buy ? 'on' : ''}`} onClick={() => setBuy(false)}>Sell</button>
          </div>
        </div>
        <div class="field wide">
          <span>Goods</span>
          <div class="seg">
            {s.cat!.goods.map((g, i) => (
              <button class={`segb ${good === i ? 'on' : ''}`} onClick={() => setGood(i)}>
                <Icon name={GOOD_ICON[i]} size={14} /> {g}
              </button>
            ))}
          </div>
        </div>
        <div class="field wide">
          <span>Amount a month</span>
          <div class="seg">
            {steps.map((x) => (
              <button class={`segb ${amount === x ? 'on' : ''}`} onClick={() => setAmount(x)}>{GOOD_UNIT(good, x)}</button>
            ))}
          </div>
        </div>
        <label class="field">
          <span>Price vs. fair value: {premium >= 0 ? '+' : ''}{Math.round(premium * 100)}%</span>
          <input type="range" min={-30} max={50} step={5} value={Math.round(premium * 100)} onInput={(e) => setPremium(Number((e.target as HTMLInputElement).value) / 100)} />
        </label>
        <label class="field">
          <span>Term</span>
          <select class="select" value={months} onChange={(e) => setMonths(Number((e.target as HTMLSelectElement).value))}>
            {[12, 24, 36, 60, 120].map((m) => <option value={m}>{plural(m / 12, 'year')}</option>)}
          </select>
        </label>
      </div>
      {q && (
        <div class={`quote ${q.error ? 'bad' : q.accepts ? 'good' : 'warn'}`}>
          <div class="q-price">{buy ? 'We pay' : 'We receive'} <b>{money(q.price)}</b> a month <span class="muted">(fair value {money(q.fair)})</span></div>
          <div class="q-answer">{q.error ?? q.reason}</div>
          <button class="btn primary" disabled={!!q.error || !q.accepts} onClick={sign}>
            <Icon name="check" size={15} /> Sign the contract
          </button>
        </div>
      )}
    </Section>
  );
}
