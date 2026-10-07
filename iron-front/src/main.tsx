import { render } from 'preact';
import { App } from './ui/App';
import './styles.css';
import './hud.css';
import './hoi.css';
import './i18n/zh.css';
import { startLocalizer } from './i18n';

// The game owns the mouse and the trackpad: no browser context menu on right-click, and no page zoom from a pinch or
// ctrl+wheel anywhere in the window. A wheel or pinch over the map's own markers (divisions, fleets, towns, names)
// zooms the map, as it would over the bare map.
const editable = (t: EventTarget | null) => t instanceof HTMLElement && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName));
document.addEventListener('contextmenu', (e) => { if (!editable(e.target)) e.preventDefault(); });
window.addEventListener(
  'wheel',
  (e) => {
    const t = e.target as HTMLElement | null;
    const canvas = document.querySelector('canvas');
    const overMap = !!t && !!canvas && t !== canvas && !!t.closest?.('.overlay');
    if (overMap) {
      e.preventDefault();
      canvas!.dispatchEvent(new WheelEvent('wheel', e));
    } else if (e.ctrlKey) e.preventDefault(); // a pinch over a panel: never zoom the page
  },
  { passive: false, capture: true },
);
// Safari's own pinch gestures
for (const ev of ['gesturestart', 'gesturechange', 'gestureend']) document.addEventListener(ev, (e) => e.preventDefault(), { passive: false } as AddEventListenerOptions);
window.addEventListener('keydown', (e) => {
  if ((e.ctrlKey || e.metaKey) && ['+', '=', '-', '_', '0'].includes(e.key)) e.preventDefault();
});

render(<App />, document.getElementById('root')!);
// in Chinese, every piece of text is translated as it appears (see i18n/index.ts)
startLocalizer(document.body);
