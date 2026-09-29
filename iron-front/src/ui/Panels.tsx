import { store, useStore } from '../app/store';
import { HelpModal } from './Menu';
import { GovernmentPanel, LawsPanel } from './panels/state';
import { EconomyPanel, TradePanel } from './panels/economy';
import { BattlePanel, MilitaryPanel, WarsPanel } from './panels/war';
import { DiplomacyPanel, LedgerPanel, LogPanel, ResearchPanel, RoadsPanel, SettingsPanel } from './panels/world';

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
      return <ResearchPanel />;
    case 'diplomacy':
      return <DiplomacyPanel />;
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
