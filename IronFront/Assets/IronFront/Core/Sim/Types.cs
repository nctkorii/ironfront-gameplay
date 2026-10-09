using System;
using System.Collections.Generic;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    public enum UnitType { Inf, Cav, Art, Tank, Mot }
    /// <summary>
    /// What a division is doing: halted, on the march (or formed up to march), dug in, or in camp (resting and
    /// refitting: organisation and strength recover fastest, but it takes a day to break camp).
    /// </summary>
    /// <summary>
    /// A force's posture. Idle is the normal posture; March is formed up in columns; the rest are the deliberate
    /// postures (each with its own costs and benefits — see Military and Orders). New values go at the end (saves keep
    /// enums by name, but the order is part of the client protocol).
    /// </summary>
    public enum Stance { Idle, March, Entrench, Encamp, ForcedMarch, Recon, Reserve, Redeploy }
    /// <summary>Warships by class; TR counts the troopships and transports that carry armies overseas (a pool, not a fleet).</summary>
    public enum ShipType { BB, CR, SUB, CV, TR }
    /// <summary>Air wings: fighters, bombers, reconnaissance, maritime patrol and transport.</summary>
    public enum AirType { FTR, BMB, RCN, NAV, TRN }
    public enum ConstructionKind { Factory, Develop, Fort, Port, Airfield }
    public enum LawCategory { Conscription, Economy, Trade, Society }
    public enum LogKind { Info, War, Battle, Diplo, Event, Econ, Bad, Good, Disaster }

    /// <summary>Road quality on a link between two provinces. Railways are tracked separately.</summary>
    public enum RoadLevel : byte { None = 0, Track = 1, Road = 2, Highway = 3 }

    public struct GameDate
    {
        public int Y, M; // M = 1..12
        /// <summary>Day of the month, 1..31 (0 in saves from before the daily clock, read as 1).</summary>
        public int D;
        public GameDate(int y, int m, int d = 1) { Y = y; M = m; D = d; }
        public int Day => D < 1 ? 1 : D;
        /// <summary>Months since January 1900 (the monthly systems count in months).</summary>
        public int Index => (Y - 1900) * 12 + (M - 1);
        public double YearFrac => Y + (M - 1 + (Day - 1) / (double)DaysIn(Y, M)) / 12.0;
        public static int DaysIn(int y, int m) => m == 2 ? (y % 4 == 0 && (y % 100 != 0 || y % 400 == 0) ? 29 : 28) : m == 4 || m == 6 || m == 9 || m == 11 ? 30 : 31;
        public override string ToString() => Util.Fmt.Date(Y, M);
    }

    public sealed class Province
    {
        public int Id;
        public string Name;
        public string Owner, Controller;
        public List<string> Cores = new List<string>();
        public List<string> Claims = new List<string>();
        public bool Colony;
        public char Terrain;
        /// <summary>Population in people.</summary>
        public double Pop;
        public int Dev, Ind, Fort;
        public Resource Res;
        public int ResYear;
        public int Vp;
        /// <summary>0..1 share of the local economy wrecked by war or disaster; heals over time.</summary>
        public double Devastation;
        /// <summary>Productivity relative to the development curve (calibrated to 1900 national accounts).</summary>
        public double Prod = 1;
        /// <summary>Harbour (0 = open beach, 1–3 = port, naval base, major naval base): ships are built and based in ports.</summary>
        public int Port;
        /// <summary>Airfield (0 = none, 1–3): air wings are built and based on airfields.</summary>
        public int Airfield;
        /// <summary>Occupied provinces: 0..100 resistance to the occupier, and 0..100 compliance with its rule.</summary>
        public double Resistance, Compliance;
        /// <summary>Month index until which the province is demilitarised by treaty (no troops or forts of its owner).</summary>
        public int Dmz;
        /// <summary>
        /// The day the railways here work again for the province's controller: lines taken from an enemy are repaired and
        /// converted before trains or supply columns can use them (0 = in service).
        /// </summary>
        public int RailReady;

        // static geometry (from the map generator, not saved)
        [NonSerialized] public double Lat, Lon;
        [NonSerialized] public float X, Y, Px, Py, MeanHeight;
        [NonSerialized] public int Area;
        [NonSerialized] public bool Coastal;
        [NonSerialized] public int[] WaterBodies = Array.Empty<int>();
        [NonSerialized] public int[] Neighbors = Array.Empty<int>();
        [NonSerialized] public int[] Straits = Array.Empty<int>();

        // per-month economic cache (not saved)
        [NonSerialized] public double GdpReal; // 1900 dollars per year
        /// <summary>Sea-lane grid cell off this province's coast (-1 = landlocked), from the baked sea grid.</summary>
        [NonSerialized] public int SeaCell = -1;
        /// <summary>Today's weather (see <see cref="Weather"/>), refreshed daily.</summary>
        [NonSerialized] public byte Wx;
        /// <summary>A town of any size can stand here (not the open desert, the ice or the high mountains).</summary>
        [NonSerialized] public bool Habitable = true;
    }

    /// <summary>A land link between two adjacent provinces (or a ferry across a strait).</summary>
    public sealed class RoadEdge
    {
        public int A, B;
        public float Km;
        public RoadLevel Road;
        /// <summary>0 = none, 1 = single track, 2 = double track.</summary>
        public byte Rail;
        public bool Ferry;
        /// <summary>Terrain difficulty (1 = open plain).</summary>
        public float Rough;
        /// <summary>A route drawn by the player (map pixels, x/y pairs from A to B); null = the surveyed route.</summary>
        public float[] Shape;
        /// <summary>The link crosses a major river (attacks across it are harder; crossings take longer).</summary>
        [NonSerialized] public bool River;
        // monthly traffic statistics for the Roads view
        [NonSerialized] public double FlowPeople, FlowTrade, Wealth, FlowMilitary;

        public int Other(int p) => p == A ? B : A;
        public bool Has(int p) => p == A || p == B;
    }

    public sealed class RoadProject
    {
        public int Edge;
        public bool Rail;
        /// <summary>Target road level (or rail level 1/2 when <see cref="Rail"/>).</summary>
        public int Level;
        public double KmDone, KmTotal;
    }

    public sealed class Unit
    {
        public int Id;
        public string Owner;
        public UnitType Type;
        /// <summary>The division's designation ("3rd Infantry Division", "12. Infanterie-Division").</summary>
        public string Name;
        public Stance Stance;
        /// <summary>Days of preparation left before the division can move off (forming columns, leaving the trenches).</summary>
        public double Prep;
        /// <summary>Days spent digging towards the next entrenchment level.</summary>
        public double Dig;
        /// <summary>The battle this division is attacking in (0 = none).</summary>
        public int Battle;
        /// <summary>The battle this division is defending in today (0 = none): no organisation comes back meanwhile.</summary>
        public int Defending;
        /// <summary>Falling back along its road after a failed attack (walking back to <see cref="Prov"/>).</summary>
        public bool Back;
        /// <summary>
        /// Where on its road the division stood when it joined the attack (km): it is drawn there while the battle lasts,
        /// as the attack's progress (<see cref="EdgeKm"/>) builds towards the province (HOI4's attack arrow).
        /// </summary>
        public double HoldKm;
        /// <summary>The general commanding this division (and the troops fighting beside it), if any.</summary>
        public string General;
        /// <summary>Last province reached.</summary>
        public int Prov;
        /// <summary>0..100 percent of full establishment.</summary>
        public double Str = 100;
        public int Entrench;
        public double Exp;
        /// <summary>Remaining marching route (province ids, excluding <see cref="Prov"/>).</summary>
        public List<int> Path = new List<int>();
        /// <summary>Kilometres already covered on the link from Prov to Path[0].</summary>
        public double EdgeKm;
        /// <summary>Days of movement left in the current tick (one day per day).</summary>
        public double Days;
        public bool Oos; // out of supply
        public bool Rail; // travelling by train this turn
        public SeaTransit Transit;
        /// <summary>0..100 cohesion: falls in battle, on forced marches and without supply; recovers at rest.</summary>
        public double Org = 100;
        /// <summary>0..1 share of its needs the supply system delivers (1 = fully supplied).</summary>
        public double Supply = 1;
        /// <summary>The corps this division belongs to (0 = independent).</summary>
        public int Formation;
        /// <summary>The battle plan this division is assigned to (0 = none); see <see cref="BattlePlan"/>.</summary>
        public int Plan;
        /// <summary>Today's march was held up (an attack waiting for the division's cohesion): it rests rather than marches.</summary>
        [NonSerialized] public bool Waiting;
        /// <summary>Brigades and regiments by arm ("inf", "art", "cav", "tank", "motinf", "hart"), from the division's template.</summary>
        public List<string> Brigades = new List<string>();
        /// <summary>Garrisoned inside the town (not in the field): shown in the city, never merged with field forces.</summary>
        public bool InCity;
        /// <summary>On arrival: join this corps (merge) or open a transfer between the two (transfer).</summary>
        public int Join;
        public byte JoinMode;
        /// <summary>After marching to a port, embark for this destination (a province, or a cell of the sea grid).</summary>
        public SeaOrder After;
        /// <summary>
        /// Standing in the field rather than at the town: the spot (map px) the division holds, valid while it is in
        /// <see cref="SpotProv"/> (0 = at the town).
        /// </summary>
        public int SpotProv;
        public float SpotX, SpotY;
        /// <summary>
        /// Where it was sent within the destination province (map px): on arriving by road or rail it leaves the town
        /// and marches across country to this point (<see cref="GoalProv"/> 0 = none).
        /// </summary>
        public int GoalProv;
        public float GoalX, GoalY;
        /// <summary>What the division has been told to do (null = nothing standing): see <see cref="Orders"/>.</summary>
        public Order Order;
        /// <summary>Days of falling back after a lost battle (the division cannot be given orders meanwhile).</summary>
        public int RetreatDays;
    }

    /// <summary>A sea voyage waiting at the end of a march to the port of embarkation.</summary>
    public sealed class SeaOrder
    {
        public int Port, DestProv, DestCell = -1;
    }

    /// <summary>
    /// A troop convoy at sea: embarking, steaming at convoy speed along its sea lane, holding at sea, and landing.
    /// The course can be changed while under way.
    /// </summary>
    public sealed class SeaTransit
    {
        /// <summary>Province of embarkation and destination province (0 = a point at sea: the convoy holds there).</summary>
        public int From, To;
        /// <summary>Destination sea-grid cell.</summary>
        public int DestCell = -1;
        /// <summary>Route length and kilometres steamed.</summary>
        public double Km, Done;
        /// <summary>Days of embarkation left before the convoy sails.</summary>
        public double Wait;
        public bool Intercepted;
        /// <summary>The sea lane: x, y pairs in map pixels (unwrapped), from the start of this leg.</summary>
        public float[] Route;
        /// <summary>Days since embarking (troops cannot stay at sea for ever).</summary>
        public int DaysAtSea;
        /// <summary>Days of disembarkation left once off the destination coast (0 = still sailing).</summary>
        public double Unload;
        /// <summary>A hostile shore: the landing is an amphibious assault.</summary>
        public bool Assault;
    }

    /// <summary>A battle fought day by day: attackers push from neighbouring provinces into a defended one.</summary>
    public sealed class Battle
    {
        public int Id, Prov;
        /// <summary>Day the battle began (<see cref="GameState.Day"/>).</summary>
        public int Started;
        public string Attacker;
        public List<string> AttackerTags = new List<string>(), DefenderTags = new List<string>();
        /// <summary>0..100: how far the attack has broken into the defence (100 = the defenders give way).</summary>
        public double Progress;
        public double Ratio = 1, AtkLoss, DefLoss;
        public int Days;
        /// <summary>An assault from the sea, or across a river.</summary>
        public bool Amphibious, River;
        /// <summary>The divisions fighting in the front line (the rest wait in reserve), by side.</summary>
        public List<int> FrontA = new List<int>(), FrontD = new List<int>();
        /// <summary>Last day's modifiers, for the battle panel.</summary>
        public List<string> Notes = new List<string>();
    }

    public sealed class Modifier
    {
        public string Id, Name;
        public int Months; // -1 = permanent
        public Mods Effects = new Mods();
    }

    /// <summary>Additive modifiers (fractions unless noted).</summary>
    public sealed class Mods
    {
        public double Industry, Money, Research, Manpower, Construction, Stability, WarSupport, Pp, Oil, Gdp, Tax;
        public double Atk, Def, AtkInf, DefInf, AtkCav, AtkArt, DefArt, AtkTank, DefTank, AtkMot, DefMot;
        public double Entrench, Breakthrough, NavalBB, Naval, AirFtr, AirBmb, Speed;
        /// <summary>Supply reach, organisation, amphibious assaults, air range, reconnaissance, espionage and counter-intelligence.</summary>
        public double Supply, Org, Amphibious, AirRange, Recon, Spy, CounterIntel, Convoy, Resistance;

        public void Add(Mods o)
        {
            Supply += o.Supply; Org += o.Org; Amphibious += o.Amphibious; AirRange += o.AirRange; Recon += o.Recon; Spy += o.Spy;
            CounterIntel += o.CounterIntel; Convoy += o.Convoy; Resistance += o.Resistance;
            Industry += o.Industry; Money += o.Money; Research += o.Research; Manpower += o.Manpower; Construction += o.Construction;
            Stability += o.Stability; WarSupport += o.WarSupport; Pp += o.Pp; Oil += o.Oil; Gdp += o.Gdp; Tax += o.Tax;
            Atk += o.Atk; Def += o.Def; AtkInf += o.AtkInf; DefInf += o.DefInf; AtkCav += o.AtkCav; AtkArt += o.AtkArt; DefArt += o.DefArt;
            AtkTank += o.AtkTank; DefTank += o.DefTank; AtkMot += o.AtkMot; DefMot += o.DefMot;
            Entrench += o.Entrench; Breakthrough += o.Breakthrough; NavalBB += o.NavalBB; Naval += o.Naval; AirFtr += o.AirFtr; AirBmb += o.AirBmb; Speed += o.Speed;
        }

        public double AtkOf(UnitType t) => t switch { UnitType.Inf => AtkInf, UnitType.Cav => AtkCav, UnitType.Art => AtkArt, UnitType.Tank => AtkTank, _ => AtkMot };
        public double DefOf(UnitType t) => t switch { UnitType.Inf => DefInf, UnitType.Art => DefArt, UnitType.Tank => DefTank, UnitType.Mot => DefMot, _ => 0 };
    }

    public sealed class Construction
    {
        public int Prov;
        public ConstructionKind Kind;
        public double Months, Total;
    }

    /// <summary>A building placed on the map in build mode: where it stands, and how far its construction has come.</summary>
    public sealed class Structure
    {
        public int Id;
        public string Kind;
        public string Owner;
        public int Prov;
        /// <summary>Map pixels, and the facing in degrees.</summary>
        public float X, Y, Rot;
        /// <summary>Months of work left (0 = standing) and in all.</summary>
        public double Months, Total;
    }

    public sealed class ProductionItem
    {
        public string Kind; // "inf", "bb", "ftr"…
        public int Prov;
        /// <summary>Days of work left and in total (divisions assemble in days, warships take years).</summary>
        public double Days, TotalDays;
    }

    public sealed class Reparation
    {
        public string To;
        public double Share; // of government revenue
        public int Months;
    }

    public sealed class Nap
    {
        public string Tag;
        public int Until;
    }

    /// <summary>Last month's national accounts, all in current dollars.</summary>
    public sealed class Accounts
    {
        public double Gdp, Revenue, Tax, Tariffs, OilIncome, GoldIncome, Exports;
        /// <summary>Trade contracts: payments received for exports and paid for imports (current dollars a month).</summary>
        public double TradeIn, TradeOut;
        public double Civil, Army, Navy, Air, Interest, ReparationsOut, ReparationsIn, OilImports, Construction, Production, Intel;
        public double Net, Inflation;
        public double OilProd, OilUse; // barrels per month
        public double ManpowerMax, ManpowerRegen;
        public double Research, Pp, MilitaryCapacity;
        /// <summary>Share of a day's work factories manage on warships, aircraft and armour (capacity ÷ orders).</summary>
        public double ProdSpeed = 1;
        public double StabilityTarget = 50, WarSupportTarget = 30;
        public bool Blockaded, OilShortage;
        public string ResourceNote = "";
    }

    public sealed class Nation
    {
        public string Tag, Name, Adj, Color, Flag;
        public Gov Gov;
        public double[] Pop = new double[4]; // ideology popularity: lib, con, soc, nat
        public bool Alive, Major;
        public int Capital;

        // money (current US dollars)
        public double Treasury, Debt;
        /// <summary>National price level relative to the world (1 = normal, 1e6 = hyperinflation).</summary>
        public double PriceLevel = 1;
        public bool Defaulted;

        public double Manpower; // men available for service
        public double Pp, Stability, WarSupport, WarExhaustion;
        public Dictionary<LawCategory, string> Laws = new Dictionary<LawCategory, string>();
        public List<string> Techs = new List<string>();
        public string Research;
        public double ResearchProgress;
        public int[] Navy = new int[5];
        public int[] Air = new int[5];
        public List<Construction> Constructions = new List<Construction>();
        public List<ProductionItem> Production = new List<ProductionItem>();
        public List<RoadProject> RoadProjects = new List<RoadProject>();
        public string Faction;
        public List<string> Guarantees = new List<string>();
        public List<string> Access = new List<string>();
        public List<Nap> Naps = new List<Nap>();
        public List<Reparation> Reparations = new List<Reparation>();
        public List<Modifier> Modifiers = new List<Modifier>();
        public string JustifyTarget;
        public int JustifyMonths;
        public List<string> Wargoals = new List<string>();
        public double Admin, Aggression;
        /// <summary>Nations we share our troop dispositions with (allies only).</summary>
        public List<string> IntelShare = new List<string>();
        /// <summary>Divisions raised so far, by type: the next one's number.</summary>
        public Dictionary<string, int> Serial = new Dictionary<string, int>();
        /// <summary>Office → the leader holding it (head of government, ministers, chiefs of staff).</summary>
        public Dictionary<string, string> Cabinet = new Dictionary<string, string>();
        /// <summary>Generals on active command.</summary>
        public List<string> Generals = new List<string>();
        /// <summary>Month index of the next general election (democracies), 0 = none scheduled.</summary>
        public int NextElection;
        /// <summary>The governing party (ideology) in a democracy.</summary>
        public Ideology Ruling = Ideology.Con;
        /// <summary>Central-government revenue as a share of GDP (before laws, stability and trends).</summary>
        public double TaxShare = 0.06;
        /// <summary>Civil administration, schools and welfare as a share of revenue under a mixed economy.</summary>
        public double CivilBase = 0.4;
        public Dictionary<string, double> Flags = new Dictionary<string, double>();
        public Dictionary<string, int> Cooldowns = new Dictionary<string, int>();
        public int CoreVP;

        // intelligence: network strength 0..100 in other nations, and monthly spending per target
        public Dictionary<string, double> Intel = new Dictionary<string, double>();
        public Dictionary<string, double> IntelBudget = new Dictionary<string, double>();

        /// <summary>A subject's overlord and the kind of subordination (puppet, client, protectorate, autonomous dominion).</summary>
        public string Overlord;
        public SubjectKind Subject;
        /// <summary>The power whose sphere of influence this nation lies in (not a subject: it keeps its own government).</summary>
        public string Sphere;
        /// <summary>0..100 aggressive expansion: conquests and annexations alarm the world and breed coalitions.</summary>
        public double Infamy;
        /// <summary>How occupied territory of each nation is administered.</summary>
        public Dictionary<string, OccupationPolicy> OccPolicy = new Dictionary<string, OccupationPolicy>();
        /// <summary>Policies enacted by the government's councils (each a set of modifiers).</summary>
        public List<string> Policies = new List<string>();
        /// <summary>The councillors: ministers, deputies, generals, party chiefs, courtiers.</summary>
        public List<Councillor> Council = new List<Councillor>();
        /// <summary>Month index of the next annual session of the government's councils.</summary>
        public int NextSession;
        /// <summary>Candidates the intelligence service could recruit this month.</summary>
        public List<Spy> SpyPool = new List<Spy>();
        /// <summary>0..3 counter-intelligence effort at home.</summary>
        public int CounterIntel = 1;

        [NonSerialized] public Accounts Last = new Accounts();

        public string Law(LawCategory c) => Laws.TryGetValue(c, out var v) ? v : null;
        public bool HasTech(string id) => Techs.Contains(id);
        public double GetFlag(string k) => Flags.TryGetValue(k, out var v) ? v : 0;
    }

    public sealed class Faction
    {
        public string Id, Name, Leader, Color;
        public List<string> Members = new List<string>();
        /// <summary>A coalition formed against one aggressive power (its members defend each other only against it).</summary>
        public string Against;
    }

    public sealed class WarGoal
    {
        public List<int> Provinces = new List<int>();
        public double Threshold = 1;
        public string EventOnWin, EventTag;
        public bool Fired;
        /// <summary>Months after which the great powers impose a settlement if the attackers are clearly ahead (0 = never).</summary>
        public int MediateAfter = 12;
    }

    public sealed class War
    {
        public int Id;
        public string Name;
        public List<string> Attackers = new List<string>();
        public List<string> Defenders = new List<string>();
        public int Started;
        public WarGoal Goal;
        public double BattleScore;
        public Dictionary<string, double> Casualties = new Dictionary<string, double>();
        public List<string> Capitulated = new List<string>();
        public bool Total;
        /// <summary>Day until which a ceasefire holds (no attacks between the sides).</summary>
        public int CeasefireUntil;
        /// <summary>An armistice: the fighting has stopped while the peace is negotiated.</summary>
        public bool Armistice;
        public int ArmisticeDay;
    }

    public sealed class LogEntry
    {
        public int Turn;
        public GameDate Date;
        public string Text;
        public LogKind Kind;
        public int Prov;
        public List<string> Tags;
    }

    public sealed class PendingOption
    {
        public string Label, Tooltip;
    }

    public enum PendingKind { Event, PeaceOffer, CallToArms, Notice, TradeOffer, Election, Proposal, Council }

    public sealed class Pending
    {
        public int Id;
        public PendingKind Kind;
        public string EventId, Title, Desc, Pic, Subject;
        public bool News;
        public List<PendingOption> Options = new List<PendingOption>();
        // payloads
        public int WarId;
        public string Side, Ally;
        public PeaceTerms Terms;
        public int Ref;
    }

    public enum DisasterKind { Earthquake, Flood, Hurricane, Drought, Famine, Fire, Epidemic, Eruption, Explosion, Pandemic }

    /// <summary>A natural (or man-made) disaster awaiting the government's response.</summary>
    public sealed class Disaster
    {
        public int Id, Month;
        /// <summary>The day it struck (for the map's effects, which build up and die away over the following weeks).</summary>
        public int Day;
        public DisasterKind Kind;
        public string Name, Tag, Desc;
        public List<int> Provs = new List<int>();
        public double Deaths;      // killed outright
        public double AtRisk;      // further deaths from hunger, exposure and disease that relief can prevent
        public double Homeless;
        public double Damage;      // property destroyed, current dollars
        public double Devastation; // share of the provinces' output lost
        public int Historical = -1; // the response the government actually chose (historical AI)
        public bool Resolved;
    }

    public sealed class PeaceTerms
    {
        public List<(int prov, string to)> Cede = new List<(int, string)>();
        public List<Reparations> Reparations = new List<Reparations>();
        public List<Release> Release = new List<Release>();
        /// <summary>Other settlement clauses: subjects, annexation, demilitarised zones, occupation, government change…</summary>
        public List<DealItem> Clauses = new List<DealItem>();
        public bool IsWhite => Cede.Count == 0 && Reparations.Count == 0 && Release.Count == 0 && Clauses.Count == 0;
    }

    public sealed class Reparations
    {
        public string From, To;
        public double Share;
        public int Months;
    }

    public sealed class Release
    {
        public string Tag, From;
        public List<int> Provs = new List<int>();
    }

    public sealed class BattleReport
    {
        public int Prov;
        public List<string> Attackers, Defenders;
        public double AtkPower, DefPower, AtkLoss, DefLoss; // losses in men
        public bool Won;
        public int Destroyed;
        public int RetreatedTo = -1;
    }

    public sealed class GameState
    {
        /// <summary>Save format: 3 added formations, fleets, air wings, diplomacy, espionage, councils and intelligence.</summary>
        public const int CurrentVersion = 3;
        public int Version = CurrentVersion;
        public int Seed, Rng;
        public int Turn = 1;
        public GameDate Date = new GameDate(1900, 1);
        public int MonthsPerTurn = 3;
        public string Player;
        public Dictionary<string, Nation> Nations = new Dictionary<string, Nation>();
        public Province[] Provinces; // index = id; [0] placeholder
        public Dictionary<int, Unit> Units = new Dictionary<int, Unit>();
        public int NextUnitId = 1;
        public int NextOrderId = 1;
        public List<War> Wars = new List<War>();
        public int NextWarId = 1;
        public List<Faction> Factions = new List<Faction>();
        public Dictionary<string, double> Relations = new Dictionary<string, double>();
        public Dictionary<string, int> FiredEvents = new Dictionary<string, int>();
        public Dictionary<string, double> Flags = new Dictionary<string, double>();
        public List<LogEntry> Log = new List<LogEntry>();
        public List<Pending> Pending = new List<Pending>();
        public int NextPendingId = 1;
        public string GameOverReason;
        public bool GameOverVictory;
        public bool HistoricalAI = true;
        public List<RoadEdge> Roads = new List<RoadEdge>();
        public List<Disaster> Disasters = new List<Disaster>();
        public int NextDisasterId = 1;
        /// <summary>Days since 1 January 1900 (the military clock).</summary>
        public int Day;
        public List<Battle> Battles = new List<Battle>();
        public int NextBattleId = 1;
        public List<TradeDeal> Trade = new List<TradeDeal>();
        public int NextTradeId = 1;
        public Dictionary<int, Formation> Formations = new Dictionary<int, Formation>();
        public int NextFormationId = 1;
        public Dictionary<int, Fleet> Fleets = new Dictionary<int, Fleet>();
        public int NextFleetId = 1;
        /// <summary>Buildings placed on the map (build mode).</summary>
        public List<Structure> Structures = new List<Structure>();
        public int NextStructureId = 1;
        public Dictionary<int, AirWing> Wings = new Dictionary<int, AirWing>();
        public int NextWingId = 1;
        public List<Proposal> Proposals = new List<Proposal>();
        public int NextProposalId = 1;
        /// <summary>Signed treaties and settlements: the diplomatic history.</summary>
        public List<Treaty> Treaties = new List<Treaty>();
        public int NextTreatyId = 1;
        public Dictionary<int, Spy> Spies = new Dictionary<int, Spy>();
        public int NextSpyId = 1;
        /// <summary>The player's intelligence picture, province by province (what was seen, and when).</summary>
        public Dictionary<int, ProvIntel> Intel = new Dictionary<int, ProvIntel>();
        /// <summary>Battle plans: a front, an objective and the divisions carrying them out (see BattlePlans.cs).</summary>
        public List<BattlePlan> Plans = new List<BattlePlan>();
        public int NextPlanId = 1;
        /// <summary>Formations the player asked to reorganise once they meet (transfer dialogs to open).</summary>
        public List<int[]> TransferReady = new List<int[]>();
        /// <summary>The save was written by an older version and upgraded on load.</summary>
        [NonSerialized] public bool Migrated;
        /// <summary>Naval battles and air combats of the day (for the map's effects).</summary>
        [NonSerialized] public List<(int x, int y, int kind)> Clashes = new List<(int, int, int)>();

        // runtime caches (not saved)
        [NonSerialized] public List<BattleReport> LastBattles = new List<BattleReport>();
        /// <summary>Supply maps, refreshed weekly.</summary>
        [NonSerialized] public Dictionary<string, HashSet<int>> Supply = new Dictionary<string, HashSet<int>>();
        [NonSerialized] public Dictionary<int, int> RoadIndex = new Dictionary<int, int>();
        [NonSerialized] public List<int>[] RoadsOf;

        public int Now => Date.Index;
        public double GetFlag(string k) => Flags.TryGetValue(k, out var v) ? v : 0;
        public bool IsOver => GameOverReason != null;
    }
}
