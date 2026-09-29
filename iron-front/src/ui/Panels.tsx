import { store, useStore } from '../app/store';
import { HelpModal } from './Menu';
import { GovernmentPanel, LawsPanel } from './panels/state';
import { EconomyPanel, TradePanel } from './panels/economy';
import { BattlePanel, MilitaryPanel, WarsPanel } from './panels/war';
import { LedgerPanel, LogPanel, RoadsPanel, SettingsPanel } from './panels/world';
import { NegotiationPanel } from './panels/negotiation';
import { ResearchTree } from './panels/research';
import { SpiesPanel } from './panels/spies';
import { CouncilPanel } from './panels/council';
import { BenchPanel, OccupationPanel } from './panels/occupation';
import { ForcesPanel } from './NavalAirPanels';

export function Panels() {
  const s = useStore();
  if (!s.v?.me) return null;
  switch (s.ui.panel) {
    case 'government':
      return <GovernmentPanel />;
    case 'laws':
    case 'politics':
      return <LawsPanel />;
    case 'economy':
      return <EconomyPanel />;
    case 'trade':
      return <TradePanel />;
    case 'military':
      return <MilitaryPanel />;
    case 'research':
      return <ResearchTree />;
    case 'diplomacy':
      return <NegotiationPanel />;
    case 'spies':
      return <SpiesPanel />;
    case 'council':
      return <CouncilPanel />;
    case 'forces':
      return <ForcesPanel />;
    case 'occupation':
      return <OccupationPanel />;
    case 'bench':
      return <BenchPanel />;
    case 'wars':
      return <WarsPanel />;
    case 'battle':
      return <BattlePanel />;
    case 'ledger':
      return <LedgerPanel />;
    case 'log':
      return <LogPanel />;
    case 'roads':
      return <RoadsPanel />;
    case 'settings':
      return <SettingsPanel />;
    case 'help':
      return <HelpModal onClose={() => store.set({ panel: null })} />;
    default:
      return null;
  }
}
