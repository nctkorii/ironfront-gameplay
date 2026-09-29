import type { GameDate } from '../types';

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const SHORT = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

export const fmtDate = (d: GameDate) => `${SHORT[d.m - 1]} ${d.y}`;
export const fmtMonth = (d: GameDate) => `${MONTHS[d.m - 1]} ${d.y}`;
/** "12 March 1905" */
export const fmtDay = (d: GameDate) => `${d.d ?? 1} ${MONTHS[d.m - 1]} ${d.y}`;
/** "3 days", "2 months", "1 year 4 months" */
export const fmtSpan = (days: number) => {
  const d = Math.max(0, Math.ceil(days));
  if (d < 45) return `${d} day${d === 1 ? '' : 's'}`;
  const m = Math.round(d / 30.4);
  if (m < 12) return `${m} months`;
  const y = Math.floor(m / 12), r = m % 12;
  return `${y} year${y > 1 ? 's' : ''}${r ? ` ${r} month${r > 1 ? 's' : ''}` : ''}`;
};

function big(a: number, digits = 2): string {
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
export const barrels = (v: number) => big(v, 1) + ' bbl';
export const men = (v: number) => {
  const a = Math.abs(v);
  if (a >= 1e6) return (v / 1e6).toFixed(2) + 'M';
  if (a >= 1e4) return Math.round(v / 1e3) + 'k';
  return Math.round(v).toLocaleString('en');
};
export const signed = (v: number, digits = 1) => (v >= 0 ? '+' : '−') + Math.abs(v).toFixed(digits);
export const pct = (v: number, digits = 0) => (v * 100).toFixed(digits) + '%';
export const plural = (n: number, w: string) => `${n} ${w}${n === 1 ? '' : 's'}`;
