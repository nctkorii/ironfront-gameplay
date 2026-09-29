import { useEffect, useRef } from 'preact/hooks';
import { useStore } from '../app/store';
import { boot } from '../app/controller';
import { Loading, MainMenu, NationSelect } from './Menu';
import { Feed, GameOver, HoverPreview, MapModes, SideNav, Toasts, TooltipLayer, TopBar } from './Hud';
import { ProvincePanel } from './ProvincePanel';
import { ArmyPanel } from './ArmyPanel';
import { FleetPanel, WingPanel } from './NavalAirPanels';
import { ContextMenuView, TransferDialog } from './Popups';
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
    <div class={`app screen-${screen} ${s.ui.roads.build ? 'building' : ''}`}>
      <canvas ref={canvas} class="map-canvas" />
      <div ref={overlay} class={`overlay ${screen === 'game' ? '' : 'hide-units'}`} />
      {screen === 'loading' && <Loading />}
      {screen === 'menu' && <MainMenu />}
      {screen === 'select' && s.cat && <NationSelect />}
      {screen === 'game' && s.v?.me && (
        <>
          <TopBar />
          <SideNav />
          <Panels />
          <div class="selection-dock">
            <ProvincePanel />
            {s.ui.selectedUnits.length > 0 && <ArmyPanel />}
            <FleetPanel />
            <WingPanel />
          </div>
          <ContextMenuView />
          <TransferDialog />
          <Feed />
          <MapModes />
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
