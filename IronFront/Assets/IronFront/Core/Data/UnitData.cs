using System.Collections.Generic;
using IronFront.Core.Sim;

namespace IronFront.Core.Data
{
    /// <summary>
    /// Costs are in 1900 US dollars and are scaled by inflation (CPI × the nation's price level)
    /// at the moment of purchase. Upkeep is per month.
    /// </summary>
    public sealed class LandUnitDef
    {
        public UnitType Type;
        public string Id, Name, Short, Tech, Desc;
        public double Cost, Upkeep, Men;
        /// <summary>
        /// Days to assemble from trained reservists. In August 1914 French active units reached war strength on the
        /// 2nd–3rd day of mobilisation, reserve regiments on the 3rd–5th, cavalry and artillery moved from the 3rd–4th;
        /// motorised and armoured formations also wait on vehicles from the depots and factories.
        /// </summary>
        public int Days;
        public double Atk, Def;
        /// <summary>
        /// The division's fighting values as in Hearts of Iron IV: organisation (cohesion) and HP (the strength pool),
        /// soft and hard attack (attacks an hour against unarmoured and armoured targets), defense (attacks it can absorb
        /// when attacked) and breakthrough (the same when it is the attacker), hardness (how much of it is armoured),
        /// armour and piercing, and the frontage it takes in a battle.
        /// </summary>
        public double Org, Hp, SoftAtk, HardAtk, Defense, Breakthrough, Hardness, Armor, Piercing, Width;
        /// <summary>March speed on a good road, km per day.</summary>
        public double Speed;
        public bool Motor;
        public double OilPeace, OilWar; // barrels per month
    }

    public sealed class ShipDef
    {
        public ShipType Type;
        public string Id, Name, Tech, Desc;
        public double Cost, Upkeep, Power, Raid, Crew;
        public int Months;
        public double OilPeace, OilWar;
        /// <summary>Cruising speed, km a day (the slowest ship sets a fleet's pace).</summary>
        public double Speed;
        /// <summary>Port level needed to build the class (battleships and carriers need a naval base).</summary>
        public int Yard;
    }

    public sealed class AirDef
    {
        public AirType Type;
        public string Id, Name, Tech, Desc;
        public double Cost, Upkeep, Power, Aircraft, Crew;
        public int Months;
        public double OilPeace, OilWar;
        /// <summary>Combat radius in km before the range technologies (see <see cref="Sim.Air.Range"/>).</summary>
        public double Range;
    }

    public static class UnitData
    {
        public static readonly Dictionary<UnitType, LandUnitDef> Land = new Dictionary<UnitType, LandUnitDef>
        {
            [UnitType.Inf] = new LandUnitDef
            {
                Type = UnitType.Inf, Id = "inf", Name = "Infantry Division", Short = "INF", Cost = 1_500_000, Upkeep = 312_500, Men = 15_000, Days = 3,
                Atk = 4, Def = 5, Speed = 24,
                Org = 60, Hp = 200, SoftAtk = 48, HardAtk = 4, Defense = 170, Breakthrough = 22, Hardness = 0, Armor = 0, Piercing = 4, Width = 18,
                Desc = "15,000 riflemen with machine-gun companies, field kitchens and horse-drawn trains. Cheap, sturdy, good at holding ground.",
            },
            [UnitType.Cav] = new LandUnitDef
            {
                Type = UnitType.Cav, Id = "cav", Name = "Cavalry Division", Short = "CAV", Cost = 2_000_000, Upkeep = 200_000, Men = 7_000, Days = 3,
                Atk = 5, Def = 3, Speed = 36,
                Org = 70, Hp = 120, SoftAtk = 34, HardAtk = 2, Defense = 90, Breakthrough = 28, Hardness = 0, Armor = 0, Piercing = 2, Width = 12,
                Desc = "Seven thousand sabres and 8,000 horses. Fast scouts and raiders — until they meet a machine gun.",
            },
            [UnitType.Art] = new LandUnitDef
            {
                Type = UnitType.Art, Id = "art", Name = "Artillery Brigade", Short = "ART", Cost = 1_800_000, Upkeep = 125_000, Men = 4_000, Days = 4,
                Atk = 7, Def = 3, Speed = 20,
                Org = 30, Hp = 60, SoftAtk = 85, HardAtk = 10, Defense = 35, Breakthrough = 12, Hardness = 0, Armor = 0, Piercing = 12, Width = 9,
                Desc = "72 field guns and howitzers. Breaks fortifications and entrenched defenders; weak on its own.",
            },
            [UnitType.Tank] = new LandUnitDef
            {
                Type = UnitType.Tank, Id = "tank", Name = "Armoured Division", Short = "ARM", Cost = 6_000_000, Upkeep = 450_000, Men = 10_000, Days = 10,
                Atk = 12, Def = 5, Speed = 40, Motor = true, OilPeace = 4_000, OilWar = 15_000, Tech = "tanks",
                Org = 40, Hp = 150, SoftAtk = 80, HardAtk = 40, Defense = 90, Breakthrough = 150, Hardness = 0.65, Armor = 25, Piercing = 30, Width = 24,
                Desc = "Tanks, half-tracks and motorised support. Punches through trenches and exploits breakthroughs. Burns oil.",
            },
            [UnitType.Mot] = new LandUnitDef
            {
                Type = UnitType.Mot, Id = "mot", Name = "Motorised Division", Short = "MOT", Cost = 3_500_000, Upkeep = 400_000, Men = 15_000, Days = 6,
                Atk = 6, Def = 6, Speed = 45, Motor = true, OilPeace = 2_500, OilWar = 9_000, Tech = "motorization",
                Org = 60, Hp = 200, SoftAtk = 48, HardAtk = 5, Defense = 170, Breakthrough = 26, Hardness = 0.15, Armor = 0, Piercing = 5, Width = 18,
                Desc = "Truck-borne infantry that keeps pace with the tanks. Burns oil.",
            },
        };

        public static readonly Dictionary<ShipType, ShipDef> Ships = new Dictionary<ShipType, ShipDef>
        {
            [ShipType.BB] = new ShipDef { Type = ShipType.BB, Id = "bb", Name = "Battleship", Cost = 5_000_000, Upkeep = 100_000, Power = 10, Raid = 0, Crew = 750, Months = 24, OilPeace = 5_000, OilWar = 15_000, Speed = 700, Yard = 2, Desc = "Capital ships decide who rules the waves — and who gets blockaded. Built only at a naval base." },
            [ShipType.CR] = new ShipDef { Type = ShipType.CR, Id = "cr", Name = "Cruiser", Cost = 1_800_000, Upkeep = 35_000, Power = 3, Raid = 1, Crew = 450, Months = 12, OilPeace = 2_000, OilWar = 6_000, Speed = 850, Yard = 1, Desc = "Escorts convoys, hunts raiders and protects troop transports." },
            [ShipType.SUB] = new ShipDef { Type = ShipType.SUB, Id = "sub", Name = "Submarine", Cost = 350_000, Upkeep = 7_000, Power = 0.5, Raid = 3, Crew = 35, Months = 8, OilPeace = 250, OilWar = 900, Speed = 450, Yard = 1, Tech = "submarines", Desc = "Strangles enemy trade. Does little against battle fleets." },
            [ShipType.CV] = new ShipDef { Type = ShipType.CV, Id = "cv", Name = "Aircraft Carrier", Cost = 14_000_000, Upkeep = 170_000, Power = 14, Raid = 1, Crew = 2_000, Months = 30, OilPeace = 8_000, OilWar = 24_000, Speed = 750, Yard = 3, Tech = "naval_aviation", Desc = "Projects air power across the oceans. Built only at a major naval base." },
            [ShipType.TR] = new ShipDef { Type = ShipType.TR, Id = "tr", Name = "Troopship Flotilla", Cost = 600_000, Upkeep = 8_000, Power = 0, Raid = 0, Crew = 300, Months = 6, OilPeace = 300, OilWar = 900, Speed = 400, Yard = 1, Desc = "Liners and freighters taken up for trooping: each flotilla carries one division across the sea." },
        };

        public static readonly Dictionary<AirType, AirDef> Air = new Dictionary<AirType, AirDef>
        {
            [AirType.FTR] = new AirDef { Type = AirType.FTR, Id = "ftr", Name = "Fighter Wing", Cost = 500_000, Upkeep = 30_000, Power = 1, Aircraft = 50, Crew = 400, Months = 3, OilPeace = 1_000, OilWar = 3_000, Range = 250, Tech = "fighters", Desc = "Fifty fighters: win the sky over the front, escort bombers, intercept raids." },
            [AirType.BMB] = new AirDef { Type = AirType.BMB, Id = "bmb", Name = "Bomber Wing", Cost = 900_000, Upkeep = 50_000, Power = 1.5, Aircraft = 25, Crew = 500, Months = 4, OilPeace = 1_500, OilWar = 5_000, Range = 450, Tech = "bombers", Desc = "Twenty-five bombers: bomb industry and railways, or support the troops in battle." },
            [AirType.RCN] = new AirDef { Type = AirType.RCN, Id = "rcn", Name = "Reconnaissance Wing", Cost = 300_000, Upkeep = 18_000, Power = 0.2, Aircraft = 24, Crew = 150, Months = 2, OilPeace = 400, OilWar = 1_200, Range = 350, Tech = "aerial_recon", Desc = "Two dozen observation aircraft with cameras: survey enemy cities, bases and troop concentrations in full detail." },
            [AirType.NAV] = new AirDef { Type = AirType.NAV, Id = "nav", Name = "Maritime Patrol Wing", Cost = 700_000, Upkeep = 40_000, Power = 0.8, Aircraft = 18, Crew = 300, Months = 4, OilPeace = 900, OilWar = 3_000, Range = 700, Tech = "seaplanes", Desc = "Flying boats and patrol bombers: find fleets and convoys at sea, and hunt submarines." },
            [AirType.TRN] = new AirDef { Type = AirType.TRN, Id = "trn", Name = "Air Transport Wing", Cost = 600_000, Upkeep = 35_000, Power = 0, Aircraft = 30, Crew = 250, Months = 3, OilPeace = 800, OilWar = 2_500, Range = 800, Tech = "air_transport", Desc = "Transport aircraft: fly supplies to cut-off or distant troops." },
        };

        /// <summary>Battle frontage of a province by terrain (HOI4's combat widths): how many divisions fight at once.</summary>
        public static readonly Dictionary<char, double> CombatWidth = new Dictionary<char, double>
        {
            ['P'] = 90, ['F'] = 84, ['H'] = 80, ['M'] = 75, ['D'] = 90, ['J'] = 84, ['S'] = 78, ['T'] = 80,
        };

        public static readonly Dictionary<char, double> TerrainDef = new Dictionary<char, double>
        {
            ['P'] = 1, ['F'] = 1.15, ['H'] = 1.25, ['M'] = 1.5, ['D'] = 1, ['J'] = 1.3, ['S'] = 1.2, ['T'] = 1,
        };

        /// <summary>How much harder it is to move through (and build across) each terrain.</summary>
        public static readonly Dictionary<char, double> TerrainRough = new Dictionary<char, double>
        {
            ['P'] = 1, ['F'] = 1.25, ['H'] = 1.45, ['M'] = 2.4, ['D'] = 1.35, ['J'] = 2.0, ['S'] = 1.8, ['T'] = 1.6,
        };

        public static LandUnitDef LandById(string id)
        {
            foreach (var d in Land.Values) if (d.Id == id) return d;
            return null;
        }

        public static bool IsLand(string id) => LandById(id) != null;
        public static bool IsShip(string id) { foreach (var d in Ships.Values) if (d.Id == id) return true; return false; }
        public static bool IsAir(string id) { foreach (var d in Air.Values) if (d.Id == id) return true; return false; }
        public static ShipDef ShipById(string id) { foreach (var d in Ships.Values) if (d.Id == id) return d; return null; }
        public static AirDef AirById(string id) { foreach (var d in Air.Values) if (d.Id == id) return d; return null; }
    }

    /// <summary>Construction prices in 1900 dollars (scaled by inflation when ordered).</summary>
    public static class BuildCosts
    {
        public const double FactoryBase = 15_000_000, FactoryPerLevel = 1_000_000;
        public const int FactoryMonths = 12;
        public const double DevelopBase = 20_000_000;
        public const int DevelopMonths = 18;
        public const double FortPerLevel = 8_000_000;
        public const int FortMonths = 12;
        /// <summary>Harbours: quays, cranes, dry docks (level 2 = naval base, 3 = major naval base with building slips).</summary>
        public const double PortPerLevel = 12_000_000;
        public const int PortMonths = 18;
        /// <summary>Airfields: a grass strip and hangars at level 1, concrete runways and workshops at 3.</summary>
        public const double AirfieldPerLevel = 2_500_000;
        public const int AirfieldMonths = 6;

        /// <summary>Cost per km by road level (index = RoadLevel) and for railways.</summary>
        public static readonly double[] RoadPerKm = { 0, 3_000, 10_000, 45_000 };
        public const double RailPerKm = 35_000, DoubleTrackPerKm = 25_000;
        /// <summary>Kilometres completed per month.</summary>
        public static readonly double[] RoadKmPerMonth = { 0, 80, 40, 15 };
        public const double RailKmPerMonth = 25;

        public static readonly string[] RoadNames = { "No road", "Dirt track", "Paved road", "Highway" };
    }
}
