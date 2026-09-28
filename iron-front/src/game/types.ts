import type { Gov, Ideology } from '../data/nations';
import type { Resource, Terrain } from '../data/provinces';

export type Tag = string;

export type UnitType = 'inf' | 'cav' | 'art' | 'tank' | 'mot';
export type ShipType = 'bb' | 'cr' | 'sub' | 'cv';
export type AirType = 'ftr' | 'bmb';
export type BuildKind = UnitType | ShipType | AirType;
export type ConstructionKind = 'factory' | 'infra' | 'fort' | 'develop';

export type LawCategory = 'conscription' | 'economy' | 'trade' | 'society';

export interface GameDate {
  y: number;
  m: number; // 1..12
}

export interface Province {
  id: number;
  name: string;
  owner: Tag;
  controller: Tag;
  cores: Tag[];
  claims: Tag[];
  colony: boolean;
  terrain: Terrain;
  pop: number;
  dev: number;
  ind: number;
  infra: number;
  fort: number;
  res: Resource | null;
  resYear: number;
  vp: number;
  // static geometry (from the map generator, not saved)
  x: number;
  y: number;
  px: number;
  py: number;
  area: number;
  coastal: boolean;
  waterBodies: number[];
  neighbors: number[];
  straits: number[];
}

export interface Unit {
  id: number;
  owner: Tag;
  type: UnitType;
  prov: number;
  str: number; // 0..100
  moves: number;
  entrench: number; // 0..3
  exp: number; // 0..1
  path: number[];
  oos?: boolean; // out of supply
  transit?: { from: number; to: number; turns: number; total: number };
}

export interface Modifier {
  id: string;
  name: string;
  months: number; // -1 = permanent
  effects: Partial<Mods>;
}

export interface Mods {
  industry: number;
  money: number;
  research: number;
  manpower: number;
  construction: number;
  stability: number;
  warSupport: number;
  pp: number;
  oil: number;
  // combat
  atk: number;
  def: number;
  atk_inf: number;
  def_inf: number;
  atk_cav: number;
  atk_art: number;
  def_art: number;
  atk_tank: number;
  def_tank: number;
  atk_mot: number;
  def_mot: number;
  entrench: number; // extra defence per entrenchment level
  breakthrough: number; // enemy entrenchment levels ignored when attacking
  naval_bb: number;
  naval: number;
  air_ftr: number;
  air_bmb: number;
}

export interface Construction {
  prov: number;
  kind: ConstructionKind;
  months: number;
  total: number;
}

export interface ProductionItem {
  kind: BuildKind;
  prov: number; // deployment province for land units, -1 otherwise
  months: number;
  total: number;
}

export interface Nation {
  tag: Tag;
  name: string;
  adj: string;
  color: string;
  flag: string;
  gov: Gov;
  pop: Record<Ideology, number>;
  alive: boolean;
  major: boolean;
  capital: number;
  money: number;
  industry: number;
  manpower: number;
  pp: number;
  stability: number;
  warSupport: number;
  warExhaustion: number;
  laws: Record<LawCategory, string>;
  techs: string[];
  research: { tech: string | null; progress: number };
  navy: Record<ShipType, number>;
  air: Record<AirType, number>;
  construction: Construction[];
  production: ProductionItem[];
  faction: string | null;
  guarantees: Tag[];
  access: Tag[]; // nations that allow *us* through their territory
  naps: { tag: Tag; until: number }[]; // until = absolute month index
  reparations: { to: Tag; share: number; months: number }[];
  modifiers: Modifier[];
  justify: { target: Tag; months: number } | null;
  wargoals: Tag[];
  admin: number;
  aggression: number;
  flags: Record<string, number>;
  cooldowns: Record<string, number>; // key → month index when available
  coreVP: number; // victory points of cores at game start / on creation
  // cached per month for the UI
  last: {
    tax: number;
    gold: number;
    upkeep: number;
    construction: number;
    reparationsIn: number;
    reparationsOut: number;
    blockade: number;
    moneyDelta: number;
    industryDelta: number;
    manpowerDelta: number;
    ppDelta: number;
    research: number;
    oilProd: number;
    oilUse: number;
    manpowerMax: number;
    stabilityTarget: number;
    warSupportTarget: number;
  };
}

export interface Faction {
  id: string;
  name: string;
  leader: Tag;
  members: Tag[];
  color: string;
}

export interface War {
  id: number;
  name: string;
  attackers: Tag[];
  defenders: Tag[];
  started: number; // month index
  goal: WarGoal | null;
  battleScore: number; // + favours attackers
  casualties: Record<Tag, number>;
  capitulated: Tag[];
  /** world wars: no negotiated peace, only capitulation */
  total?: boolean;
}

export interface WarGoal {
  type: 'provinces' | 'capture' | 'conquest';
  provinces: number[];
  /** share of goal provinces the attackers must hold (default 1) */
  threshold?: number;
  /** event fired for `eventTag` (default: the strongest defender) once the goal is met */
  eventOnWin?: string;
  eventTag?: Tag;
  fired?: boolean;
}

export interface LogEntry {
  turn: number;
  date: GameDate;
  text: string;
  kind: 'info' | 'war' | 'battle' | 'diplo' | 'event' | 'econ' | 'bad' | 'good';
  prov?: number;
  tags?: Tag[];
}

export interface PendingDecision {
  id: number;
  kind: 'event' | 'peace_offer' | 'call_to_arms' | 'peace_conference' | 'notice';
  eventId?: string;
  title: string;
  desc: string;
  options: { label: string; tooltip?: string }[];
  data?: any;
}

export interface GameState {
  version: number;
  seed: number;
  rng: number;
  turn: number;
  date: GameDate;
  monthsPerTurn: number;
  player: Tag;
  nations: Record<Tag, Nation>;
  provinces: Province[]; // index = id; [0] is a placeholder
  units: Record<number, Unit>;
  nextUnitId: number;
  wars: War[];
  nextWarId: number;
  factions: Faction[];
  relations: Record<string, number>;
  firedEvents: Record<string, number>;
  flags: Record<string, number>;
  log: LogEntry[];
  pending: PendingDecision[];
  nextPendingId: number;
  gameOver: null | { reason: string; victory: boolean };
  settings: { historicalAI: boolean };
  lastBattles?: BattleReport[]; // transient, cleared by the UI
}

export interface BattleReport {
  prov: number;
  attackers: Tag[];
  defenders: Tag[];
  atkPower: number;
  defPower: number;
  atkLoss: number;
  defLoss: number;
  won: boolean;
  destroyed: number;
  retreatedTo: number | null;
}
