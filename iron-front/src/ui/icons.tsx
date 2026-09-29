// Stroke icons for the war-room interface (24×24 viewBox, drawn in currentColor).
import type { JSX } from 'preact';

const paths: Record<string, JSX.Element> = {
  money: <><circle cx="12" cy="12" r="8" /><path d="M14.5 9.5c-.5-1-1.5-1.5-2.5-1.5-1.7 0-2.8.9-2.8 2s1 1.6 2.8 2 2.8.9 2.8 2-1.1 2-2.8 2c-1.2 0-2.2-.6-2.6-1.6M12 6.5v11" /></>,
  industry: <><path d="M3 20V10l5 3V10l5 3V6h3v14z" /><path d="M16 6V3h3v17M3 20h18" /></>,
  manpower: <><circle cx="9" cy="8" r="3" /><path d="M3 20c0-3.3 2.7-6 6-6s6 2.7 6 6" /><circle cx="17" cy="9" r="2.3" /><path d="M16 14.2c2.8.3 5 2.6 5 5.8" /></>,
  pp: <><path d="M12 3l2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.4 6.8 19.1l1-5.8L3.5 9.2l5.9-.8z" /></>,
  stability: <><path d="M12 3l7 3v5c0 4.5-3 8.2-7 10-4-1.8-7-5.5-7-10V6z" /><path d="M9 12l2 2 4-4" /></>,
  warSupport: <><path d="M5 21V4M5 4h11l-2 4 2 4H5" /></>,
  research: <><path d="M9 3h6M10 3v6L4.5 18.5A1.7 1.7 0 006 21h12a1.7 1.7 0 001.5-2.5L14 9V3" /><path d="M7.5 14h9" /></>,
  politics: <><path d="M3 10l9-6 9 6M5 10v8M9.5 10v8M14.5 10v8M19 10v8M3 20h18" /></>,
  laws: <><path d="M12 3v18M5 21h14M6 7h12M6 7l-3 6a3 3 0 006 0zM18 7l-3 6a3 3 0 006 0z" /></>,
  cabinet: <><circle cx="12" cy="7" r="3.2" /><path d="M5.5 20c.6-3.8 3.2-6 6.5-6s5.9 2.2 6.5 6" /><path d="M10 14.5l2 2.5 2-2.5" /></>,
  economy: <><path d="M4 20V11M10 20V6M16 20v-8M22 20H2" /></>,
  trade: <><path d="M4 8h13l-3-3M20 16H7l3 3" /><circle cx="12" cy="12" r="1.2" /></>,
  military: <><path d="M14.5 3.5l6 6-9.5 9.5-6-6zM5 13l-2 2 6 6 2-2M12 7l5 5" /></>,
  army: <><path d="M6 9c0-3.5 2.7-6 6-6s6 2.5 6 6v1H6z" /><path d="M4 10h16M9 14h6M8 18h8M12 10v11" /></>,
  diplomacy: <><path d="M7 11l3-3 3 2 4-4 4 4-6 6-3-2-3 3z" /><path d="M3 11l4 0 6 6" /></>,
  wars: <><path d="M5 19L19 5M15 5h4v4M5 5l14 14M5 15v4h4" /></>,
  ledger: <><rect x="4" y="3" width="16" height="18" rx="2" /><path d="M8 8h8M8 12h8M8 16h5" /></>,
  log: <><path d="M4 5h16M4 10h16M4 15h10M4 20h7" /></>,
  help: <><circle cx="12" cy="12" r="9" /><path d="M9.5 9.5a2.5 2.5 0 015 .5c0 1.5-2.5 2-2.5 3.5M12 17h.01" /></>,
  save: <><path d="M5 3h11l3 3v15H5z" /><path d="M8 3v5h7V3M8 21v-7h8v7" /></>,
  menu: <><path d="M4 7h16M4 12h16M4 17h16" /></>,
  close: <><path d="M6 6l12 12M18 6L6 18" /></>,
  oil: <><path d="M12 3c3 4.5 6 7.7 6 11a6 6 0 01-12 0c0-3.3 3-6.5 6-11z" /></>,
  coal: <><path d="M4 16l3-6 5-2 5 3 3 5-4 4H8z" /><path d="M9 12l3 2 4-1" /></>,
  iron: <><path d="M4 18l4-10h8l4 10z" /><path d="M8 13h8" /></>,
  goods: <><path d="M3 8l9-4 9 4-9 4z" /><path d="M3 8v8l9 4 9-4V8M12 12v8" /></>,
  navy: <><path d="M3 16l2 4h14l2-4zM6 16V11h12v5M12 11V4M9 7h6" /></>,
  air: <><path d="M21 15l-8-3V5.5a1.5 1.5 0 00-3 0V12l-8 3v2l8-2v4l-2 1.5V22l3.5-1 3.5 1v-1.5L13 19v-4l8 2z" /></>,
  fort: <><path d="M4 21V9h3V6h3v3h4V6h3v3h3v12zM10 21v-5h4v5" /></>,
  rail: <><path d="M7 3l-3 18M17 3l3 18M5.5 8h13M4.8 14h14.4" /></>,
  road: <><path d="M8 3L4 21M16 3l4 18M12 4v3M12 10v3M12 16v3" /></>,
  build: <><path d="M14 6l4 4-9 9H5v-4zM16 4l4 4" /></>,
  target: <><circle cx="12" cy="12" r="8" /><circle cx="12" cy="12" r="3" /><path d="M12 2v4M12 18v4M2 12h4M18 12h4" /></>,
  flag: <><path d="M5 21V4M5 4c4-2 7 2 11 0v8c-4 2-7-2-11 0" /></>,
  up: <><path d="M12 19V5M6 11l6-6 6 6" /></>,
  globe: <><circle cx="12" cy="12" r="9" /><path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18" /></>,
  pause: <><path d="M8 5v14M16 5v14" /></>,
  play: <><path d="M7 4l13 8-13 8z" /></>,
  march: <><path d="M4 7l6 5-6 5M12 7l6 5-6 5" /></>,
  trench: <><path d="M2 16h20M4 16c2-5 14-5 16 0" /><path d="M8 13l-1.5-6M16 13l1.5-6M12 12V5" /></>,
  rest: <><path d="M4 18h16M6 18v-4h12v4M8 14V9h8v5" /></>,
  battle: <><path d="M4 4l16 16M20 4L4 20" /><path d="M4 8V4h4M20 8V4h-4" /></>,
  medal: <><circle cx="12" cy="15" r="5" /><path d="M9 3l3 7 3-7M12 13v4" /></>,
  ballot: <><rect x="4" y="9" width="16" height="12" rx="1" /><path d="M8 4h8v6H8zM10 15h4" /></>,
  factory: <><path d="M3 21V11l5 3v-3l5 3v-3l5 3V4h3v17z" /></>,
  settings: <><circle cx="12" cy="12" r="3" /><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9l2.1 2.1M17 17l2.1 2.1M4.9 19.1L7 17M17 7l2.1-2.1" /></>,
  locate: <><circle cx="12" cy="12" r="7" /><path d="M12 2v5M12 17v5M2 12h5M17 12h5" /></>,
  ship: <><path d="M3 15h18l-3 5H6z" /><path d="M7 15V9h10v6M12 9V4" /></>,
  train: <><rect x="5" y="3" width="14" height="13" rx="2" /><path d="M5 10h14M8 20l2-4M16 20l-2-4" /><circle cx="9" cy="13" r=".8" /><circle cx="15" cy="13" r=".8" /></>,
  star: <><path d="M12 3l2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.4 6.8 19.1l1-5.8L3.5 9.2l5.9-.8z" /></>,
  plus: <><path d="M12 5v14M5 12h14" /></>,
  check: <><path d="M5 12l4 4 10-10" /></>,
  undo: <><path d="M9 14L4 9l5-5" /><path d="M4 9h11a5 5 0 010 10h-3" /></>,
  curve: <><path d="M4 20c0-9 7-16 16-16" /><circle cx="4" cy="20" r="1.5" /><circle cx="20" cy="4" r="1.5" /></>,
  line: <><path d="M4 20L20 4" /><circle cx="4" cy="20" r="1.5" /><circle cx="20" cy="4" r="1.5" /></>,
  route: <><circle cx="5" cy="6" r="2" /><circle cx="19" cy="18" r="2" /><path d="M7 6h6a3 3 0 010 6h-2a3 3 0 000 6h6" /></>,
};

export function Icon({ name, size = 18, class: cls }: { name: keyof typeof paths | string; size?: number; class?: string }) {
  return (
    <svg class={cls} width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      {paths[name] ?? paths.help}
    </svg>
  );
}
