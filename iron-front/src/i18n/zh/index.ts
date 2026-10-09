// Simplified Chinese: the dictionary of whole phrases and the rules for text built at run time (see ../index.ts).
import { EN } from '../en.gen';
import { whole } from '../index';
import { ADJ, ADJ_SHORT, FACTIONS, FLEETS, LEADERS, NAME_TOKENS, NATIONS, PLACES, PROVINCES, RAILWAYS, REGIONS, WARS } from './names';
import { CATALOG, FX, NATION_DESC } from './catalog';
import { COUNCIL } from './council';
import { ENGINE, ENGINE_T } from './engine';
import { UI1, UI1_T } from './ui1';
import { UI2, UI2_T } from './ui2';
import { UI3, UI3_T } from './ui3';
import { UI4, UI4_T } from './ui4';
import { UI5, UI5_T } from './ui5';
import { PLANS, PLANS_T } from './plans';
import { EVENTS1 } from './events1';
import { EVENTS2 } from './events2';
import { EVENTS3 } from './events3';
import { EVENTS4 } from './events4';
import type { EventZh } from './types';

type Part = (s: string) => string;
/** A pattern, what it becomes, and (for a template) a piece of its text the input must contain, checked first. */
export type Rule = [RegExp, string | ((m: RegExpExecArray, part: Part) => string | null), string?];

// ---- the dictionary ------------------------------------------------------------------------------------------------

export const DICT = new Map<string, string>();
const put = (t: Record<string, string>) => {
  for (const k in t) DICT.set(k, t[k]);
};
// later tables win where the same English stands for different things
// (an adjective that is also a place, "Nanking" or "Anhui", reads as the place)
put(ADJ);
put(PROVINCES); put(REGIONS); put(RAILWAYS); put(PLACES); put(FLEETS); put(WARS); put(FACTIONS); put(LEADERS);
put(CATALOG); put(COUNCIL); put(ENGINE); put(UI4); put(UI3); put(UI2); put(UI1); put(UI5); put(PLANS);
put(NATIONS);

// the events, by id
const EVENTS: Record<string, EventZh> = { ...EVENTS1, ...EVENTS2, ...EVENTS3, ...EVENTS4 };
for (const id in EN.events) {
  const en = EN.events[id], z = EVENTS[id];
  if (!z) continue;
  if (en.t && z.t) DICT.set(en.t, z.t);
  if (en.d && z.d) DICT.set(en.d, z.d);
  en.o.forEach((o, i) => {
    const zo = z.o[i];
    if (!zo) return;
    if (o[0] && zo[0]) DICT.set(o[0], zo[0]);
    if (o[1] && zo[1]) DICT.set(o[1], zo[1]);
  });
}
// the nations' introductions
for (const tag in NATION_DESC) {
  const en = (EN.nations as Record<string, { n: string; d: string }>)[tag];
  if (en?.d) DICT.set(en.d, NATION_DESC[tag]);
}

// every sentence also without its final mark ("Gold Strike!" → "Gold Strike"), as the game sometimes quotes it
for (const [k, v] of [...DICT]) {
  const m = k.match(/^(.+?)[.!?]$/s);
  if (m && !DICT.has(m[1])) DICT.set(m[1], v.replace(/[。！？]$/, ''));
}

// ---- the rules -----------------------------------------------------------------------------------------------------

const ORD = '(\\d+)(?:st|nd|rd|th|\\.|e|re|er|ª|°)?';
const ROMAN: Record<string, number> = { I: 1, V: 5, X: 10, L: 50, C: 100 };
function roman(s: string): number {
  let n = 0;
  for (let i = 0; i < s.length; i++) {
    const v = ROMAN[s[i]], w = ROMAN[s[i + 1]] ?? 0;
    n += v < w ? -v : v;
  }
  return n;
}
const num = (s: string) => (/^[IVXLC]+$/.test(s) ? String(roman(s)) : s);

/** A land unit's type, full and short ("Infantry Division" → 步兵, 师). */
const UNIT_TYPES: [RegExp, string, string][] = [
  [/^(?:Infantry Division|Inf\. Div\.|Rifle Division|Rifle Div\.|Infanterie-Division|Inf\.-Div\.|Infanterietruppendivision|Division d'Infanterie|Divisione di Fanteria|Div\. Fant\.|División de Infantería)$/, '步兵', '师'],
  [/^(?:Cavalry Division|Cav\. Div\.|Kavallerie-Division|Kav\.-Div\.|Kavalleriedivision|Division de Cavalerie|Divisione di Cavalleria|Div\. Cav\.|División de Caballería)$/, '骑兵', '师'],
  [/^(?:Cavalry Brigade)$/, '骑兵', '旅'],
  [/^(?:Artillery Brigade|Art\. Bde|Artillerie-Brigade|Art\.-Brig\.|Brigade d'Artillerie|Brig\. d'Art\.|Brigata d'Artiglieria|Brigada de Artillería)$/, '炮兵', '旅'],
  [/^(?:Field Artillery Brigade|FA Bde|Feldartilleriebrigade)$/, '野战炮兵', '旅'],
  [/^(?:Armoured Division|Armd Div\.|Tank Division|Panzer-Division|Pz\.-Div\.|Panzerdivision|Division Cuirassée|DCr|Divisione Corazzata|Div\. Cor\.|División Acorazada)$/, '装甲', '师'],
  [/^(?:Motorised Division|Mot\. Div\.|Motor Rifle Division|Infanterie-Division \(mot\.\)|ID \(mot\.\)|Motorisierte Division|Division d'Infanterie Motorisée|Divisione Motorizzata|Div\. Mot\.|División Motorizada)$/, '摩托化', '师'],
];
function unitName(n: string, type: string): string | null {
  for (const [re, arm, unit] of UNIT_TYPES) if (re.test(type)) return `${arm}第${n}${unit}`;
  // the Japanese "14th Division"
  if (type === 'Division') return `第${n}师团`;
  return null;
}

/** In a sentence the game builds, these are the nations' adjectives (on their own, the political currents). */
const AS_ADJ: Record<string, string> = { Nationalist: '国民党', Communist: '共产党' };

/** The English → Chinese templates: each {n} a part filled in by the game. */
function compile(list: [string, string][]): Rule[] {
  // the most specific first: "{0} becomes a {1} of {2}." before "{0} becomes a {1} of {2}"
  const lit = (en: string) => en.replace(/\{\d\}/g, '').length;
  return [...list].sort((a, b) => lit(b[0]) - lit(a[0])).map(([en, zh]) => {
    let src = '';
    let last = 0;
    const holes = [...en.matchAll(/\{(\d)\}/g)];
    for (const h of holes) {
      const before = en.slice(last, h.index);
      src += before.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
      const prev = en[h.index! - 1] ?? ' ';
      // a part glued to the end of a word is a suffix ("division{1}": "s" or nothing); one glued to the start of a word is
      // a number ("{0}d", "{0}th"); otherwise anything
      const after = en.slice(h.index! + h[0].length);
      // (and one before a % or × is a number too)
      // (and one before a % or ×, or before " days", " months"…, is a count)
      src += /[A-Za-z]/.test(prev) ? '([a-z]*)'
        : /^((st|nd|rd|th|d|k|e|re|er|km)\b|[%×]| (days?|months?|years?|km|divisions|provinces|sections|wings|agents|measures|mo)\b)/.test(after) ? '([−+\\-]?\\d[\\d.,]*)'
        : '(.+?)';
      last = h.index! + h[0].length;
    }
    src += en.slice(last).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
    const re = new RegExp('^' + src + '$', 's');
    // the longest stretch of fixed text: most templates are ruled out by a substring test before any regex runs
    const need = en.split(/\{\d\}/).reduce((a, b) => (b.length > a.length ? b : a), '');
    // the order of the holes in the English, so {n} in the Chinese finds its capture
    const order = holes.map((h) => +h[1]);
    return [re, (m: RegExpExecArray, part: Part) => {
      let ok = true;
      const out = zh.replace(/\{(\d)\}/g, (_x, i: string) => {
        const s = m[order.indexOf(+i) + 1] ?? '';
        // (a part glued to a word, the "s" of a plural, is never shown)
        if (!s || /^[a-z]{1,2}$/.test(s)) return part(s);
        // a part left in English that is not a name means this template is the wrong one
        const t = AS_ADJ[s] ?? whole(s);
        if (t === null) ok = false;
        return t ?? s;
      });
      return ok ? out : null;
    }, need] as Rule;
  });
}

/** A person's name made by the game (the smaller nations' ministers and generals): translated piece by piece. */
function generatedName(s: string): string | null {
  const bits = s.split(' ');
  if (bits.length !== 2) return null;
  for (const k in NAME_TOKENS) {
    const t = NAME_TOKENS[k];
    const a = t.first[bits[0]], b = t.last[bits[1]];
    if (!a || !b) continue;
    if (t.order === 'family-given') return a + b;
    if (t.order === 'given-family') return b + a;
    return a + '·' + b;
  }
  return null;
}

const MONTHS: Record<string, number> = {
  January: 1, February: 2, March: 3, April: 4, May: 5, June: 6, July: 7, August: 8, September: 9, October: 10, November: 11, December: 12,
  Jan: 1, Feb: 2, Mar: 3, Apr: 4, Jun: 6, Jul: 7, Aug: 8, Sep: 9, Sept: 9, Oct: 10, Nov: 11, Dec: 12,
};
const MON = Object.keys(MONTHS).join('|');

const known = (_part: Part, s: string) => whole(s);

export const RULES: Rule[] = [
  // dates: "13 February 1912", "February 1912", "Feb 1912", "13 Feb"
  [new RegExp(`^(\\d{1,2}) (${MON}) (\\d{4})$`), (m) => `${m[3]}年${MONTHS[m[2]]}月${+m[1]}日`],
  [new RegExp(`^(${MON}) (\\d{4})$`), (m) => `${m[2]}年${MONTHS[m[1]]}月`],
  [new RegExp(`^(\\d{1,2}) (${MON})$`), (m) => `${MONTHS[m[2]]}月${+m[1]}日`],
  [new RegExp(`^(${MON})$`), (m) => `${MONTHS[m[1]]}月`],
  // spans of time
  [/^(\d+) days?$/, (m) => `${m[1]}天`], [/^(\d+) months?$/, (m) => `${m[1]}个月`], [/^(\d+) years?$/, (m) => `${m[1]}年`],
  [/^(\d+) years? (\d+) months?$/, (m) => `${m[1]}年${m[2]}个月`], [/^(\d+) weeks?$/, (m) => `${m[1]}周`],
  [/^(\d+) mo$/, (m) => `${m[1]}个月`], [/^(\d+)d$/, (m) => `${m[1]}天`],
  // things counted: "6 divisions", "2 wars"
  [/^(\d[\d,]*) (divisions?|provinces?|wars?|battles?|agents?|fleets?|ships?|wings?|formations?|buildings?|missions?|contracts?|corps|armies|army|generals?|towns?|factories|factory|men)$/, (m) => {
    const w = m[2].replace(/(ies)$/, 'y').replace(/s$/, '');
    const MW: Record<string, string> = { division: '个师', province: '个省', war: '场战争', battle: '场战斗', agent: '名特工', fleet: '支舰队', ship: '艘舰船', wing: '个联队',
      formation: '个编队', building: '座建筑', mission: '次任务', contract: '份合同', corp: '个军', army: '个集团军', general: '名将领', town: '座城镇', factory: '座工厂', men: '人' };
    const mw = MW[w] ?? MW[m[2]];
    return mw ? m[1] + mw : null;
  }],
  // distances
  [/^([\d.,]+) ?km$/, (m) => `${m[1]}公里`],
  // effects: "Industry +10%", "Stability -5"
  [/^([A-Za-z]+) ([+\-−]\d[\d.,]*%?)$/, (m) => (FX[m[1]] ? `${FX[m[1]]} ${m[2].replace('-', '−')}` : null)],
  // "+5 stability", "−10 war support"
  [/^([+\-−]\d[\d.,]*%?) (stability|war support|political power|relations)$/, (m) => `${{ stability: '稳定度', 'war support': '战争支持度', 'political power': '政治点数', relations: '关系' }[m[2]]} ${m[1]}`],
  // divisions, corps and armies: "8th Infantry Division", "12th Inf. Div.", "I Corps", "3rd Army", "XII. Armeekorps"
  [new RegExp(`^${ORD} (.+)$`), (m) => unitName(m[1], m[2])],
  [/^([IVXLC]+)\.? (Corps|Army Corps|Armeekorps|AK)$/, (m) => `第${roman(m[1])}军`],
  [/^([IVXLC]+)(?:e|er)? (Corps d'Armée|CA)$/, (m) => `第${roman(m[1])}军`],
  [/^([IVXLC]+) (Corpo d'Armata|CdA)$/, (m) => `第${roman(m[1])}军`],
  [new RegExp(`^${ORD} (Army)$`), (m) => `第${m[1]}集团军`],
  [new RegExp(`^${ORD} (Corps|Army Corps)$`), (m) => `第${m[1]}军`],
  [new RegExp(`^${ORD} (Army Group|Area Army)$`), (m) => `第${m[1]}${m[2] === 'Area Army' ? '方面军' : '集团军群'}`],
  [new RegExp(`^${ORD} Army Corps$`), (m) => `第${m[1]}军`],
  [/^([IVXLC]+|\d+)(?:\.|e|re)? (Army|Armée|Armee|Armata)$/, (m) => `第${num(m[1])}集团军`],
  [/^(?:Heeresgruppe|HGr) ([A-Z\d]+)$/, (m) => `${m[1]}集团军群`],
  // wars and alliances between two nations: "Chinese–Japanese War" → 中日战争
  [/^([A-Za-z]+)–([A-Za-z]+) (War|Alliance|Pact|Ceasefire|Accord|Agreement)$/, (m) => {
    const a = ADJ_SHORT[m[1]], b = ADJ_SHORT[m[2]];
    if (!a || !b) return null;
    return a + b + { War: '战争', Alliance: '同盟', Pact: '条约', Ceasefire: '停火协定', Accord: '协定', Agreement: '协议' }[m[3]]!;
  }],
  // a name made by the game
  [/^\p{Lu}[\p{L}'-]+ \p{Lu}[\p{L}'-]+$/u, (m) => generatedName(m[0])],
  // a title before a name: "General Wu Peifu", "Adm. Tōgō"
  [/^(General|Admiral|Adm\.|Marshal|Colonel|Prince|President|Premier) (.+)$/, (m, part) => {
    const who = known(part, m[2]);
    if (who === null) return null;
    return who + { General: '将军', Admiral: '海军将领', 'Adm.': '海军将领', Marshal: '元帅', Colonel: '上校', Prince: '亲王', President: '总统', Premier: '总理' }[m[1]]!;
  }],
  // a political current's seats and stance in a vote: "Liberal 31% against"
  [/^(Liberal|Conservative|Socialist|Nationalist) (\d+)% (for|against|split)$/, (m) => `${CATALOG[m[1]]}${m[2]}%${{ for: '赞成', against: '反对', split: '意见分歧' }[m[3]]}`],
  // a chamber's verdict on a measure, its name and rule in brackets: "Genrō (Elder Statesmen) (must approve (majority)): 78% in favour"
  [/^(.+) \((must approve \(majority\)|may veto \(two-thirds overrides\)|advises|decides)\): (\d+)% in favour$/, (m, part) => `${part(m[1])}（${part(m[2])}）：${m[3]}%赞成`],
  // a party's share of the seats: "Kenseikai 25%"
  [/^(.+?) (\d+(?:\.\d+)?)%$/, (m) => { const w = whole(m[1]); return w === null ? null : `${w} ${m[2]}%`; }],
  // "328万 of 687万", "3 of 5"
  [/^([−+$\d.,%万亿]+) of ([−+$\d.,%万亿]+)$/, (m, part) => `${part(m[1])}／${part(m[2])}`],
  // "Liberal support", "{0} support"
  [/^(Liberal|Conservative|Socialist|Nationalist) support$/, (m) => `${CATALOG[m[1]]}支持`],
  ...compile([...ENGINE_T, ...UI1_T, ...UI2_T, ...UI3_T, ...UI4_T, ...UI5_T, ...PLANS_T]),
  // "the Beiyang Fleet", "The Yangtze" (last: a template that knows the whole sentence comes first)
  [/^[Tt]he (.+)$/s, (m, part) => known(part, m[1])],
];

// ---- finding the rules that can apply ------------------------------------------------------------------------------

/** Each template filed under the longest word of its fixed text; the rules without one are always tried. */
const ALWAYS: number[] = [];
const BY_WORD = new Map<string, number[]>();
RULES.forEach(([, , need], i) => {
  const words = need?.match(/[A-Za-z]{2,}/g);
  if (!words) { ALWAYS.push(i); return; }
  const w = words.reduce((a, b) => (b.length > a.length ? b : a));
  let list = BY_WORD.get(w);
  if (!list) BY_WORD.set(w, (list = []));
  list.push(i);
});

/** The rules worth trying on a text, in their order. */
export function rulesFor(core: string): Rule[] {
  const idx = new Set(ALWAYS);
  const words = core.match(/[A-Za-z]{2,}/g);
  if (words) for (const w of words) { const l = BY_WORD.get(w); if (l) for (const i of l) idx.add(i); }
  return [...idx].sort((a, b) => a - b).map((i) => RULES[i]);
}
