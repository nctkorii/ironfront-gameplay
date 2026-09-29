// Shapes of the JSON the C# engine returns (see tools/Web/WebGame.cs).

export type Tag = string;

export interface GameDate {
  y: number;
  m: number;
  /** Day of the month (1–31). */
  d?: number;
}

// ---- static catalog --------------------------------------------------------------------------

export interface ProvinceDef {
  name: string;
  terrain: string;
  res: string;
  resYear: number;
  vp: number;
  lat: number;
  lon: number;
  colony: boolean;
}

export interface NationDef {
  tag: Tag;
  name: string;
  adj: string;
  color: string;
  flag: string;
  desc: string | null;
  major: boolean;
  dormant: boolean;
}

export interface UnitDef {
  id: string;
  name: string;
  short: string;
  type: string;
  desc: string;
  cost: number;
  upkeep: number;
  men: number;
  /** Days to assemble from the reserves. */
  days: number;
  atk: number;
  def: number;
  speed: number;
  motor: boolean;
  tech: string | null;
  oilPeace: number;
  oilWar: number;
}

export interface Catalog {
  provinces: (ProvinceDef | null)[];
  nations: NationDef[];
  units: UnitDef[];
  ships: { id: string; name: string; desc: string; type: string; tech: string | null }[];
  air: { id: string; name: string; desc: string; tech: string | null }[];
  techCategories: { id: string; name: string }[];
  lawCategories: { id: string; name: string; desc: string }[];
  terrain: Record<string, string>;
  terrainDef: Record<string, number>;
  govNames: Record<string, string>;
  ideologies: string[];
  roadNames: string[];
  diploCost: Record<string, number>;
  intelLevels: string[];
  goods: string[];
  offices: Record<string, string>;
  traits: Record<string, string>;
  parties: string[];
  factoryLevels: string[];
}

// ---- dynamic view ----------------------------------------------------------------------------

/** owner, controller, population (thousands), development, factories, fort, devastation % */
export type ProvRow = [Tag, Tag, number, number, number, number, number];

export interface NationView {
  tag: Tag;
  name: string;
  adj: string;
  color: string;
  flag: string;
  gov: string;
  alive: boolean;
  major: boolean;
  capital: number;
  faction: string | null;
  stability: number;
  warSupport: number;
}

export type Stance = 'Idle' | 'March' | 'Entrench';

export interface UnitView {
  id: number;
  owner: Tag;
  type: string;
  /** "3. Infanterie-Division", "12e Division d'Infanterie"… */
  name: string;
  prov: number;
  str: number;
  /** The province the division is heading into (−1 = standing still), and how far along the link it is (0–1). */
  next: number;
  prog: number;
  /** How it travels the current link: 'r' rail, 'd' road, 'o' open country, 'f' ferry. */
  mode: string;
  stance: Stance;
  /** Days of preparation before it moves off. */
  prep: number;
  /** The battle it is fighting (0 = none). */
  battle: number;
  path: number[] | null;
  oos: boolean;
  rail: boolean;
  ent: number;
  exp: number;
  general: string | null;
  transit: { from: number; to: number; km: number; done: number; wait: number } | null;
}

export interface BattleView {
  id: number;
  prov: number;
  attacker: Tag;
  atk: Tag[];
  def: Tag[];
  /** 0–100: how far the attack has broken in. */
  progress: number;
  ratio: number;
  days: number;
  atkLoss: number;
  defLoss: number;
  /** Provinces the attackers push from. */
  fronts: number[];
  units: number;
  defenders: number;
}

export interface WarView {
  id: number;
  name: string;
  attackers: Tag[];
  defenders: Tag[];
  started: GameDate;
  score: number;
  total: boolean;
  leaderA: Tag;
  leaderD: Tag;
}

export interface PendingView {
  id: number;
  kind: 'Event' | 'PeaceOffer' | 'CallToArms' | 'Notice' | 'TradeOffer' | 'Election';
  title: string;
  desc: string;
  pic: string | null;
  subject: Tag | null;
  news: boolean;
  eventId?: string | null;
  options: { label: string; tooltip: string | null }[];
}

export interface LogView {
  turn: number;
  date: GameDate;
  text: string;
  kind: string;
  prov: number;
  tags: Tag[] | null;
}

export interface Accounts {
  gdp: number;
  revenue: number;
  tax: number;
  tariffs: number;
  oilIncome: number;
  goldIncome: number;
  exports: number;
  civil: number;
  army: number;
  navy: number;
  air: number;
  interest: number;
  repOut: number;
  repIn: number;
  oilImports: number;
  tradeIn: number;
  tradeOut: number;
  prodSpeed: number;
  construction: number;
  production: number;
  intel: number;
  net: number;
  inflation: number;
  oilProd: number;
  oilUse: number;
  manpowerMax: number;
  manpowerRegen: number;
  research: number;
  pp: number;
  capacity: number;
  stabilityTarget: number;
  warSupportTarget: number;
  blockaded: boolean;
  oilShortage: boolean;
  note: string;
}

export interface BuildOption {
  id: string;
  name: string;
  cost: number;
  days: number;
  industrial: boolean;
  men: number;
  err: string | null;
  kind: 'land' | 'ship' | 'air';
}

export interface LeaderView {
  id: string;
  name: string;
  office: string;
  /** Party index (Liberal, Conservative, Socialist, Nationalist), −1 = above party. */
  party: number;
  trait: string;
  traitName: string;
  skill: number;
  from: number;
  to: number;
  generated: boolean;
  fx: string[];
}

export interface DealView {
  id: number;
  exporter: Tag;
  importer: Tag;
  good: number;
  amount: number;
  price: number;
  until: GameDate;
  suspended: boolean;
  desc: string;
}

export interface TechView {
  id: string;
  name: string;
  cat: string;
  year: number;
  desc: string;
  unlock: string | null;
  req: string[];
  done: boolean;
  can: boolean;
  cost: number;
  fx: string[];
}

export interface LawView {
  id: string;
  name: string;
  cat: string;
  desc: string;
  cost: number;
  active: boolean;
  err: string | null;
  fx: string[];
}

export interface MeView {
  tag: Tag;
  treasury: number;
  debt: number;
  priceLevel: number;
  manpower: number;
  pp: number;
  stability: number;
  warSupport: number;
  warExhaustion: number;
  gov: string;
  pop: number[];
  laws: Record<string, string>;
  research: string | null;
  researchProgress: number;
  researchCost: number;
  navy: number[];
  air: number[];
  constructions: { prov: number; kind: string; months: number; total: number }[];
  production: { kind: string; name: string; prov: number; days: number; total: number }[];
  trade: DealView[];
  cabinet: Record<string, LeaderView | null>;
  ruling: number;
  democracy: boolean;
  nextElection: GameDate | null;
  generals: LeaderView[];
  roadProjects: { a: number; b: number; rail: boolean; level: number; done: number; total: number }[];
  modifiers: { name: string; months: number }[];
  reparations: { to: Tag; share: number; months: number }[];
  guarantees: Tag[];
  access: Tag[];
  wargoals: Tag[];
  justify: { target: Tag; months: number } | null;
  acc: Accounts;
  stabRows: [string, number][];
  wsRows: [string, number][];
  slots: number;
  bondSize: number;
  bondErr: string | null;
  build: BuildOption[];
  techs: TechView[];
  lawList: LawView[];
  intel: Record<Tag, { net: number; level: number }>;
}

export interface View {
  full: true;
  date: GameDate;
  /** Days since 1 January 1900. */
  day: number;
  turn: number;
  player: Tag | null;
  historical: boolean;
  battlesNow: BattleView[];
  over: { reason: string; victory: boolean } | null;
  prov: (ProvRow | null)[];
  visible: number[] | null;
  nations: Record<Tag, NationView>;
  units: UnitView[];
  cpi: number;
  oilPrice: number;
  wars: WarView[];
  factions: { id: string; name: string; leader: Tag; color: string; members: Tag[] }[];
  rel: Record<Tag, number> | null;
  pending: PendingView[];
  log: LogView[];
  battles: { prov: number; attackers: Tag[]; defenders: Tag[]; atkLoss: number; defLoss: number; won: boolean }[];
  disasters: { id: number; kind: string; name: string; tag: Tag; provs: number[]; deaths: number; damage: number }[];
  me: MeView | null;
}

/** A day's update from the clock: armies and battles, plus whatever changed. */
export interface LiteView {
  full: false;
  date: GameDate;
  day: number;
  units: UnitView[];
  battlesNow: BattleView[];
  battles: View['battles'];
  prov: (ProvRow | null)[] | null;
  logNew: LogView[];
  pending: PendingView[];
  over: View['over'];
  meLite: { treasury: number; manpower: number; pp: number; stability: number; warSupport: number; production: MeView['production'] } | null;
}

export type Update = View | LiteView;

export interface LeadersView {
  cabinet: Record<string, { holder: LeaderView | null; cost: number; candidates: { row: LeaderView; err: string | null }[] }>;
  democracy: boolean;
  ruling: number;
  pop: number[];
  nextElection: GameDate | null;
  generals: { row: LeaderView; unit: { id: number; name: string; prov: number } | null }[];
  candidates: LeaderView[];
  maxGenerals: number;
  hireCost: number;
  pp: number;
}

export interface TradeMarket {
  nations: { tag: Tag; rel: number; can: string | null; spare: number[]; need: number[] }[];
  mine: { spare: number[]; need: number[] } | null;
  world: DealView[];
  oilPrice: number;
}

export interface TradeQuoteView {
  error: string | null;
  accepts: boolean;
  reason: string | null;
  price: number;
  fair: number;
  spare: number;
  need: number;
}

export interface ProvinceDetail {
  id: number;
  owner: Tag;
  controller: Tag;
  cores: Tag[];
  claims: Tag[];
  pop: number;
  dev: number;
  factories: number;
  maxFactories: number;
  factoryLevel: string;
  fort: number;
  vp: number;
  devastation: number;
  gdp: number;
  res: string;
  resActive: boolean;
  coastal: boolean;
  stackLimit: number;
  forces: { owner: Tag; count: number; units: number[] }[];
  construct: { kind: string; name: string; desc: string; cost: number; months: number; err: string | null }[];
  links: { to: number; km: number; road: number; rail: number; ferry: boolean }[];
  building: { kind: string; months: number; total: number }[];
  intel: string;
  battle: BattleView | null;
}

export interface NationDetail {
  tag: Tag;
  name: string;
  gov: string;
  alive: boolean;
  desc: string;
  provinces: number;
  divisions: number;
  men: number;
  navy: number;
  gdp: number;
  revenue: number;
  treasury: number;
  stability: number;
  warSupport: number;
  capital: number;
  factories: number;
  faction: { name: string; leader: Tag; members: Tag[] } | null;
  relation: number;
  relWord: string;
  atWar: boolean;
  justified: boolean;
  guaranteedByUs: boolean;
  guaranteesUs: boolean;
  actions: Record<string, string | null>;
  intel: number;
  intelLevel: number;
}

/** move: [province, days, within a month's march, how the last leg is travelled: 'r' rail, 'd' road, 'o' open country (war zone), 'f' ferry] */
export interface ReachResult {
  from: number;
  budget: number;
  move: [number, number, boolean, string][];
  attack: number[];
}

export interface RouteQuote {
  error: string | null;
  km: number;
  cost: number;
  months: number;
  path: number[] | null;
}

/** [a, b, road level, rail level, ferry, people, trade $, wealth $, military men, drawn shape (map px x/y pairs, a → b) or null] */
export type RoadLink = [number, number, number, number, boolean, number, number, number, number, number[] | null];
