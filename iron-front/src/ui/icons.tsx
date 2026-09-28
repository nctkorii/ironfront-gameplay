// Minimal stroke icons (24×24 viewBox).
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
  economy: <><path d="M4 20V11M10 20V6M16 20v-8M22 20H2" /></>,
  military: <><path d="M14.5 3.5l6 6-9.5 9.5-6-6zM5 13l-2 2 6 6 2-2M12 7l5 5" /></>,
  diplomacy: <><path d="M7 11l3-3 3 2 4-4 4 4-6 6-3-2-3 3z" /><path d="M3 11l4 0 6 6" /></>,
  wars: <><path d="M5 19L19 5M15 5h4v4M5 5l14 14M5 15v4h4" /></>,
  ledger: <><rect x="4" y="3" width="16" height="18" rx="2" /><path d="M8 8h8M8 12h8M8 16h5" /></>,
  log: <><path d="M4 5h16M4 10h16M4 15h10M4 20h7" /></>,
  help: <><circle cx="12" cy="12" r="9" /><path d="M9.5 9.5a2.5 2.5 0 015 .5c0 1.5-2.5 2-2.5 3.5M12 17h.01" /></>,
  save: <><path d="M5 3h11l3 3v15H5z" /><path d="M8 3v5h7V3M8 21v-7h8v7" /></>,
  menu: <><path d="M4 7h16M4 12h16M4 17h16" /></>,
  close: <><path d="M6 6l12 12M18 6L6 18" /></>,
  oil: <><path d="M12 3c3 4.5 6 7.7 6 11a6 6 0 01-12 0c0-3.3 3-6.5 6-11z" /></>,
  navy: <><path d="M3 16l2 4h14l2-4zM6 16V11h12v5M12 11V4M9 7h6" /></>,
  air: <><path d="M21 15l-8-3V5.5a1.5 1.5 0 00-3 0V12l-8 3v2l8-2v4l-2 1.5V22l3.5-1 3.5 1v-1.5L13 19v-4l8 2z" /></>,
  fort: <><path d="M4 21V9h3V6h3v3h4V6h3v3h3v12zM10 21v-5h4v5" /></>,
  rail: <><path d="M7 3l-3 18M17 3l3 18M5.5 8h13M4.8 14h14.4" /></>,
  build: <><path d="M14 6l4 4-9 9H5v-4zM16 4l4 4" /></>,
  target: <><circle cx="12" cy="12" r="8" /><circle cx="12" cy="12" r="3" /><path d="M12 2v4M12 18v4M2 12h4M18 12h4" /></>,
  flag: <><path d="M5 21V4M5 4c4-2 7 2 11 0v8c-4 2-7-2-11 0" /></>,
  up: <><path d="M12 19V5M6 11l6-6 6 6" /></>,
  globe: <><circle cx="12" cy="12" r="9" /><path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18" /></>,
};

export function Icon({ name, size = 18, class: cls }: { name: keyof typeof paths | string; size?: number; class?: string }) {
  return (
    <svg class={cls} width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
      {paths[name] ?? paths.help}
    </svg>
  );
}
