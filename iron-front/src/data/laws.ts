import type { GameState, LawCategory, Mods, Nation } from '../game/types';

export interface LawDef {
  id: string;
  cat: LawCategory;
  name: string;
  desc: string;
  effects: Partial<Mods>;
  conscription?: number; // share of core population eligible for service
  req?: (n: Nation, g: GameState, atWar: boolean) => string | null; // returns reason if not allowed
  cost: number;
}

const ws = (min: number) => (n: Nation, _g: GameState, atWar: boolean) =>
  n.warSupport >= min || atWar ? null : `Needs ${min}% war support or being at war`;

export const LAW_CATEGORIES: { id: LawCategory; name: string; desc: string }[] = [
  { id: 'conscription', name: 'Conscription', desc: 'How much of the population can be called up.' },
  { id: 'economy', name: 'Economy', desc: 'Balance between civilian prosperity and war production.' },
  { id: 'trade', name: 'Trade', desc: 'Openness to world markets.' },
  { id: 'society', name: 'Society', desc: 'The relationship between the state and its citizens.' },
];

export const LAWS: LawDef[] = [
  { id: 'volunteer', cat: 'conscription', name: 'Volunteer Army', desc: 'A small professional force.', conscription: 0.015, effects: { industry: 0.05 }, cost: 50 },
  { id: 'limited', cat: 'conscription', name: 'Limited Conscription', desc: 'Short service for some young men.', conscription: 0.03, effects: {}, cost: 50 },
  { id: 'extensive', cat: 'conscription', name: 'Extensive Conscription', desc: 'Every able young man serves.', conscription: 0.05, effects: { industry: -0.05 }, req: ws(40), cost: 75 },
  { id: 'service', cat: 'conscription', name: 'Service by Requirement', desc: 'Older cohorts and reservists called up.', conscription: 0.08, effects: { industry: -0.1 }, req: ws(60), cost: 100 },
  {
    id: 'total_mob', cat: 'conscription', name: 'Total Mobilisation', desc: 'The whole nation in arms.', conscription: 0.12, effects: { industry: -0.2, stability: -10 }, cost: 125,
    req: (n, _g, atWar) => (atWar && n.warSupport >= 70 ? null : 'Needs war and 70% war support'),
  },

  { id: 'laissez_faire', cat: 'economy', name: 'Laissez-Faire', desc: 'The state stays out of business.', effects: { money: 0.15, industry: -0.1 }, cost: 50 },
  { id: 'mixed', cat: 'economy', name: 'Mixed Economy', desc: 'Moderate state involvement.', effects: {}, cost: 50 },
  { id: 'partial_mob', cat: 'economy', name: 'Partial Mobilisation', desc: 'Arms contracts for key industries.', effects: { industry: 0.1, money: -0.1 }, req: ws(30), cost: 75 },
  { id: 'war_economy', cat: 'economy', name: 'War Economy', desc: 'Factories converted to war production.', effects: { industry: 0.25, money: -0.2, stability: -5 }, req: ws(60), cost: 100 },
  {
    id: 'total_war', cat: 'economy', name: 'Total War', desc: 'Everything for the front.', effects: { industry: 0.4, money: -0.3, stability: -10 }, cost: 125,
    req: (n, _g, atWar) => (atWar && n.warSupport >= 70 ? null : 'Needs war and 70% war support'),
  },

  { id: 'free_trade', cat: 'trade', name: 'Free Trade', desc: 'Open markets. Imports cover any shortage of raw materials and oil.', effects: { money: 0.15, industry: -0.05 }, cost: 50 },
  { id: 'export_focus', cat: 'trade', name: 'Export Focus', desc: 'Encourage exports while protecting key goods.', effects: { money: 0.05 }, cost: 50 },
  { id: 'protectionism', cat: 'trade', name: 'Protectionism', desc: 'Tariffs shield domestic industry.', effects: { industry: 0.05, money: -0.05 }, cost: 50 },
  {
    id: 'autarky', cat: 'trade', name: 'Autarky', desc: 'Self-sufficiency. No imports at all.', effects: { industry: 0.1, money: -0.15 }, cost: 75,
    req: (n, _g, atWar) => (atWar || n.gov === 'fascist' || n.gov === 'communist' ? null : 'Needs war or a fascist/communist government'),
  },

  {
    id: 'liberal', cat: 'society', name: 'Civil Liberties', desc: 'Free press, free speech, free minds.', effects: { stability: 5, research: 0.1, warSupport: -5 }, cost: 50,
    req: (n) => (n.gov === 'fascist' || n.gov === 'communist' ? 'Not allowed under this government' : null),
  },
  { id: 'traditional', cat: 'society', name: 'Traditional Order', desc: 'Church, crown and custom.', effects: { stability: 3 }, cost: 50 },
  { id: 'propaganda', cat: 'society', name: 'State Propaganda', desc: 'The press serves the nation.', effects: { warSupport: 10, research: -0.05 }, cost: 75 },
  {
    id: 'repression', cat: 'society', name: 'Police State', desc: 'Dissent is crushed.', effects: { stability: 10, research: -0.1, warSupport: 5 }, cost: 100,
    req: (n) => (n.gov === 'republic' || n.gov === 'constitutional_monarchy' ? 'Needs an authoritarian government' : null),
  },
];

export const LAW_BY_ID: Record<string, LawDef> = Object.fromEntries(LAWS.map((l) => [l.id, l]));
