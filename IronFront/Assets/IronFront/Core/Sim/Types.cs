using System;
using System.Collections.Generic;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    public enum UnitType { Inf, Cav, Art, Tank, Mot }
    public enum ShipType { BB, CR, SUB, CV }
    public enum AirType { FTR, BMB }
    public enum ConstructionKind { Factory, Develop, Fort }
    public enum LawCategory { Conscription, Economy, Trade, Society }
    public enum LogKind { Info, War, Battle, Diplo, Event, Econ, Bad, Good, Disaster }

    /// <summary>Road quality on a link between two provinces. Railways are tracked separately.</summary>
    public enum RoadLevel : byte { None = 0, Track = 1, Road = 2, Highway = 3 }

    public struct GameDate
    {
        public int Y, M; // M = 1..12
        public GameDate(int y, int m) { Y = y; M = m; }
        public int Index => (Y - 1900) * 12 + (M - 1);
        public double YearFrac => Y + (M - 1) / 12.0;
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
        /// <summary>Days of movement left this turn.</summary>
        public double Days;
        public bool Oos; // out of supply
        public bool Rail; // travelling by train this turn
        public SeaTransit Transit;
    }

    public sealed class SeaTransit
    {
        public int From, To, Turns, Total;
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

        public void Add(Mods o)
        {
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

    public sealed class ProductionItem
    {
        public string Kind; // "inf", "bb", "ftr"…
        public int Prov;
        public double Months, Total;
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
        public double Civil, Army, Navy, Air, Interest, ReparationsOut, ReparationsIn, OilImports, Construction, Production, Intel;
        public double Net, Inflation;
        public double OilProd, OilUse; // barrels per month
        public double ManpowerMax, ManpowerRegen;
        public double Research, Pp, MilitaryCapacity;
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
        public int[] Navy = new int[4];
        public int[] Air = new int[2];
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

        [NonSerialized] public Accounts Last = new Accounts();

        public string Law(LawCategory c) => Laws.TryGetValue(c, out var v) ? v : null;
        public bool HasTech(string id) => Techs.Contains(id);
        public double GetFlag(string k) => Flags.TryGetValue(k, out var v) ? v : 0;
    }

    public sealed class Faction
    {
        public string Id, Name, Leader, Color;
        public List<string> Members = new List<string>();
    }

    public sealed class WarGoal
    {
        public List<int> Provinces = new List<int>();
        public double Threshold = 1;
        public string EventOnWin, EventTag;
        public bool Fired;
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

    public enum PendingKind { Event, PeaceOffer, CallToArms, Notice }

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
        public bool IsWhite => Cede.Count == 0 && Reparations.Count == 0 && Release.Count == 0;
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
        public int Version = 2;
        public int Seed, Rng;
        public int Turn = 1;
        public GameDate Date = new GameDate(1900, 1);
        public int MonthsPerTurn = 3;
        public string Player;
        public Dictionary<string, Nation> Nations = new Dictionary<string, Nation>();
        public Province[] Provinces; // index = id; [0] placeholder
        public Dictionary<int, Unit> Units = new Dictionary<int, Unit>();
        public int NextUnitId = 1;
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

        // runtime caches (not saved)
        [NonSerialized] public List<BattleReport> LastBattles = new List<BattleReport>();
        [NonSerialized] public Dictionary<int, int> RoadIndex = new Dictionary<int, int>();
        [NonSerialized] public List<int>[] RoadsOf;

        public int Now => Date.Index;
        public double GetFlag(string k) => Flags.TryGetValue(k, out var v) ? v : 0;
        public bool IsOver => GameOverReason != null;
    }
}
