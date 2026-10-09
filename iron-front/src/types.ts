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
  /** The battle model's fighting values (HOI4's): organisation, HP, soft and hard attack, defense, breakthrough, hardness, armour, piercing, frontage. */
  org?: number;
  hp?: number;
  soft?: number;
  hard?: number;
  defense?: number;
  breakthrough?: number;
  hardness?: number;
  armor?: number;
  piercing?: number;
  width?: number;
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
  structureDefs: StructureDef[];
  shipDefs: { id: string; type: string; name: string; speed: number; yard: number; power: number; raid: number; desc: string; tech: string | null }[];
  airDefs: { id: string; type: string; name: string; range: number; planes: number; desc: string; tech: string | null }[];
  policies: PolicyDef[];
  councilTraits: Record<string, string>;
  spyTraits: Record<string, { name: string; desc: string }>;
  spyMissions: Record<string, { name: string; days: number; desc: string }>;
  dealKinds: Record<string, string>;
  subjectNames: string[];
  weather: string[];
  armNames: Record<string, string>;
  levels: string[];
  eras: { from: number; name: string }[];
  occPolicies: Record<string, { name: string; desc: string; extract: number; resist: number }>;
  passages: { name: string; year: number; month: number; prov: number; cells: number[] }[];
  seaStep: number;
  seaW: number;
}

export interface PolicyDef {
  id: string;
  name: string;
  cat: string;
  desc: string;
  pp: number;
  fx: string[];
  /** Support by ideology: liberal, conservative, socialist, nationalist (−1..1). */
  support: number[];
  war: boolean;
  peace: boolean;
  tech: string | null;
}

// ---- dynamic view ----------------------------------------------------------------------------

/** owner, controller, population (thousands), development, factories, fort, devastation %, harbour, airfield (−1 = unknown to us) */
export type ProvRow = [Tag, Tag, number, number, number, number, number, number, number];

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
  overlord?: Tag | null;
  subject?: string;
  sphere?: Tag | null;
  infamy?: number;
}

export type Stance = 'Idle' | 'March' | 'Entrench' | 'Encamp' | 'ForcedMarch' | 'Recon' | 'Reserve' | 'Redeploy';

export interface TransitView {
  from: number;
  to: number;
  km: number;
  done: number;
  wait: number;
  /** Position now (map px). */
  x: number;
  y: number;
  days: number;
  unload: number;
  assault: boolean;
  cell: number;
  /** The sea lane (x, y pairs in map px, unwrapped) from the start of this leg. */
  route: number[] | null;
}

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
  /** In an attack: how far the attack's progress up the road has come (0..1); the division is drawn at prog. */
  aprog?: number;
  /** The battle it is defending in today (0 = none). */
  defending?: number;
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
  transit: TransitView | null;
  /** The corps it belongs to (0 = none), organisation 0–100, supply 0–1, garrisoned in the town. */
  f: number;
  org: number;
  sup: number;
  city: boolean;
  /** Its spot in the field (map px; −1 = at the town), and for our own the point it is marching to (−1 = none). */
  sx: number;
  sy: number;
  gx: number;
  gy: number;
  gp: number;
  /** Our own divisions only: what the division is doing (one value) and its standing order. (For foreign troops
   *  org, sup and exp are null: unknown; str is an estimate.) */
  state?: ArmyState | null;
  order?: OrderView | null;
  /** The battle plan it serves (0 = none; our own divisions only). */
  plan?: number;
}

export type PlanStatus = 'Preparing' | 'Executing' | 'Paused' | 'Completed' | 'FallingBack';
export type PlanTask =
  | 'Unassigned' | 'ToPosition' | 'InPosition' | 'Advancing' | 'Attacking' | 'Fighting' | 'Defending' | 'Recovering' | 'NoSupply'
  | 'Blocked' | 'NoTarget' | 'Manual' | 'Retreating' | 'AtSea' | 'Holding' | 'Stalled' | 'Waiting' | 'Embarking' | 'Landing' | 'DugIn';

/** One division's part in a plan, as the engine decided it today (task and reason come from the same code). */
export interface PlanUnitView {
  id: number;
  /** The enemy province of the front it faces, and the province of ours it attacks from (0 = none). */
  target: number;
  stage: number;
  task: PlanTask;
  reason: string | null;
  manual: boolean;
  risky: boolean;
  /** The engine's estimate (attack ÷ defence) when it last decided an attack; 0 = none. */
  odds: number;
  fails: number;
  /** How its last battle ended, and why (the engine's reason, its estimate, the casualties, what told against us); the day it ended (−1 = none). */
  last: string | null;
  lastDay: number;
}

/** A battle plan: a front along the border with an enemy, an objective, and the divisions carrying it out. */
export interface PlanView {
  id: number;
  name: string;
  status: PlanStatus;
  /** Enemy-held provinces along the border (updated each day as the front moves). */
  front: number[];
  objective: number;
  /** The objectives after this one, in turn, and the way from each to the next (chained arrows). */
  next: number[];
  legs: number[][];
  /** Provinces from the front to the objective (the arrow). */
  axis: number[];
  /** The whole border with this nation is the front (null = drawn). */
  enemy: string | null;
  /** A landing: enemy coast taken from the sea, embarking at this port of ours. */
  landing: boolean;
  port: number;
  /** Provinces of ours to fall back to and dig in on. */
  fallback: number[];
  /** 0–1 preparation, and the attack bonus it gives now. */
  readiness: number;
  bonus: number;
  /** The bonus at full readiness, planning speed (1 = 14 days), the bonus in full on defence, and what makes them so. */
  cap: number;
  speed: number;
  fullDefence: boolean;
  planning: string[];
  /** Divisions cut off or in a salient (text) and the provinces (map). */
  warnings: string[];
  danger: number[];
  /** Supply to expect in each province of the axis (0–1), were it ours. */
  forecast: number[];
  /** The engine's estimate for the spearhead's next attack (0 = open or none) and that province. */
  odds: number;
  oddsAt: number;
  taken: number;
  note: string | null;
  created: number;
  started: number;
  units: PlanUnitView[];
}

export type ArmyState = 'Idle' | 'Moving' | 'Embarking' | 'Embarked' | 'Disembarking' | 'Garrisoned' | 'Entrenched' | 'Encamped' | 'InCombat' | 'Retreating' | 'Reorganizing';

export interface OrderView {
  id: number;
  type: 'Move' | 'Attack' | 'Garrison' | 'Embark' | 'Follow' | 'Support' | 'Reinforce' | 'Redeploy' | 'Hunt';
  status: 'Queued' | 'Active' | 'Paused' | 'Blocked' | 'Completed' | 'Cancelled' | 'Failed';
  reason: string | null;
  desc: string | null;
  /** Waypoints still to reach: [province, x, y (map px, −1 = the town), into the town]. */
  route: [number, number, number, boolean][];
  target: number;
}

/** What a right-click would do with the selection at a place (engine routePreview). */
export interface RoutePreview {
  kind: 'none' | 'invalid' | 'move' | 'attack' | 'enter' | 'attackCity' | 'embark' | 'disembark' | 'amphibious';
  prov?: number;
  reason?: string;
  path?: number[];
  days?: number;
  mode?: string;
  terrain?: string;
  supply?: number;
  zoc?: boolean;
  hostile?: number;
  battles?: number;
  access?: 'own' | 'friendly' | 'enemy' | 'none';
  port?: number;
  defended?: boolean;
}

export interface FleetView {
  id: number;
  owner: Tag;
  name: string;
  /** Battleships, cruisers, submarines, carriers. */
  ships: number[];
  str: number;
  org: number;
  base: number;
  x: number;
  y: number;
  mission: FleetMission;
  tx: number;
  ty: number;
  target: number;
  returning: boolean;
  radius: number;
  power: number;
  admiral: string | null;
  route: number[] | null;
  done: number;
  km: number;
  days: number;
}

export type FleetMission = 'Port' | 'Patrol' | 'Intercept' | 'Escort' | 'Raid' | 'Bombard' | 'Blockade';
export type AirMission = 'Idle' | 'Superiority' | 'Intercept' | 'Recon' | 'Bombing' | 'Support' | 'NavalPatrol' | 'Airlift';

export interface WingView {
  id: number;
  owner: Tag;
  name: string;
  type: 'FTR' | 'BMB' | 'RCN' | 'NAV' | 'TRN';
  planes: number;
  max: number;
  org: number;
  base: number;
  mission: AirMission;
  target: number;
  /** Where it is working (map px). */
  ax: number;
  ay: number;
  sorties: number;
  range: number;
  kills: number;
  losses: number;
}

export interface FormationView {
  id: number;
  owner: Tag;
  name: string;
  /** 0 corps, 1 army, 2 army group. */
  level: number;
  parent: number;
  /** The commanding general (a leader id). */
  cmd: string | null;
  staff: string[] | null;
  divs: number;
}

export interface LeaderMini {
  id: string;
  name: string;
  trait: string;
  traitName: string;
  skill: number;
  tag: Tag;
  from: number;
  fx: string[];
}

/** Troops out of sight: [province, owner, divisions, arm, age in days, source, estimated]. */
export type Ghost = [number, Tag, number, string, number, string, boolean];

export interface DealItemView {
  kind: string;
  giver: Tag;
  receiver: Tag;
  prov: number;
  tag: Tag | null;
  value: number;
  months: number;
  provs: number[];
  text: string;
  mutual: boolean;
}

export interface AssessmentView {
  score: number | null;
  known: number;
  hidden: number;
  verdict: string;
  accept: boolean | null;
  factors: { label: string; value: number | null; private: boolean }[];
}

export interface ProposalView {
  id: number;
  from: Tag;
  to: Tag;
  type: string;
  war: number;
  status: string;
  items: DealItemView[];
  created: number;
  expires: number;
  counterOf: number;
  note: string | null;
  title: string;
  assessment: AssessmentView | null;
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
  notes?: string[];
  amphibious?: boolean;
  river?: boolean;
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
  kind: 'Event' | 'PeaceOffer' | 'CallToArms' | 'Notice' | 'TradeOffer' | 'Election' | 'Proposal' | 'Council';
  title: string;
  desc: string;
  pic: string | null;
  subject: Tag | null;
  news: boolean;
  eventId?: string | null;
  options: { label: string; tooltip: string | null }[];
  ref?: number;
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
  grants?: string | null;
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

/** A building placed in build mode (map px position, facing in degrees; months > 0 while going up). */
export interface StructureView {
  id: number;
  kind: string;
  owner: Tag;
  prov: number;
  x: number;
  y: number;
  rot: number;
  months: number;
  total: number;
}

export interface StructureDef {
  id: string;
  name: string;
  cat: 'City' | 'Industry' | 'Military' | 'Naval' | 'Infrastructure';
  desc: string;
  months: number;
  city: boolean;
  coast: boolean;
  flat: boolean;
  tech: string | null;
  year: number;
  needs: string[] | null;
}

/** Prices and obstacles for each building in one province (build mode). */
export interface BuildOptionsView {
  prov: number;
  slots: number;
  busy: number;
  options: { id: string; cost: number; err: string | null }[];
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
  fleets: FleetView[];
  wings: WingView[];
  /** Naval battles, air combats, bombings of the day: [x, y, kind]. */
  clashes: [number, number, number][];
  structures: StructureView[];
  /** One character per province: the player's intelligence level ('0' unknown … '3' confirmed), and what is known of its city. */
  intel: string;
  city: string;
  ghosts: Ghost[];
  /** One character per province: today's weather (index into the catalog's names). */
  wx: string;
  /** Disasters of recent months for the map's effects: [kind, day struck, provinces…]. */
  fx?: (string | number)[][];
  formations: FormationView[];
  leaders: Record<string, LeaderMini | null>;
  /** [our corps, the other corps, province]: transfers asked for, ready now the two stand together. */
  transferReady: number[][];
  proposals: ProposalView[];
  plans?: PlanView[];
  migrated?: boolean;
  occupied?: number;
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
  fleets: FleetView[];
  wings: WingView[];
  clashes: [number, number, number][];
  structures: StructureView[];
  intel: string;
  city: string;
  ghosts: Ghost[];
  wx: string;
  /** Disasters of recent months for the map's effects: [kind, day struck, provinces…]. */
  fx?: (string | number)[][];
  formations: FormationView[];
  leaders: Record<string, LeaderMini | null>;
  transferReady: number[][];
  proposals: ProposalView[];
  plans?: PlanView[];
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
  cityVis: number;
  port: number;
  airfield: number;
  resistance: number;
  compliance: number;
  occPolicy: string | null;
  extract: number;
  supply: number;
  /** Days until its railways run for the side holding it (repaired after a change of hands, or converted after conquest); 0 = running. */
  railDays: number;
  weather: string;
  urban: boolean;
  dmz: boolean;
  rivers: number[];
  seen: number;
  source: string | null;
  surveyed: number;
  garrison: number;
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
  overlord: Tag | null;
  subject: string;
  sphere: Tag | null;
  infamy: number;
  subjects: { tag: Tag; kind: string }[];
  coalition: Tag[] | null;
  treaties: number;
  polIntel: boolean;
}

// ---- the chain of command, negotiation, espionage, councils ---------------------------------------------

export interface BrigadeCard {
  arm: string;
  name: string;
  str: number;
  battalions: number;
  companies: number[];
  batStr: number[];
}

export interface DivisionCard {
  id: number;
  name: string;
  type: string;
  str: number;
  org: number;
  sup: number;
  exp: number;
  ent: number;
  stance: Stance;
  prov: number;
  men: number;
  battle: number;
  city: boolean;
  moving: boolean;
  brigades: BrigadeCard[];
}

export interface FormationDetail {
  id: number;
  name: string;
  owner: Tag;
  level: number;
  levelName: string;
  parent: { id: number; name: string; level: number } | null;
  staff: (LeaderMini | null)[];
  children: FormationView[] | null;
  divisions: DivisionCard[] | null;
  free: { leader: LeaderMini | null; on: string | null }[] | null;
  parents: { id: number; name: string }[] | null;
  bonus: number;
}

export interface DealOption {
  kind: string;
  giver: 'me' | 'them';
  prov: number;
  tag: Tag | null;
  value: number;
  months: number;
  provs: number[];
  err: string | null;
  text: string;
  mutual: boolean;
}

export interface DealOptions {
  partner: Tag;
  war: { id: number; name: string; score: number; ceasefire: number; armistice: boolean } | null;
  options: DealOption[];
  relation: number;
  pp: number;
  treaties: TreatyView[];
  open: ProposalView[];
}

export interface TreatyView {
  id: number;
  name: string;
  date: GameDate;
  type: string;
  parties: Tag[];
  broken: boolean;
  items: string[];
}

export interface SpyView {
  id: number;
  name: string;
  codename: string;
  skill: number;
  loyalty: number;
  exp: number;
  specialty: string;
  traits: string[];
  cover: string;
  coverQ: number;
  cost: number;
  status: string;
  target: Tag | null;
  position: string | null;
  level: number;
  network: number;
  mission: string;
  days: number;
  total: number;
  prov: number;
  arg: string | null;
  risk: number;
  missionRisks: Record<string, number> | null;
}

export interface SpiesView {
  agents: SpyView[];
  lost: SpyView[];
  pool: { name: string; codename: string; skill: number; loyalty: number; specialty: string; traits: string[]; cover: string; coverQ: number; cost: number; days: number }[];
  max: number;
  counterIntel: number;
  security: number;
  networks: Record<Tag, number>;
  targets: { tag: Tag; security: number; net: number; enemy: boolean }[];
  upkeep: number;
  treasury: number;
}

export interface CouncilMember {
  id: string;
  name: string;
  office: string;
  ideology: number;
  influence: number;
  loyalty: number;
  traits: string[];
  favours: string[];
  opposes: string[];
  friends: string[];
  rivals: string[];
  age: number;
}

export interface CouncilView {
  bodies: { name: string; short: string; rule: string; seats: number; desc: string; proposes: boolean; members: CouncilMember[]; seatShares: number[] | null }[];
  enacted: string[];
  available: { id: string; enacted: boolean; err: string | null; prediction: { pass: boolean; why: string | null; votes: { body: string; rule: string; yes: number; pass: boolean; why: string[] }[] } }[];
  session: boolean;
  nextSession: GameDate;
  pp: number;
  lobbyCost: number;
  maxAgenda: number;
  gov: string;
  ruling: number;
  agendaErr: string | null;
}

export interface OccupationView {
  owner: Tag;
  policy: string;
  provinces: { id: number; resistance: number; compliance: number; extract: number; garrison: number; core: boolean }[];
}

export interface SeaQuote {
  error: string | null;
  days: number;
  route: number[] | null;
  free: number;
  threats: { fleet: string; owner: Tag; power: number }[];
  hostile: boolean;
  defended: boolean;
  port: number;
}

/** move: [province, days, within a month's march, how the last leg is travelled: 'r' rail, 'd' road, 'o' open country (war zone), 'f' ferry] */
export interface ReachResult {
  from: number;
  budget: number;
  /** [province, days, within the month, how (r rail, d road, o open country, f ferry), within the week] */
  move: [number, number, boolean, string, boolean][];
  attack: number[];
  /** Provinces in the enemy's zone of control near us, and within reach for reinforcing a battle. */
  zoc?: number[];
  support?: number[];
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
