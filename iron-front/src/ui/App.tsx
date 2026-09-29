import { Component } from 'preact';
import { useEffect, useRef } from 'preact/hooks';
import { store, useStore } from '../app/store';
import { boot } from '../app/controller';
import { Loading, MainMenu, NationSelect } from './Menu';
import { Feed, GameOver, HoverPreview, MapModes, SideNav, Toasts, TooltipLayer, TopBar } from './Hud';
import { ProvincePanel } from './ProvincePanel';
import { ArmyPanel } from './ArmyPanel';
import { FleetPanel, WingPanel } from './NavalAirPanels';
import { ContextMenuView, TransferDialog } from './Popups';
import { Panels } from './Panels';
import { EventModal } from './EventModal';

/**
 * A failure inside one window must never take the whole interface down with it: the window is replaced by a notice
 * (with the error, for bug reports) and the rest of the game keeps working. Keyed by what is shown, so opening
 * another panel or selecting something else starts afresh.
 */
class Guard extends Component<{ name: string; children?: any; onClose?: () => void }, { error: string | null }> {
  state = { error: null as string | null };
  componentDidCatch(e: any) {
    console.error(`[${this.props.name}]`, e);
    this.setState({ error: String(e?.message ?? e) });
  }
  render() {
    if (!this.state.error) return this.props.children;
    return (
      <div class="guard-note">
        <b>The {this.props.name} window hit an error and was closed.</b>
        <span>{this.state.error}</span>
        {this.props.onClose && <button class="btn small" onClick={this.props.onClose}>Dismiss</button>}
      </div>
    );
  }
}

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
          <Guard name="top bar"><TopBar /></Guard>
          <SideNav />
          <Guard key={'panel:' + s.ui.panel} name={s.ui.panel ?? 'panel'} onClose={() => store.set({ panel: null })}><Panels /></Guard>
          <div class="selection-dock">
            <Guard key={'prov:' + s.ui.selectedProv} name="province"><ProvincePanel /></Guard>
            {s.ui.selectedUnits.length > 0 && <Guard key={'army:' + s.ui.selectedUnits.join(',')} name="army"><ArmyPanel /></Guard>}
            <Guard key={'fleet:' + s.ui.selectedFleet} name="fleet"><FleetPanel /></Guard>
            <Guard key={'wing:' + s.ui.selectedWing} name="air wing"><WingPanel /></Guard>
          </div>
          <Guard name="menu"><ContextMenuView /></Guard>
          <Guard name="transfer"><TransferDialog /></Guard>
          <Guard name="feed"><Feed /></Guard>
          <MapModes />
          <Guard name="event"><EventModal /></Guard>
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
