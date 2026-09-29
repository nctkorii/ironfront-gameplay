// Procedural portraits of generals and officials: an engraved bust in a period uniform of their army, drawn from a
// hash of their name — face, hair, moustache or beard, cap, collar and decorations. Original artwork, generated.

interface Uniform {
  coat: string;
  collar: string;
  cap: string;
  band: string;
  badge: string;
}

const UNIFORMS: Record<string, Uniform> = {
  GER: { coat: '#6b7058', collar: '#b33a2c', cap: '#5f6450', band: '#b33a2c', badge: '#d9c27a' },
  AUH: { coat: '#8b95a0', collar: '#c9a23a', cap: '#7c8690', band: '#26282c', badge: '#d9c27a' },
  FRA: { coat: '#6f86a0', collar: '#c9a23a', cap: '#2f3d66', band: '#a8342c', badge: '#e2c46a' },
  GBR: { coat: '#8a7a4e', collar: '#a8342c', cap: '#7c6e46', band: '#a8342c', badge: '#e2c46a' },
  USA: { coat: '#6a6a3e', collar: '#c9a23a', cap: '#5e5e38', band: '#3a2e1e', badge: '#e2c46a' },
  RUS: { coat: '#6e6b45', collar: '#a8342c', cap: '#5f5c3a', band: '#a8342c', badge: '#e2c46a' },
  ITA: { coat: '#7a7d68', collar: '#2f4f8a', cap: '#6a6d5a', band: '#2f4f8a', badge: '#d9d6c8' },
  JAP: { coat: '#8b7d4f', collar: '#a8342c', cap: '#7a6c42', band: '#a8342c', badge: '#e8c24a' },
  OTT: { coat: '#8b7a52', collar: '#a8342c', cap: '#8b3a2c', band: '#8b3a2c', badge: '#e8c24a' },
};
const GENERIC: Uniform = { coat: '#6f6a52', collar: '#8a3a2c', cap: '#5e5a44', band: '#8a3a2c', badge: '#d9c27a' };

function hash(s: string) {
  let h = 2166136261;
  for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619);
  return h >>> 0;
}

function rng(seed: number) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const SKIN = ['#e8c4a4', '#dcb08c', '#d2a07c', '#c48e68', '#b47c58', '#9a6a48', '#e2bc98'];
const HAIR = ['#2a211a', '#3a2c20', '#5a4430', '#7a6448', '#a89880', '#c8c0b0', '#e0dcd4', '#1c1a18'];

const cache = new Map<string, string>();

/** An SVG portrait (64×72) for a person, by id; `tag` picks the uniform, `civil` a frock coat instead. */
export function portraitSvg(id: string, tag: string, opts: { civil?: boolean; year?: number } = {}): string {
  const key = `${id}|${tag}|${opts.civil ? 1 : 0}`;
  const hit = cache.get(key);
  if (hit) return hit;
  const r = rng(hash(id));
  const u = UNIFORMS[tag] ?? GENERIC;
  const asian = tag === 'JAP' || tag === 'CHI' || tag === 'KOR' || tag === 'SIA' || tag === 'MAN';
  const skin = asian ? SKIN[Math.floor(r() * 3) + 1] : SKIN[Math.floor(r() * SKIN.length)];
  const age = r();
  const hair = age > 0.7 ? HAIR[4 + Math.floor(r() * 3)] : HAIR[Math.floor(r() * (asian ? 2 : 5))];
  const faceW = 12.5 + r() * 3, faceH = 16 + r() * 2.5;
  const jaw = r();
  const beard = r();
  const glasses = r() < 0.12;
  const monocle = !glasses && !asian && r() < 0.06;
  const bald = age > 0.6 && r() < 0.5;
  const civil = !!opts.civil;
  const medals = civil ? 0 : Math.floor(r() * 4);
  const cx = 32, cy = 31;
  const parts: string[] = [];
  // plate: an engraved oval on toned paper
  parts.push(`<defs><radialGradient id="bg${key.length}" cx="50%" cy="40%" r="70%"><stop offset="0" stop-color="#d9ccaa"/><stop offset="1" stop-color="#8f8466"/></radialGradient>
    <clipPath id="cl${key.length}"><rect x="0" y="0" width="64" height="72" rx="4"/></clipPath></defs>`);
  parts.push(`<g clip-path="url(#cl${key.length})"><rect width="64" height="72" fill="url(#bg${key.length})"/>`);
  for (let i = 0; i < 9; i++) parts.push(`<path d="M${-4 + i * 9} 72 L${10 + i * 9} 0" stroke="rgba(60,48,30,0.08)" stroke-width="3"/>`);
  // shoulders and coat
  const coat = civil ? '#2c2a28' : u.coat;
  parts.push(`<path d="M4 72 C6 56 16 50 ${cx - 7} 48 L${cx + 7} 48 C48 50 58 56 60 72 Z" fill="${coat}" stroke="#1a1814" stroke-width="0.8"/>`);
  if (civil) {
    parts.push(`<path d="M${cx - 7} 48 L${cx} 60 L${cx + 7} 48 Z" fill="#e8e2d4"/>`);
    parts.push(`<path d="M${cx - 2.5} 50 L${cx} 57 L${cx + 2.5} 50 Z" fill="${r() < 0.5 ? '#3a2e2a' : '#5a2a2a'}"/>`);
  } else {
    // high collar with tabs, shoulder boards, buttons, decorations
    parts.push(`<path d="M${cx - 9} 46 L${cx + 9} 46 L${cx + 8} 52 L${cx - 8} 52 Z" fill="${coat}" stroke="#1a1814" stroke-width="0.6"/>`);
    parts.push(`<rect x="${cx - 8}" y="47.5" width="4.5" height="3.5" fill="${u.collar}"/><rect x="${cx + 3.5}" y="47.5" width="4.5" height="3.5" fill="${u.collar}"/>`);
    parts.push(`<rect x="10" y="53" width="10" height="3.2" rx="1" fill="${u.badge}" transform="rotate(-18 15 54)"/><rect x="44" y="53" width="10" height="3.2" rx="1" fill="${u.badge}" transform="rotate(18 49 54)"/>`);
    for (let b = 0; b < 3; b++) parts.push(`<circle cx="${cx}" cy="${56 + b * 5}" r="0.9" fill="${u.badge}"/>`);
    for (let m = 0; m < medals; m++) {
      const mx = cx - 14 + m * 4;
      parts.push(`<rect x="${mx - 1.3}" y="56" width="2.6" height="3" fill="${['#a8342c', '#2f4f8a', '#e2c46a', '#3a6a3a'][m % 4]}"/><circle cx="${mx}" cy="61" r="1.4" fill="${u.badge}"/>`);
    }
    if (r() < 0.35) parts.push(`<path d="M${cx + 10} 50 L${cx + 20} 60" stroke="${u.collar}" stroke-width="2.2"/>`); // sash
  }
  // neck and face
  parts.push(`<rect x="${cx - 4.5}" y="${cy + faceH * 0.55}" width="9" height="8" fill="${skin}"/>`);
  const jx = faceW * (0.72 + jaw * 0.12);
  parts.push(`<path d="M${cx - faceW} ${cy - 2} C${cx - faceW} ${cy - faceH} ${cx + faceW} ${cy - faceH} ${cx + faceW} ${cy - 2} C${cx + faceW} ${cy + faceH * 0.5} ${cx + jx * 0.6} ${cy + faceH * 0.9} ${cx} ${cy + faceH * 0.95} C${cx - jx * 0.6} ${cy + faceH * 0.9} ${cx - faceW} ${cy + faceH * 0.5} ${cx - faceW} ${cy - 2} Z" fill="${skin}" stroke="#3a2c20" stroke-width="0.7"/>`);
  // ears
  parts.push(`<ellipse cx="${cx - faceW - 0.5}" cy="${cy + 1}" rx="2" ry="3.2" fill="${skin}" stroke="#3a2c20" stroke-width="0.5"/><ellipse cx="${cx + faceW + 0.5}" cy="${cy + 1}" rx="2" ry="3.2" fill="${skin}" stroke="#3a2c20" stroke-width="0.5"/>`);
  // shading: an engraver's hatching down one side of the face
  parts.push(`<path d="M${cx + faceW * 0.35} ${cy - faceH * 0.6} C${cx + faceW} ${cy - faceH * 0.3} ${cx + faceW} ${cy + faceH * 0.4} ${cx + faceW * 0.2} ${cy + faceH * 0.9}" fill="none" stroke="rgba(60,40,20,0.25)" stroke-width="3.5"/>`);
  // eyes and brows
  const ey = cy - 1.5, ex = faceW * 0.42;
  parts.push(`<ellipse cx="${cx - ex}" cy="${ey}" rx="1.6" ry="1" fill="#2a2018"/><ellipse cx="${cx + ex}" cy="${ey}" rx="1.6" ry="1" fill="#2a2018"/>`);
  const brow = age > 0.6 ? HAIR[5] : hair;
  const bt = 0.9 + r() * 1.2;
  parts.push(`<path d="M${cx - ex - 3} ${ey - 3.4} q3 ${-1 - r()} 6 0" stroke="${brow}" stroke-width="${bt}" fill="none"/><path d="M${cx + ex - 3} ${ey - 3.4} q3 ${-1 - r()} 6 0" stroke="${brow}" stroke-width="${bt}" fill="none"/>`);
  if (glasses) parts.push(`<circle cx="${cx - ex}" cy="${ey}" r="3" fill="none" stroke="#2a2a2a" stroke-width="0.7"/><circle cx="${cx + ex}" cy="${ey}" r="3" fill="none" stroke="#2a2a2a" stroke-width="0.7"/><path d="M${cx - ex + 3} ${ey} h${2 * ex - 6}" stroke="#2a2a2a" stroke-width="0.6"/>`);
  if (monocle) parts.push(`<circle cx="${cx + ex}" cy="${ey}" r="3.2" fill="rgba(220,230,240,0.25)" stroke="#c9a24a" stroke-width="0.7"/><path d="M${cx + ex + 3} ${ey + 1} q3 6 -1 14" stroke="#c9a24a" stroke-width="0.4" fill="none"/>`);
  // nose and mouth
  parts.push(`<path d="M${cx} ${ey + 1} q${1.6 + r()} 5 -0.5 6.5" stroke="#6a4a34" stroke-width="0.8" fill="none"/>`);
  const my = cy + faceH * 0.42;
  // moustache / beard
  if (beard < 0.25) parts.push(`<path d="M${cx - 5.5} ${my - 1} q5.5 -3 11 0 q-5.5 1.5 -11 0z" fill="${hair}"/>`); // full moustache
  else if (beard < 0.4) parts.push(`<path d="M${cx - 8} ${my - 3} q4 3 8 1 q4 2 8 -1 q-3 3 -8 2 q-5 1 -8 -2z" fill="${hair}"/>`); // handlebar
  else if (beard < 0.5) parts.push(`<rect x="${cx - 2.2}" y="${my - 2.6}" width="4.4" height="2" fill="${hair}"/>`); // clipped
  else if (beard < 0.6) parts.push(`<path d="M${cx - faceW * 0.8} ${cy + 3} C${cx - faceW * 0.8} ${cy + faceH} ${cx + faceW * 0.8} ${cy + faceH} ${cx + faceW * 0.8} ${cy + 3} C${cx + 5} ${my + 2} ${cx - 5} ${my + 2} ${cx - faceW * 0.8} ${cy + 3} Z" fill="${hair}" opacity="0.92"/><path d="M${cx - 5} ${my - 1} q5 -2.5 10 0" stroke="${hair}" stroke-width="2" fill="none"/>`); // beard
  parts.push(`<path d="M${cx - 3} ${my + 1} q3 ${0.6 + r()} 6 0" stroke="#5a3424" stroke-width="0.9" fill="none"/>`);
  // hair and cap
  const capped = !civil && r() < 0.8;
  if (capped) {
    const capTop = cy - faceH - 4;
    const kepi = tag === 'FRA' && (opts.year ?? 1914) < 1935;
    if (kepi) {
      parts.push(`<path d="M${cx - faceW + 1} ${cy - faceH * 0.55} L${cx - faceW + 3} ${capTop} L${cx + faceW - 3} ${capTop} L${cx + faceW - 1} ${cy - faceH * 0.55} Z" fill="${u.band}" stroke="#1a1814" stroke-width="0.6"/>`);
      parts.push(`<rect x="${cx - faceW + 1}" y="${cy - faceH * 0.62}" width="${faceW * 2 - 2}" height="4" fill="${u.cap}"/>`);
      for (let k = 0; k < 3; k++) parts.push(`<path d="M${cx - faceW + 3} ${capTop + 3 + k * 2.2} H${cx + faceW - 3}" stroke="${u.badge}" stroke-width="0.6"/>`);
    } else {
      parts.push(`<ellipse cx="${cx}" cy="${capTop + 4}" rx="${faceW + 5}" ry="5.5" fill="${u.cap}" stroke="#1a1814" stroke-width="0.6"/>`);
      parts.push(`<path d="M${cx - faceW + 0.5} ${capTop + 4} L${cx - faceW + 1.5} ${cy - faceH * 0.55} L${cx + faceW - 1.5} ${cy - faceH * 0.55} L${cx + faceW - 0.5} ${capTop + 4} Z" fill="${u.cap}"/>`);
      parts.push(`<rect x="${cx - faceW + 1.4}" y="${cy - faceH * 0.72}" width="${faceW * 2 - 2.8}" height="3.4" fill="${u.band}"/>`);
      parts.push(`<path d="M${cx - faceW + 2} ${cy - faceH * 0.52} Q${cx} ${cy - faceH * 0.35} ${cx + faceW - 2} ${cy - faceH * 0.52}" stroke="#141210" stroke-width="2.4" fill="none"/>`);
      parts.push(tag === 'JAP' || tag === 'RUS' ? `<path d="M${cx} ${capTop + 2.4} l1 2.2 2.3 .2 -1.8 1.5 .6 2.2 -2.1 -1.2 -2.1 1.2 .6 -2.2 -1.8 -1.5 2.3 -.2z" fill="${u.badge}"/>` : `<circle cx="${cx}" cy="${cy - faceH * 0.64}" r="1.8" fill="${u.badge}"/>`);
    }
  } else if (!bald) {
    parts.push(`<path d="M${cx - faceW - 0.5} ${cy - 1} C${cx - faceW - 1} ${cy - faceH - 3} ${cx + faceW + 1} ${cy - faceH - 3} ${cx + faceW + 0.5} ${cy - 1} C${cx + faceW - 2} ${cy - faceH * 0.55} ${cx - faceW * 0.2} ${cy - faceH * 0.75} ${cx - faceW - 0.5} ${cy - 1} Z" fill="${hair}"/>`);
    if (r() < 0.5) parts.push(`<path d="M${cx - 2} ${cy - faceH + 0.5} q-3 3 -8 3" stroke="#1a1410" stroke-width="0.5" fill="none" opacity="0.6"/>`);
  } else {
    parts.push(`<path d="M${cx - faceW - 0.5} ${cy - 1} C${cx - faceW - 1} ${cy - 7} ${cx - faceW + 2} ${cy - 9} ${cx - faceW + 3} ${cy - 8}" stroke="${hair}" stroke-width="2.4" fill="none"/><path d="M${cx + faceW + 0.5} ${cy - 1} C${cx + faceW + 1} ${cy - 7} ${cx + faceW - 2} ${cy - 9} ${cx + faceW - 3} ${cy - 8}" stroke="${hair}" stroke-width="2.4" fill="none"/>`);
  }
  // an engraved vignette
  parts.push(`<rect width="64" height="72" fill="none" stroke="rgba(40,30,15,0.45)" stroke-width="3"/></g>`);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 72">${parts.join('')}</svg>`;
  cache.set(key, svg);
  return svg;
}

const urls = new Map<string, string>();

/** A data URL for an <img> (counters use these: cheaper than inline SVG in hundreds of badges). */
export function portraitUrl(id: string, tag: string, opts: { civil?: boolean; year?: number } = {}): string {
  const key = `${id}|${tag}|${opts.civil ? 1 : 0}`;
  let u = urls.get(key);
  if (!u) urls.set(key, (u = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(portraitSvg(id, tag, opts))));
  return u;
}
