import type { GameDate } from '../types';
import { zh } from '../i18n';

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const SHORT = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

// (in Chinese: 1905年3月, 1905年3月12日, 3天, 1年4个月; money and men in 万 and 亿)
export const fmtDate = (d: GameDate) => (zh ? `${d.y}年${d.m}月` : `${SHORT[d.m - 1]} ${d.y}`);
export const fmtMonth = (d: GameDate) => (zh ? `${d.y}年${d.m}月` : `${MONTHS[d.m - 1]} ${d.y}`);
/** "12 March 1905" */
export const fmtDay = (d: GameDate) => (zh ? `${d.y}年${d.m}月${d.d ?? 1}日` : `${d.d ?? 1} ${MONTHS[d.m - 1]} ${d.y}`);
/** "3 days", "2 months", "1 year 4 months" */
export const fmtSpan = (days: number) => {
  const d = Math.max(0, Math.ceil(days));
  if (d < 45) return zh ? `${d}天` : `${d} day${d === 1 ? '' : 's'}`;
  const m = Math.round(d / 30.4);
  if (m < 12) return zh ? `${m}个月` : `${m} months`;
  const y = Math.floor(m / 12), r = m % 12;
  if (zh) return `${y}年${r ? `${r}个月` : ''}`;
  return `${y} year${y > 1 ? 's' : ''}${r ? ` ${r} month${r > 1 ? 's' : ''}` : ''}`;
};

/** A count in the Chinese manner: 1.5万, 3.2亿. */
function wan(a: number, digits = 2): string {
  const x = Math.abs(a);
  const t = (v: number, k: number) => v.toFixed(k).replace(/\.0+$/, '').replace(/(\.\d*?)0+$/, '$1');
  if (x >= 1e8) return t(a / 1e8, x >= 1e10 ? 0 : x >= 1e9 ? 1 : digits) + '亿';
  if (x >= 1e4) return t(a / 1e4, x >= 1e6 ? 0 : x >= 1e5 ? 1 : digits) + '万';
  return Math.round(a).toLocaleString('en');
}

function big(a: number, digits = 2): string {
  if (zh) return wan(a, digits);
  const x = Math.abs(a);
  if (x >= 1e12) return (a / 1e12).toFixed(x >= 1e13 ? 1 : digits) + 'T';
  if (x >= 1e9) return (a / 1e9).toFixed(x >= 1e11 ? 0 : x >= 1e10 ? 1 : digits) + 'B';
  if (x >= 1e6) return (a / 1e6).toFixed(x >= 1e8 ? 0 : x >= 1e7 ? 1 : digits) + 'M';
  return Math.round(a).toLocaleString('en');
}

/** Money in current dollars: $1.23B, $356M, $400,000. */
export const money = (v: number) => (v < 0 ? '−$' : '$') + big(Math.abs(v));
export const moneySigned = (v: number) => (v >= 0 ? '+$' : '−$') + big(Math.abs(v));
/** The exact amount: $400,000. */
export const moneyExact = (v: number) => (v < 0 ? '−$' : '$') + Math.round(Math.abs(v)).toLocaleString('en');
export const barrels = (v: number) => big(v, 1) + (zh ? '桶' : ' bbl');
export const men = (v: number) => {
  if (zh) return wan(v);
  const a = Math.abs(v);
  if (a >= 1e6) return (v / 1e6).toFixed(2) + 'M';
  if (a >= 1e4) return Math.round(v / 1e3) + 'k';
  return Math.round(v).toLocaleString('en');
};
export const signed = (v: number, digits = 1) => (v >= 0 ? '+' : '−') + Math.abs(v).toFixed(digits);
export const pct = (v: number, digits = 0) => (v * 100).toFixed(digits) + '%';
/** The Chinese for the things counted, with their measure words. */
const MEASURE: Record<string, string> = {
  month: '个月', day: '天', year: '年', division: '个师', 'div.': '个师', war: '场战争', mission: '次任务', building: '座建筑', province: '个省',
  agent: '名特工', fleet: '支舰队', ship: '艘舰船', wing: '个联队', battle: '场战斗', contract: '份合同', formation: '个编队', corps: '个军', army: '个集团军',
};
export const plural = (n: number, w: string) => (zh && MEASURE[w] ? `${n}${MEASURE[w]}` : `${n} ${w}${n === 1 ? '' : 's'}`);
