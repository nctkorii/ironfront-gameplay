// The game in English or in Mandarin Chinese (简体中文). The engine and the interface are written in English; in Chinese
// every piece of text on the screen is translated where it is shown, so the game's data (identifiers, states, names
// the rules compare) stays exactly as it is. Three layers:
//   - a dictionary of whole phrases (names, events, the catalog, the interface), English → Chinese;
//   - rules for text built at run time ("Peking falls to …", "3 divisions", "13 February 1912"), whose captured parts
//     are translated in turn;
//   - a watcher on the page that translates every text node and tooltip as it appears or changes.
// Places drawn into textures (the realm names on the map) call tr() directly.
import { DICT, RULES, rulesFor } from './zh';

export type Lang = 'en' | 'zh';
const KEY = 'iron-front:lang';

function initialLang(): Lang {
  try {
    const v = localStorage.getItem(KEY);
    if (v === 'en' || v === 'zh') return v;
  } catch {
    /* storage may be unavailable */
  }
  return typeof navigator !== 'undefined' && /^zh\b/i.test(navigator.language) ? 'zh' : 'en';
}

export const lang: Lang = initialLang();
export const zh = lang === 'zh';

/** Switch the language (the page reloads: everything on screen is then built in the new language). */
export function setLang(l: Lang) {
  if (l === lang) return;
  try {
    localStorage.setItem(KEY, l);
  } catch {
    /* ignore */
  }
  location.reload();
}

// ---- translating a piece of text --------------------------------------------------------------------------------

const cache = new Map<string, string>();
/** Text with no translation (shown in English), for finding gaps while developing. */
export const missing = new Set<string>();

/** Chinese full-width punctuation for a trailing mark. */
const PUNCT: Record<string, string> = { '.': '。', '!': '！', '?': '？', ':': '：', ';': '；', ',': '，', '…': '……' };

const hasLatin = /[A-Za-z]/;

/**
 * Numbers in the Chinese manner: money and counts in 万 and 亿 ($48.5M → $4850万, 3.28M → 328万, 120k → 12万), barrels
 * in 桶, thousands separators kept.
 */
export function zhNumbers(s: string): string {
  const unit = (v: number) => {
    const a = Math.abs(v);
    if (a >= 1e8) return trim((v / 1e8).toFixed(a >= 1e10 ? 0 : 2)) + '亿';
    if (a >= 1e4) return trim((v / 1e4).toFixed(a >= 1e6 ? 0 : a >= 1e5 ? 1 : 2)) + '万';
    return String(Math.round(v));
  };
  const trim = (x: string) => (x.includes('.') ? x.replace(/0+$/, '').replace(/\.$/, '') : x);
  return s
    .replace(/(\d[\d,]*(?:\.\d+)?)\s?([KkMBT])\b(\s?bbl)?/g, (_m, n: string, u: string, b: string) => {
      const v = parseFloat(n.replace(/,/g, '')) * ({ K: 1e3, k: 1e3, M: 1e6, B: 1e9, T: 1e12 } as Record<string, number>)[u];
      return unit(v) + (b ? '桶' : '');
    })
    .replace(/(\d[\d,]*(?:\.\d+)?)\s?bbl\b/g, '$1桶');
}

/** Translate a piece of text into the current language (unchanged in English, or when no translation is known). */
let depth = 0;

export function tr(s: string): string {
  if (!zh || !s) return s;
  const hit = cache.get(s);
  if (hit !== undefined) return hit;
  depth++;
  let out: string;
  try {
    out = translate(s);
  } finally {
    depth--;
  }
  if (cache.size > 30000) cache.clear();
  cache.set(s, out);
  return out;
}

function translate(s: string): string {
  // keep the surrounding white space (and read runs of spaces inside as one)
  const lead = s.match(/^\s*/)![0], tail = s.match(/\s*$/)![0];
  const core = s.slice(lead.length, s.length - tail.length).replace(/ {2,}/g, ' ');
  if (!core) return s;
  if (!hasLatin.test(core)) return lead + zhNumbers(core) + tail;
  // keys and short codes ("F1", "B", "INF") stay as they are
  if (/^[\p{Lu}0-9]{1,3}$/u.test(core)) return DICT.has(core) ? lead + DICT.get(core)! + tail : s;
  const t = phrase(core);
  if (t !== null) return lead + t + tail;
  // (only whole texts: the pieces tried along the way are not gaps)
  if (import.meta.env.DEV && depth === 1 && core.length < 400) missing.add(core);
  return s;
}

/** A whole phrase: the dictionary, then the rules, then the phrase taken apart at its seams. Null when unknown. */
function phrase(core: string): string | null {
  const d = DICT.get(core) ?? DICT.get(core[0].toUpperCase() + core.slice(1));
  if (d !== undefined) return d;
  // a bullet or a mark before the phrase ("• …", "⚠ …", "✓ …")
  const mark = core.match(/^([•⚠✓✗▲▼→←·×+]\s?)(.+)$/s);
  if (mark) {
    const inner = phrase(mark[2]);
    if (inner !== null) return mark[1] + inner;
  }
  // a sentence: the phrase without its full stop (so a template's last part does not swallow it)
  const p = core.match(/^(.*?)([.!?:…])$/s);
  if (p && p[1]) {
    const inner = phrase(p[1]);
    if (inner !== null) return inner + PUNCT[p[2]];
  }
  // clauses joined by semicolons, each translated on its own
  if (core.includes('; ')) {
    const out = core.split('; ').map((b) => whole(b));
    if (out.every((x) => x !== null)) return out.join('；');
  }
  // "a heading: its text", when both halves are known
  const kv = core.match(/^([^:]{1,60}): (.+)$/s);
  if (kv) {
    const k = phrase(kv[1]), v = k === null ? null : whole(kv[2]);
    if (k !== null && v !== null) return k + '：' + v;
  }
  for (const [re, to, need] of rulesFor(core)) {
    if (need && !core.includes(need)) continue;
    const m = re.exec(core);
    if (!m) continue;
    const r = typeof to === 'string' ? to.replace(/\{(\d)\}/g, (_x, i: string) => part(m[+i] ?? '')) : to(m, part);
    if (r !== null) return r;
  }
  // seams: "a · b", "a — b", "a: b", "a (b)", "a / b", "a, b"
  for (const sep of [' · ', ' — ', ' – ', ' | ', ' / ']) {
    if (core.includes(sep)) {
      const bits = core.split(sep);
      const out = bits.map((b) => whole(b));
      if (out.every((x) => x !== null)) return out.join(sep === ' — ' ? '——' : sep);
    }
  }
  const par = core.match(/^(.+?) \(([^()]+)\)$/);
  if (par) {
    const a = phrase(par[1]), b = whole(par[2]);
    if (a !== null && b !== null) return a + '（' + b + '）';
  }
  if (core.includes(', ')) {
    const bits = core.split(', ');
    const out = bits.map((b) => whole(b));
    if (out.every((x) => x !== null)) return out.join('、');
  }
  // numbers and amounts on their own ("$48.5M", "3.28M", "−5,694 bbl", "+2.1")
  if (/^[−+\-$€£¥]?\s?[\d.,]+\s?[KkMBT%]?(\s?bbl)?(\/mo|\/yr)?$/.test(core)) return zhNumbers(core).replace('/mo', '/月').replace('/yr', '/年');
  return null;
}

/** A part that must be translated, unless it is a name or a number: null when it is English words left untranslated. */
export function whole(s: string): string | null {
  const t = tr(s);
  if (t !== s) return t;
  if (!hasLatin.test(s)) return zhNumbers(s);
  // keys and codes ("F1", "C") and names stay as they are
  return /^[A-Z0-9][A-Z0-9+\-]{0,3}$/.test(s.trim()) || isName(s.trim()) ? s : null;
}

/**
 * A name the dictionary may not know (a generated minister, a renamed formation): two or more capitalised words, none
 * of them a common word of a title ("Gold Strike", "Haiyuan Earthquake" are not names).
 */
const NAME = /^\p{Lu}[\p{L}'’.\-]*(?: (?:(?:of|the|de|du|von|al) )*\p{Lu}[\p{L}'’.\-]*)+$/u;
const TITLE_WORDS = new Set(('Army Navy Fleet Corps Division Brigade Regiment Squadron Wing Group War Battle Treaty Alliance Pact Accord Peace Law Bill Act ' +
  'Reform Programme Party Government Republic Empire Kingdom State Council Committee Assembly Strike Boom Panic Rally Scandal Disaster Earthquake ' +
  'Flood Floods Famine Fire Plague Epidemic Typhoon Hurricane Cyclone Incident Uprising Revolution Rebellion Expedition Campaign Crisis Conference ' +
  'Railway Line Road Station River Strait Bay Sea Island Islands Mountains Province Chief Minister Head Interior Security Foreign Finance Staff ' +
  'Reserve Reserves Supply Order Orders Attack Defence Victory Defeat Harvest Emigration Breakthrough Reform Outrage New Old Great Grand').split(' '));
const isName = (s: string) => NAME.test(s) && !s.split(' ').some((w) => TITLE_WORDS.has(w));

/** A captured part of a rule: translated if it can be, numbers converted, otherwise left as it is. */
function part(s: string): string {
  if (!s) return s;
  const t = tr(s);
  return t === s ? zhNumbers(s) : t;
}

// ---- the page --------------------------------------------------------------------------------------------------

/** What we last wrote into each text node (so our own writes are not translated again). */
const written = new WeakMap<Node, string>();
/** The English each text node last held, for elements made of several text nodes ("Battle of ", "Peking"). */
const english = new WeakMap<Node, string>();
const ATTRS = ['data-tip', 'title', 'placeholder', 'aria-label'];

function skip(el: Element | null): boolean {
  for (let e = el; e; e = e.parentElement) {
    const tag = e.tagName;
    if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'TEXTAREA' || tag === 'INPUT') return true;
    if (e.getAttribute('translate') === 'no' || e.hasAttribute('data-notr')) return true;
  }
  return false;
}

function textNode(node: Text) {
  const v = node.data;
  if (written.get(node) === v) return;
  english.set(node, v);
  const el = node.parentElement;
  if (!el || skip(el)) return;
  const kids = el.childNodes;
  if (kids.length > 1) {
    // an element made only of text nodes is translated as one phrase (word order differs in Chinese)
    let all = true;
    for (let i = 0; i < kids.length; i++) if (kids[i].nodeType !== 3) { all = false; break; }
    if (all) {
      let joined = '';
      for (let i = 0; i < kids.length; i++) joined += english.get(kids[i]) ?? (kids[i] as Text).data;
      const out = tr(joined);
      if (out !== joined) {
        for (let i = 0; i < kids.length; i++) {
          const t = kids[i] as Text;
          const val = i === 0 ? out : '';
          if (!english.has(t)) english.set(t, t.data);
          if (t.data !== val) t.data = val;
          written.set(t, val);
        }
        return;
      }
    }
  }
  const out = tr(v);
  if (out !== v) {
    node.data = out;
    written.set(node, out);
  }
}

const writtenAttr = new WeakMap<Element, Map<string, string>>();

function attr(el: Element, name: string) {
  const v = el.getAttribute(name);
  if (v == null || !hasLatin.test(v)) return;
  const mine = writtenAttr.get(el);
  if (mine?.get(name) === v) return;
  const out = v.split('\n').map((line) => tr(line)).join('\n');
  if (out === v) return;
  el.setAttribute(name, out);
  let m = mine;
  if (!m) writtenAttr.set(el, (m = new Map()));
  m.set(name, out);
}

/** The table tooltips carry their rows as JSON. */
function tipx(el: Element) {
  const v = el.getAttribute('data-tipx');
  if (!v || !hasLatin.test(v)) return;
  const mine = writtenAttr.get(el);
  if (mine?.get('data-tipx') === v) return;
  try {
    const j = JSON.parse(v) as { t: string; r: [string, string, string?][]; n?: string };
    j.t = tr(j.t);
    j.r = j.r.map(([a, b, c]) => [tr(a), tr(b), c]);
    if (j.n) j.n = tr(j.n);
    const out = JSON.stringify(j);
    el.setAttribute('data-tipx', out);
    let m = mine;
    if (!m) writtenAttr.set(el, (m = new Map()));
    m.set('data-tipx', out);
  } catch {
    /* not ours */
  }
}

function walk(root: Node) {
  if (root.nodeType === 3) { textNode(root as Text); return; }
  if (root.nodeType !== 1) return;
  const el = root as Element;
  if (skip(el)) return;
  for (const a of ATTRS) if (el.hasAttribute(a)) attr(el, a);
  if (el.hasAttribute('data-tipx')) tipx(el);
  const tw = document.createTreeWalker(el, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
  for (let n = tw.nextNode(); n; n = tw.nextNode()) {
    if (n.nodeType === 3) textNode(n as Text);
    else {
      const e = n as Element;
      for (const a of ATTRS) if (e.hasAttribute(a)) attr(e, a);
      if (e.hasAttribute('data-tipx')) tipx(e);
    }
  }
}

/** Translate the page as it is built and changed (in Chinese only). */
export function startLocalizer(root: Node = document.body) {
  document.documentElement.lang = zh ? 'zh-CN' : 'en';
  document.documentElement.classList.toggle('lang-zh', zh);
  if (!zh) return;
  walk(root);
  new MutationObserver((list) => {
    for (const m of list) {
      if (m.type === 'characterData') textNode(m.target as Text);
      else if (m.type === 'attributes') {
        const el = m.target as Element;
        if (m.attributeName === 'data-tipx') tipx(el);
        else attr(el, m.attributeName!);
      } else m.addedNodes.forEach((n) => walk(n));
    }
  }).observe(root, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: [...ATTRS, 'data-tipx'] });
  if (import.meta.env.DEV) (window as any).__i18n = { missing, tr, rules: RULES, dict: DICT };
}
