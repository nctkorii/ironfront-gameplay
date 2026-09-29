using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Map;

namespace IronFront.Core.Sim
{
    /// <summary>Builds the January 1900 scenario from the static data and the generated map.</summary>
    public static class Setup
    {
        static readonly Dictionary<string, int> Forts = new Dictionary<string, int>
        {
            ["Metz"] = 2, ["Strasbourg"] = 1, ["Nancy"] = 2, ["Reims"] = 1, ["Dijon"] = 1, ["Liège"] = 2, ["Antwerp"] = 2, ["Königsberg"] = 1, ["Kiel"] = 1, ["Posen"] = 1,
            ["Lemberg"] = 1, ["Krakau"] = 1, ["Trento"] = 2, ["Trieste"] = 1, ["Warsaw"] = 1, ["Kovno"] = 1, ["Brest-Litovsk"] = 1, ["Kars"] = 1,
            ["Adrianople"] = 1, ["Constantinople"] = 2, ["Port Arthur"] = 3, ["Crimea"] = 1, ["St. Petersburg"] = 1, ["Vladivostok"] = 1,
            ["Belgrade"] = 1, ["Bucharest"] = 1, ["Sarajevo"] = 1, ["Tsingtao"] = 1, ["Paris"] = 1, ["Verdun"] = 2,
        };

        static readonly (string a, string b, double v)[] StartRelations =
        {
            ("FRA", "GER", -60), ("FRA", "RUS", 60), ("GER", "AUH", 70), ("GER", "ITA", 30), ("AUH", "ITA", -10),
            ("AUH", "SER", 10), ("RUS", "SER", 30), ("RUS", "AUH", -25), ("RUS", "JAP", -40), ("GBR", "GER", 0),
            ("GBR", "FRA", -15), ("GBR", "RUS", -30), ("GBR", "JAP", 25), ("GBR", "USA", 30), ("USA", "SPA", -40),
            ("OTT", "RUS", -50), ("OTT", "GRE", -40), ("OTT", "ITA", -15), ("OTT", "BUL", -30), ("OTT", "SER", -30),
            ("BUL", "SER", -30), ("GRE", "BUL", -30), ("ROM", "AUH", -20), ("ROM", "BUL", -15), ("CHI", "JAP", -50),
            ("CHI", "RUS", -30), ("GBR", "TRA", -90), ("GBR", "ORA", -90), ("TRA", "ORA", 100), ("BOL", "CHL", -40),
            ("PRU", "CHL", -40), ("PAR", "BOL", -30), ("COL", "USA", -10), ("MEX", "USA", -10), ("GER", "OTT", 30),
            ("GBR", "POR", 50), ("GBR", "BEL", 40), ("GER", "RUS", 10), ("FRA", "ITA", -10), ("GBR", "OTT", 20),
            ("KOR", "JAP", -30), ("KOR", "CHI", 20), ("GBR", "HOL", 20), ("USA", "JAP", 10), ("FRA", "SPA", 20),
            ("ARG", "CHL", -20), ("BRA", "ARG", -10), ("PER", "RUS", -10), ("PER", "GBR", -10), ("AFG", "GBR", -20),
            ("ETH", "ITA", -50), ("MOR", "FRA", -20), ("SIA", "FRA", -20), ("GRE", "GBR", 20), ("ROM", "GER", 20),
        };

        static string GovFamily(Gov g) => g == Gov.AbsoluteMonarchy || g == Gov.ConstitutionalMonarchy ? "monarchy" : g.ToString();

        static readonly Dictionary<string, (string consc, string econ, string trade, string society)> LawDefaults = new Dictionary<string, (string, string, string, string)>
        {
            ["GBR"] = ("volunteer", "laissez_faire", "free_trade", "liberal"),
            ["USA"] = ("volunteer", "laissez_faire", "protectionism", "liberal"),
            ["FRA"] = ("extensive", null, "protectionism", "liberal"),
            ["GER"] = ("extensive", null, "protectionism", null),
            ["AUH"] = ("extensive", null, "protectionism", null),
            ["RUS"] = ("extensive", null, "protectionism", "repression"),
            ["ITA"] = ("extensive", null, "protectionism", null),
            ["JAP"] = ("extensive", null, "protectionism", "propaganda"),
            ["OTT"] = ("extensive", null, null, "repression"),
            ["HOL"] = ("volunteer", null, "free_trade", "liberal"),
            ["BEL"] = (null, null, "free_trade", "liberal"),
            ["DEN"] = (null, null, "free_trade", "liberal"),
            ["SWI"] = (null, null, null, "liberal"),
            ["SWE"] = (null, null, null, "liberal"),
            ["CHI"] = (null, null, null, "repression"),
        };

        /// <summary>
        /// Peacetime establishment in January 1900, in divisions of ~15,000 men (Germany ~600,000 men,
        /// France ~590,000, Russia ~900,000, Britain ~450,000 including the South African field force and India).
        /// </summary>
        static readonly Dictionary<string, int> Armies1900 = new Dictionary<string, int>
        {
            ["GER"] = 40, ["FRA"] = 38, ["RUS"] = 60, ["AUH"] = 24, ["ITA"] = 17, ["GBR"] = 30, ["USA"] = 5, ["JAP"] = 12,
            ["OTT"] = 16, ["CHI"] = 20, ["SPA"] = 8,
        };

        public static int ArmySize(string tag) =>
            Armies1900.TryGetValue(tag, out int v) ? v : NationData.ByTag.TryGetValue(tag, out var d) ? d.Army : 2;

        // Garrisons placed before the automatic distribution (province, type, divisions).
        static readonly Dictionary<string, (string prov, UnitType type, int n)[]> Garrisons = new Dictionary<string, (string, UnitType, int)[]>
        {
            ["GBR"] = new[]
            {
                ("Cape Town", UnitType.Inf, 3), ("Natal", UnitType.Inf, 4), ("Kimberley", UnitType.Inf, 2), ("Natal", UnitType.Art, 1), ("Mafeking", UnitType.Cav, 1),
                ("Delhi", UnitType.Inf, 2), ("Lahore", UnitType.Inf, 2), ("Peshawar", UnitType.Inf, 2), ("Calcutta", UnitType.Inf, 1), ("Bombay", UnitType.Inf, 1), ("Madras", UnitType.Inf, 1),
                ("Cairo", UnitType.Inf, 1), ("London", UnitType.Inf, 2), ("Birmingham", UnitType.Inf, 1), ("Dublin", UnitType.Inf, 1), ("Montreal", UnitType.Inf, 1),
            },
            ["TRA"] = new[] { ("Pretoria", UnitType.Inf, 2), ("Pretoria", UnitType.Cav, 1), ("Lydenburg", UnitType.Inf, 1) },
            ["ORA"] = new[] { ("Bloemfontein", UnitType.Inf, 1), ("Kroonstad", UnitType.Cav, 1) },
            ["USA"] = new[] { ("Washington", UnitType.Inf, 1), ("Luzon", UnitType.Inf, 2), ("San Antonio", UnitType.Cav, 1), ("San Francisco", UnitType.Inf, 1) },
            ["JAP"] = new[] { ("Tokyo", UnitType.Inf, 3), ("Osaka", UnitType.Inf, 2), ("Fukuoka", UnitType.Inf, 1), ("Hiroshima", UnitType.Inf, 2), ("Taiwan", UnitType.Inf, 1), ("Sendai", UnitType.Inf, 1), ("Nagoya", UnitType.Art, 1) },
            ["RUS"] = new[] { ("Port Arthur", UnitType.Inf, 2), ("Vladivostok", UnitType.Inf, 1), ("Tashkent", UnitType.Inf, 2), ("Tiflis", UnitType.Inf, 2) },
            ["FRA"] = new[] { ("Algiers", UnitType.Inf, 2), ("Tonkin", UnitType.Inf, 1) },
            ["ITA"] = new[] { ("Eritrea", UnitType.Inf, 1) },
            ["OTT"] = new[] { ("Baghdad", UnitType.Inf, 1), ("Damascus", UnitType.Inf, 1), ("Tripoli", UnitType.Inf, 1) },
        };

        static bool _registered;

        public static void RegisterContent()
        {
            if (_registered) return;
            _registered = true;
            Events.Register(EventsHistorical.Build());
            Events.Register(EventsRandom.Build());
            EventsHistorical.RegisterHooks();
        }

        public static GameState NewGame(MapData map, string player, int seed = 1900, bool historicalAI = true)
        {
            RegisterContent();
            var defs = ProvinceData.All;
            if (map.Provinces.Length != defs.Count + 1) throw new InvalidOperationException($"Map has {map.Provinces.Length - 1} provinces, data has {defs.Count}");
            var g = new GameState { Seed = seed, Rng = seed * 7919, Player = player, HistoricalAI = historicalAI };

            g.Provinces = new Province[defs.Count + 1];
            g.Provinces[0] = new Province { Id = 0, Name = "", Owner = "", Controller = "" };
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                g.Provinces[i + 1] = new Province
                {
                    Id = i + 1, Name = d.Name, Owner = d.Owner, Controller = d.Owner, Cores = new List<string>(d.Cores), Claims = new List<string>(d.Claims),
                    Colony = d.Colony, Terrain = d.Terrain, Pop = d.Pop * 1e6, Dev = d.Dev, Ind = d.Ind, Fort = Forts.TryGetValue(d.Name, out int f) ? f : 0,
                    Res = d.Res, ResYear = d.ResYear, Vp = d.Vp,
                };
            }
            AttachGeometry(g, map);

            foreach (var def in NationData.All)
            {
                int cap = defs.FindIndex(p => p.Owner == def.Tag && p.Capital);
                LawDefaults.TryGetValue(def.Tag, out var ld);
                var pop = def.Pop ?? new[] { 25f, 50f, 10f, 15f };
                var n = new Nation
                {
                    Tag = def.Tag, Name = def.Name, Adj = def.Adj, Color = def.Color, Flag = def.Flag, Gov = def.Gov,
                    Pop = new double[] { pop[0], pop[1], pop[2], pop[3] },
                    Alive = !def.Dormant, Major = def.Major, Capital = cap >= 0 ? cap + 1 : 0,
                    Debt = def.Debt, Pp = def.Major ? 50 : 25,
                    Stability = def.Gov == Gov.AbsoluteMonarchy ? 55 : 62,
                    WarSupport = 30 + def.Aggression * 20,
                    Techs = TechData.Starting(def.Tech),
                    Admin = def.Admin, Aggression = def.Aggression,
                };
                n.Laws[LawCategory.Conscription] = ld.consc ?? "limited";
                n.Laws[LawCategory.Economy] = ld.econ ?? "mixed";
                n.Laws[LawCategory.Trade] = ld.trade ?? "export_focus";
                n.Laws[LawCategory.Society] = ld.society ?? "traditional";
                n.Navy[(int)ShipType.BB] = def.Battleships;
                n.Navy[(int)ShipType.CR] = def.Cruisers;
                g.Nations[def.Tag] = n;
            }

            // relations: similar governments start friendlier, then the historical table
            var tags = g.Nations.Keys.ToList();
            for (int i = 0; i < tags.Count; i++)
                for (int j = i + 1; j < tags.Count; j++)
                    Relations.Set(g, tags[i], tags[j], GovFamily(g.Nations[tags[i]].Gov) == GovFamily(g.Nations[tags[j]].Gov) ? 10 : 0);
            foreach (var (a, b, v) in StartRelations) if (g.Nations.ContainsKey(a) && g.Nations.ContainsKey(b)) Relations.Set(g, a, b, v);

            foreach (var n in g.Nations.Values) n.CoreVP = g.Provinces.Where(p => p.Cores.Contains(n.Tag)).Sum(p => p.Vp);

            // alliances of 1900
            AddFaction(g, "triple_alliance", "Triple Alliance", "GER", "#6c7179", "GER", "AUH", "ITA");
            AddFaction(g, "dual_alliance", "Franco-Russian Alliance", "FRA", "#3558b0", "FRA", "RUS");
            g.Nations["GBR"].Guarantees.Add("BEL");

            // armies
            var byName = new Dictionary<string, int>();
            foreach (var p in g.Provinces) if (p.Id > 0) byName[p.Name] = p.Id;
            foreach (var def in NationData.All)
            {
                if (def.Dormant) continue;
                var n = g.Nations[def.Tag];
                int total = ArmySize(def.Tag);
                if (Garrisons.TryGetValue(def.Tag, out var gar))
                    foreach (var (pname, type, count) in gar)
                    {
                        if (!byName.TryGetValue(pname, out int pid) || g.Provinces[pid].Owner != def.Tag) continue;
                        for (int k = 0; k < count; k++) Place(g, def.Tag, pid, type);
                        total -= count;
                    }
                var home = g.Provinces.Where(p => p.Id > 0 && p.Owner == def.Tag && p.Cores.Contains(def.Tag)).OrderByDescending(p => p.Vp + p.Dev).ToList();
                if (home.Count == 0) continue;
                int spread = Math.Min(home.Count, Math.Max(4, (int)Math.Ceiling(total * 0.5)));
                for (int k = 0; k < Math.Max(0, total); k++)
                {
                    var p = k == 0 && n.Capital > 0 ? g.Provinces[n.Capital] : home[k % spread];
                    var type = k % 5 == 4 ? UnitType.Art : k % 7 == 5 && def.Tech <= 2 ? UnitType.Cav : UnitType.Inf;
                    Place(g, def.Tag, p.Id, type);
                }
            }

            // the Second Boer War is already under way
            var boer = new War { Id = g.NextWarId++, Name = "Second Boer War", Started = g.Now - 3 };
            boer.Attackers.AddRange(new[] { "TRA", "ORA" });
            boer.Defenders.Add("GBR");
            g.Wars.Add(boer);
            g.Flags["boer_war"] = 1;
            // the bittereinders: a people in arms that fought on for two years after its capitals fell
            foreach (var bt in new[] { "TRA", "ORA" })
            {
                var bn = g.Nations[bt];
                bn.Flags["resolve"] = 30;
                bn.WarSupport = 75;
            }
            // Britain's war aim from the outset: the annexation of both republics
            foreach (var bp in g.Provinces)
                if (bp != null && (bp.Owner == "TRA" || bp.Owner == "ORA") && !bp.Claims.Contains("GBR")) bp.Claims.Add("GBR");

            // the governments of 1900 take office before the economy is calibrated (their ministers' traits count)
            Leaders.Init(g);
            Roads.BuildInitialNetwork(g);
            // harbours, fleets, the chain of command
            Naval.InitPorts(g);
            Naval.InitNavies(g);
            foreach (var n in g.Nations.Values)
                if (n.Alive) Formations.Organise(g, n.Tag, n.Major && Q.DivisionCount(g, n.Tag) >= 12);
            Leaders.InitGenerals(g);
            Weather.Update(g);
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
            Economy.Calibrate(g);
            Economy.InitEconomy(g);
            Military.ResetDays(g);
            g.MonthsPerTurn = Turns.MonthsPerTurnFor(g);
            Military.ResetDays(g);
            return g;
        }

        static void AddFaction(GameState g, string id, string name, string leader, string color, params string[] members)
        {
            var f = new Faction { Id = id, Name = name, Leader = leader, Color = color };
            f.Members.AddRange(members);
            g.Factions.Add(f);
            foreach (var m in members) g.Nations[m].Faction = id;
        }

        static void Place(GameState g, string tag, int prov, UnitType type)
        {
            int id = g.NextUnitId++;
            g.Units[id] = new Unit { Id = id, Owner = tag, Type = type, Prov = prov, Entrench = 1, Exp = 0.1, Name = DivisionNames.Next(g, tag, type), Brigades = Formations.Template(type, g.Date.Y) };
        }

        /// <summary>Copy the map geometry (not saved) onto the provinces. Call after loading a save too.</summary>
        public static void AttachGeometry(GameState g, MapData map)
        {
            var defs = ProvinceData.All;
            for (int i = 1; i < g.Provinces.Length && i < map.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                var gp = map.Provinces[i];
                var d = defs[i - 1];
                p.Lat = d.Lat;
                p.Lon = d.Lon;
                p.X = gp.SeedX; p.Y = gp.SeedY;
                p.Px = gp.PoleX; p.Py = gp.PoleY;
                p.Area = gp.Area;
                p.Coastal = gp.Coastal;
                p.WaterBodies = gp.WaterBodies;
                p.Neighbors = gp.Neighbors;
                p.Straits = gp.Straits;
                p.MeanHeight = gp.MeanHeight;
            }
            SeaLanes.Attach(g);
        }
    }
}
