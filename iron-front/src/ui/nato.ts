// NATO-style unit symbols (after APP-6): a frame with the arm's sign inside — the cross of the infantry, the sash of
// the cavalry, the gun's dot, the tank's track, wheels under the infantry cross for motorised troops, a hull at sea.

export type Arm = 'inf' | 'cav' | 'art' | 'tank' | 'mot' | 'sea';

const FRAME = '<rect x="1" y="1" width="22" height="14" fill="var(--nato-fill, #d9e2ea)" stroke="currentColor" stroke-width="1.6"/>';

const SIGN: Record<Arm, string> = {
  inf: '<path d="M1 1L23 15M23 1L1 15" stroke="currentColor" stroke-width="1.4"/>',
  cav: '<path d="M1 15L23 1" stroke="currentColor" stroke-width="1.6"/>',
  art: '<circle cx="12" cy="8" r="3" fill="currentColor"/>',
  tank: '<rect x="5" y="4.5" width="14" height="7" rx="3.5" fill="none" stroke="currentColor" stroke-width="1.5"/>',
  mot: '<path d="M1 1L23 15M23 1L1 15" stroke="currentColor" stroke-width="1.3"/><circle cx="8" cy="13.2" r="1.3" fill="currentColor"/><circle cx="16" cy="13.2" r="1.3" fill="currentColor"/>',
  sea: '<path d="M4 9h16l-3 4H7z" fill="currentColor"/><path d="M9 9V5h5v4M12 5V3" stroke="currentColor" stroke-width="1.2" fill="none"/>',
};

export function natoSvg(arm: string) {
  const a = (arm in SIGN ? arm : 'inf') as Arm;
  return `<svg class="nato" viewBox="0 0 24 16" aria-hidden="true">${FRAME}${SIGN[a]}</svg>`;
}
