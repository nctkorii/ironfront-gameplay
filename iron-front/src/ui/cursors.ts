// Map cursors that say what a right-click will do with the selected troops before it is done: march, march (a long
// way), attack, enter the town, besiege it, embark, land, storm a beach, deal with another formation, follow, support,
// scout — or that it cannot be done. Drawn here in Iron Front's own manner: brass on a dark outline.

export type CommandKind =
  | 'move' | 'moveFar' | 'attack' | 'enter' | 'attackCity' | 'embark' | 'disembark' | 'amphibious'
  | 'formation' | 'support' | 'follow' | 'recon' | 'waypoint' | 'invalid';

const GOLD = '#f0c35a', RED = '#e8553e', BLUE = '#7cc4ff', INK = '#14110c';

/** One glyph: drawn twice, a thick dark outline under the coloured stroke, so it reads on any ground. */
function glyph(body: string, color: string, hot: [number, number] = [16, 16]) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32" viewBox="0 0 32 32" fill="none" stroke-linecap="round" stroke-linejoin="round">`
    + `<g stroke="${INK}" stroke-width="5">${body}</g><g stroke="${color}" stroke-width="2.2">${body}</g></svg>`;
  return `url("data:image/svg+xml;utf8,${encodeURIComponent(svg)}") ${hot[0]} ${hot[1]}, crosshair`;
}

const BODIES: Record<CommandKind, [string, string, [number, number]?]> = {
  // an arrowhead pointing on, with a short shaft
  move: ['<path d="M5 27L22 10"/><path d="M12 9h11v11"/>', GOLD, [24, 8]],
  // the same, its shaft dashed: a march of several days
  moveFar: ['<path d="M5 27l3-3M11 21l3-3M17 15l5-5"/><path d="M12 9h11v11"/>', GOLD, [24, 8]],
  // crossed bayonets
  attack: ['<path d="M6 6l20 20M26 6L6 26"/><path d="M6 6l4 1M6 6l1 4M26 6l-4 1M26 6l-1 4"/>', RED],
  // a town gate: an arch with its doors open
  enter: ['<path d="M7 27V12l9-6 9 6v15"/><path d="M12 27v-8a4 4 0 0 1 8 0v8"/>', GOLD],
  // a tower under attack: battlements and crossed lines before it
  attackCity: ['<path d="M8 27V11h3V8h3v3h4V8h3v3h3v16"/><path d="M11 18l10 7M21 18l-10 7"/>', RED],
  // an anchor
  embark: ['<path d="M16 5v22"/><circle cx="16" cy="7.5" r="2.5"/><path d="M11 12h10"/><path d="M6 19c1 5 5 8 10 8s9-3 10-8"/>', BLUE],
  // a boat at the shore with an arrow ashore
  disembark: ['<path d="M4 18h16l-3 5H7z"/><path d="M18 12h10M24 8l4 4-4 4"/>', BLUE],
  // a landing craft, bow ramp down, onto the beach (and a red mark: an opposed landing)
  amphibious: ['<path d="M3 20h17l4-6"/><path d="M5 20l2 5h11l2-5"/><path d="M26 9l3 3M29 9l-3 3"/>', RED],
  // two formations side by side
  formation: ['<rect x="4" y="9" width="11" height="9" rx="1"/><rect x="17" y="14" width="11" height="9" rx="1"/>', GOLD],
  // a shield
  support: ['<path d="M16 4l10 4v7c0 7-5 11-10 13-5-2-10-6-10-13V8z"/><path d="M16 9v14"/>', GOLD],
  // two chevrons, one behind the other
  follow: ['<path d="M6 10l7 6-7 6"/><path d="M16 10l7 6-7 6"/>', GOLD],
  // binoculars
  recon: ['<circle cx="9.5" cy="20" r="5"/><circle cx="22.5" cy="20" r="5"/><path d="M12 15l1-7h6l1 7"/>', GOLD],
  // a flag on a pole with a plus: add a waypoint
  waypoint: ['<path d="M8 28V5"/><path d="M8 6h13l-3 4 3 4H8"/><path d="M23 21v8M19 25h8"/>', GOLD, [8, 28]],
  // a ring with a bar through it
  invalid: ['<circle cx="16" cy="16" r="10"/><path d="M9 9l14 14"/>', RED],
};

const cache = new Map<CommandKind, string>();

/** The CSS cursor for a command. */
export function cursorFor(kind: CommandKind): string {
  let c = cache.get(kind);
  if (!c) {
    const [body, color, hot] = BODIES[kind];
    c = glyph(body, color, hot);
    cache.set(kind, c);
  }
  return c;
}

/** A short label for each command (the hover card's title). */
export const COMMAND_LABEL: Record<CommandKind, string> = {
  move: 'March', moveFar: 'March (several days)', attack: 'Attack', enter: 'Enter the town', attackCity: 'Assault the town',
  embark: 'Embark', disembark: 'Land', amphibious: 'Amphibious assault', formation: 'Formation orders', support: 'Support',
  follow: 'Follow', recon: 'Reconnoitre', waypoint: 'Add waypoint', invalid: 'Cannot',
};
