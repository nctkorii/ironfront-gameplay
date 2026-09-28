import { useEffect, useRef } from 'preact/hooks';
import { useStore } from '../app/store';
import { boot } from '../app/controller';
import { Loading, MainMenu, NationSelect } from './Menu';
import { BottomRight, Feed, GameOver, HoverPreview, SideNav, Toasts, TooltipLayer, TopBar } from './Hud';
import { ProvincePanel, UnitsPanel } from './ProvincePanel';
import { Panels } from './Panels';
import { EventModal } from './EventModal';

export function App() {
  const canvas = useRef<HTMLCanvasElement>(null);
  const overlay = useRef<HTMLDivElement>(null);
  const s = useStore();
  useEffect(() => {
    boot(canvas.current!, overlay.current!).catch((e) => {
      console.error(e);
      s.set({ screen: 'loading', error: `Could not start: ${e?.message ?? e}` });
    });
  }, []);
  const screen = s.ui.screen;
  return (
    <div class={`app screen-${screen}`}>
      <canvas ref={canvas} class="map-canvas" />
      <div ref={overlay} class={`overlay ${screen === 'game' ? '' : 'hide-badges'}`} />
      {screen === 'loading' && <Loading />}
      {screen === 'menu' && <MainMenu />}
      {screen === 'select' && s.cat && <NationSelect />}
      {screen === 'game' && s.v?.me && (
        <>
          <TopBar />
          <SideNav />
          <Panels />
          <ProvincePanel />
          <UnitsPanel />
          <Feed />
          <BottomRight />
          <EventModal />
          <HoverPreview />
          <GameOver />
          {s.ui.processing && <div class="processing" />}
        </>
      )}
      <Toasts />
      <TooltipLayer />
    </div>
  );
}
