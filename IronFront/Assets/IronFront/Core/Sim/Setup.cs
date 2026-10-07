using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Map;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Builds the scenario from the static data and the generated map: the world of January 1900, played forward through
    /// the historical events to the opening of the campaign on 13 February 1912, the day after the Qing abdication.
    /// </summary>
    public static class Setup
    {
        /// <summary>The campaign opens the day after the Edict of Abdication: Yuan Shikai's Republic in Peking, the
        /// revolutionaries' provinces in the south.</summary>
        public static readonly GameDate StartDate = new GameDate(1912, 2, 13);

        static readonly Dictionary<string, int> Forts = new Dictionary<string, int>
        {
            ["Port Arthur"] = 3, ["Tientsin"] = 2, ["Peking"] = 2, ["Shanhaikwan"] = 1, ["Tsingtao"] = 2, ["Weihaiwei"] = 1, ["Hong Kong"] = 2,
            ["Vladivostok"] = 2, ["Nanking"] = 1, ["Wuchang"] = 1, ["Canton"] = 1, ["Changchow"] = 1, ["Shanghai"] = 1, ["Amoy"] = 1, ["Foochow"] = 1,
            ["Singapore"] = 2, ["Manila"] = 1, ["Seoul"] = 1, ["Tokyo"] = 1, ["Hiroshima"] = 1, ["Nagasaki"] = 1, ["Peshawar"] = 1,
        };

        static readonly (string a, string b, double v)[] StartRelations =
        {
            ("CHI", "JAP", -50), ("CHI", "RUS", -30), ("CHI", "GBR", -20), ("CHI", "FRA", -30), ("CHI", "GER", -40), ("CHI", "USA", -5),
            ("CHI", "KOR", 20), ("CHI", "POR", -10), ("RUS", "JAP", -40), ("GBR", "JAP", 25), ("GBR", "RUS", -30), ("GBR", "FRA", -15),
            ("GBR", "GER", 0), ("GBR", "USA", 30), ("USA", "JAP", 10), ("FRA", "RUS", 60), ("GER", "RUS", 10), ("FRA", "GER", -60),
            ("KOR", "JAP", -30), ("KOR", "RUS", 10), ("USA", "PHI", -80), ("SIA", "FRA", -20), ("SIA", "GBR", 10), ("AFG", "GBR", -20),
            ("AFG", "RUS", -20), ("NEP", "GBR", 30), ("BHU", "GBR", 10), ("GBR", "HOL", 20), ("GBR", "POR", 50), ("JAP", "FRA", -5),
        };

        /// <summary>Relations in February 1912, where the years since 1900 changed them.</summary>
        static readonly (string a, string b, double v)[] Relations1912 =
        {
            // Sun Yat-sen has resigned in Yuan's favour: an uneasy union of north and south
            ("CHI", "KMT", 0), ("CHI", "JAP", -30), ("CHI", "RUS", -40), ("CHI", "GBR", -15), ("CHI", "MON", -60), ("CHI", "USA", 15),
            // Russia and Japan have divided Manchuria into spheres (the agreements of 1907 and 1910)
            ("JAP", "RUS", 15), ("JAP", "GBR", 50), ("GBR", "RUS", 20), ("GBR", "FRA", 40), ("KMT", "JAP", 15), ("MON", "RUS", 50),
        };

        static string GovFamily(Gov g) => g == Gov.AbsoluteMonarchy || g == Gov.ConstitutionalMonarchy ? "monarchy" : g.ToString();

        static readonly Dictionary<string, (string consc, string econ, string trade, string society)> LawDefaults = new Dictionary<string, (string, string, string, string)>
        {
            ["GBR"] = ("volunteer", "laissez_faire", "free_trade", "liberal"),
            ["USA"] = ("volunteer", "laissez_faire", "protectionism", "liberal"),
            ["FRA"] = ("extensive", null, "protectionism", "liberal"),
            ["GER"] = ("extensive", null, "protectionism", null),
            ["RUS"] = ("extensive", null, "protectionism", "repression"),
            ["JAP"] = ("extensive", null, "protectionism", "propaganda"),
            ["HOL"] = ("volunteer", null, "free_trade", "liberal"),
            // the treaty ports' tariff was fixed at 5% by the unequal treaties
            ["CHI"] = (null, null, "free_trade", "repression"),
        };

        /// <summary>
        /// Forces in Asia in January 1900, in divisions of ~12,000–15,000 men: the Qing's Wuwei Corps, Beiyang and provincial
        /// armies; Japan's thirteen divisions; Russia's Siberian and Turkestan rifle brigades; the British Indian Army; the
        /// colonial garrisons (the US Army is fighting in the Philippines).
        /// </summary>
        static readonly Dictionary<string, int> Armies1900 = new Dictionary<string, int>
        {
            ["CHI"] = 20, ["JAP"] = 13, ["RUS"] = 10, ["GBR"] = 15, ["FRA"] = 3, ["GER"] = 1, ["USA"] = 5, ["HOL"] = 3,
            // and the standing armies of the parties and cliques to come (warlord China kept well over a million men under arms)
            ["KMT"] = 12, ["CCP"] = 4, ["FNG"] = 12, ["ZHI"] = 12, ["ANH"] = 5, ["SHX"] = 6, ["GXI"] = 5, ["YUN"] = 4, ["SZC"] = 10,
            ["GMJ"] = 8, ["MAC"] = 3, ["XNJ"] = 2, ["MAN"] = 6, ["MNG"] = 2, ["RNG"] = 4, ["ETR"] = 2, ["TIB"] = 2, ["MON"] = 3,
        };

        public static int ArmySize(string tag) =>
            Armies1900.TryGetValue(tag, out int v) ? v : NationData.ByTag.TryGetValue(tag, out var d) ? d.Army : 2;

        /// <summary>
        /// Forces in Asia in February 1912: Yuan Shikai's Beiyang divisions and the northern New Army; the southern
        /// revolutionary armies (New Army divisions gone over, student and secret-society levies); Japan's nineteen
        /// divisions; Russia's Siberian and Turkestan corps; the Indian Army; the colonial garrisons; the Bogd Khan's horsemen.
        /// </summary>
        static readonly Dictionary<string, int> Armies1912 = new Dictionary<string, int>
        {
            // (the south's levies were being paid off for want of money: Huang Xing disbanded most of the Nanking army that spring)
            ["CHI"] = 24, ["KMT"] = 12, ["JAP"] = 19, ["RUS"] = 10, ["GBR"] = 15, ["FRA"] = 3, ["GER"] = 1, ["USA"] = 3, ["HOL"] = 3,
            ["MON"] = 2, ["SIA"] = 2,
        };

        static readonly Dictionary<string, (string prov, UnitType type, int n)[]> Garrisons1912 = new Dictionary<string, (string, UnitType, int)[]>
        {
            ["CHI"] = new[]
            {
                ("Peking", UnitType.Inf, 3), ("Peking", UnitType.Cav, 1), ("Tientsin", UnitType.Inf, 2), ("Paoting", UnitType.Inf, 2), ("Shanhaikwan", UnitType.Inf, 1),
                ("Tsinan", UnitType.Inf, 1), ("Kaifeng", UnitType.Inf, 1), ("Hsuchow", UnitType.Inf, 1), ("Mukden", UnitType.Inf, 2), ("Kirin", UnitType.Inf, 1),
                ("Tsitsihar", UnitType.Cav, 1), ("Lanchow", UnitType.Cav, 1), ("Lhasa", UnitType.Inf, 1), ("Paoting", UnitType.Art, 1),
            },
            ["KMT"] = new[]
            {
                ("Nanking", UnitType.Inf, 2), ("Wuchang", UnitType.Inf, 2), ("Shanghai", UnitType.Inf, 1), ("Canton", UnitType.Inf, 2), ("Changsha", UnitType.Inf, 1),
                ("Hangchow", UnitType.Inf, 1), ("Nanchang", UnitType.Inf, 1), ("Kunming", UnitType.Inf, 1), ("Chengtu", UnitType.Inf, 1),
            },
            ["JAP"] = new[]
            {
                ("Tokyo", UnitType.Inf, 3), ("Osaka", UnitType.Inf, 2), ("Hiroshima", UnitType.Inf, 2), ("Fukuoka", UnitType.Inf, 1), ("Sendai", UnitType.Inf, 1),
                ("Nagoya", UnitType.Inf, 1), ("Nagoya", UnitType.Art, 1), ("Asahikawa", UnitType.Inf, 1), ("Seoul", UnitType.Inf, 2), ("Port Arthur", UnitType.Inf, 1),
                ("Taihoku", UnitType.Inf, 1),
            },
            ["RUS"] = new[] { ("Vladivostok", UnitType.Inf, 2), ("Khabarovsk", UnitType.Inf, 1), ("Blagoveshchensk", UnitType.Inf, 1), ("Chita", UnitType.Inf, 1), ("Irkutsk", UnitType.Inf, 1), ("Tashkent", UnitType.Inf, 2), ("Vernyi", UnitType.Cav, 1) },
            // (the British, French, German, Dutch, Siamese and Portuguese garrisons stand where they stood in 1900)
            ["USA"] = new[] { ("Manila", UnitType.Inf, 2), ("Iloilo", UnitType.Inf, 1) },
            ["MON"] = new[] { ("Urga", UnitType.Cav, 1) },
        };

        /// <summary>Warships in Asian waters in 1912 (battleships, cruisers): Japan's victorious fleet, Russia's remnant,
        /// the European squadrons on the China station; the old Qing navy split between Peking and the revolution.</summary>
        static readonly Dictionary<string, (int bb, int cr)> Navies1912 = new Dictionary<string, (int, int)>
        {
            ["CHI"] = (0, 2), ["KMT"] = (0, 2), ["JAP"] = (10, 18), ["RUS"] = (0, 3), ["GBR"] = (1, 8), ["FRA"] = (0, 3), ["GER"] = (0, 4),
            ["USA"] = (1, 5), ["HOL"] = (0, 3),
        };

        // Garrisons placed before the automatic distribution (province, type, divisions).
        static readonly Dictionary<string, (string prov, UnitType type, int n)[]> Garrisons = new Dictionary<string, (string, UnitType, int)[]>
        {
            ["CHI"] = new[]
            {
                ("Peking", UnitType.Inf, 3), ("Peking", UnitType.Cav, 1), ("Tientsin", UnitType.Inf, 2), ("Paoting", UnitType.Inf, 1), ("Shanhaikwan", UnitType.Inf, 1),
                ("Tsinan", UnitType.Inf, 2), ("Nanking", UnitType.Inf, 1), ("Wuchang", UnitType.Inf, 1), ("Canton", UnitType.Inf, 1), ("Mukden", UnitType.Inf, 1),
                ("Kirin", UnitType.Inf, 1), ("Tsitsihar", UnitType.Cav, 1), ("Taiyuan", UnitType.Inf, 1), ("Sian", UnitType.Inf, 1), ("Lanchow", UnitType.Cav, 1),
            },
            ["JAP"] = new[] { ("Tokyo", UnitType.Inf, 3), ("Osaka", UnitType.Inf, 2), ("Hiroshima", UnitType.Inf, 2), ("Fukuoka", UnitType.Inf, 1), ("Sendai", UnitType.Inf, 1), ("Nagoya", UnitType.Inf, 1), ("Asahikawa", UnitType.Inf, 1), ("Taihoku", UnitType.Inf, 1), ("Nagoya", UnitType.Art, 1) },
            ["RUS"] = new[] { ("Port Arthur", UnitType.Inf, 2), ("Vladivostok", UnitType.Inf, 2), ("Khabarovsk", UnitType.Inf, 1), ("Chita", UnitType.Inf, 1), ("Irkutsk", UnitType.Inf, 1), ("Tashkent", UnitType.Inf, 2), ("Vernyi", UnitType.Cav, 1) },
            ["GBR"] = new[]
            {
                ("Hong Kong", UnitType.Inf, 1), ("Weihaiwei", UnitType.Inf, 1), ("Calcutta", UnitType.Inf, 1), ("Peshawar", UnitType.Inf, 2), ("Rawalpindi", UnitType.Inf, 1),
                ("Lahore", UnitType.Inf, 1), ("Delhi", UnitType.Inf, 1), ("Lucknow", UnitType.Inf, 1), ("Bombay", UnitType.Inf, 1), ("Madras", UnitType.Inf, 1),
                ("Rangoon", UnitType.Inf, 1), ("Mandalay", UnitType.Inf, 1), ("Singapore", UnitType.Inf, 1), ("Shillong", UnitType.Inf, 1),
            },
            ["FRA"] = new[] { ("Hanoi", UnitType.Inf, 1), ("Saigon", UnitType.Inf, 1), ("Lang Son", UnitType.Inf, 1) },
            ["GER"] = new[] { ("Tsingtao", UnitType.Inf, 1) },
            ["USA"] = new[] { ("Manila", UnitType.Inf, 2), ("Batangas", UnitType.Inf, 1), ("Vigan", UnitType.Inf, 1), ("Iloilo", UnitType.Inf, 1) },
            ["HOL"] = new[] { ("Batavia", UnitType.Inf, 1), ("Kutaraja", UnitType.Inf, 1), ("Surabaya", UnitType.Inf, 1) },
            ["PHI"] = new[] { ("Tarlac", UnitType.Inf, 1), ("Palanan", UnitType.Inf, 1) },
            ["KOR"] = new[] { ("Seoul", UnitType.Inf, 2) },
            ["SIA"] = new[] { ("Bangkok", UnitType.Inf, 2) },
            ["POR"] = new[] { ("Macau", UnitType.Inf, 1) },
        };

        /// <summary>
        /// Who rises where when the empire breaks apart: the warlord clique (or party, or breakaway state) whose home each
        /// Qing province is. Provinces get the clique as a core, so releases and peace terms follow the cliques' bases.
        /// </summary>
        static readonly Dictionary<string, string> CliqueOf = new Dictionary<string, string>
        {
            ["Fengtian"] = "FNG", ["Jilin"] = "FNG", ["Heilongjiang"] = "FNG", ["Shanxi"] = "SHX", ["Guangxi"] = "GXI", ["Yunnan"] = "YUN",
            ["Guizhou"] = "YUN", ["Sichuan"] = "SZC", ["Gansu"] = "MAC", ["Qinghai"] = "MAC", ["Xinjiang"] = "XNJ", ["Zhili"] = "ZHI",
            ["Henan"] = "ZHI", ["Hubei"] = "ZHI", ["Hunan"] = "ZHI", ["Jiangsu"] = "ZHI", ["Jiangxi"] = "ZHI", ["Anhui"] = "ANH",
            ["Shandong"] = "ANH", ["Zhejiang"] = "ANH", ["Fujian"] = "ANH", ["Shaanxi"] = "ANH", ["Inner Mongolia"] = "GMJ",
        };

        /// <summary>The Qing provinces and frontier regions every Chinese government claims as China.</summary>
        public static readonly HashSet<string> ChinaRegions = new HashSet<string>
        {
            "Zhili", "Shandong", "Shanxi", "Henan", "Jiangsu", "Anhui", "Jiangxi", "Zhejiang", "Fujian", "Hubei", "Hunan", "Shaanxi", "Gansu",
            "Sichuan", "Guangdong", "Guangxi", "Yunnan", "Guizhou", "Fengtian", "Jilin", "Heilongjiang", "Inner Mongolia", "Outer Mongolia",
            "Xinjiang", "Qinghai", "Tibet", "Taiwan",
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

        public static GameState NewGame(MapData map, string player, int seed = 1912, bool historicalAI = true)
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
            // the parties and cliques of the republic to come: the Nationalists take every Chinese province as their own,
            // the Communists claim them all, and each clique's home province is its core
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                var p = g.Provinces[i + 1];
                if (!ChinaRegions.Contains(d.Region)) continue;
                bool frontier = d.Region == "Outer Mongolia" || d.Region == "Tibet" || d.Region == "Taiwan";
                if (frontier) { if (!p.Claims.Contains("KMT")) p.Claims.Add("KMT"); }
                else if (!p.Cores.Contains("KMT")) p.Cores.Add("KMT");
                if (!p.Claims.Contains("CCP")) p.Claims.Add("CCP");
                if (CliqueOf.TryGetValue(d.Region, out var clique) && d.Owner == "CHI" && !p.Cores.Contains(clique)) p.Cores.Add(clique);
            }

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
            AddFaction(g, "dual_alliance", "Franco-Russian Alliance", "FRA", "#3558b0", "FRA", "RUS");

            // the powers whose homelands lie off the map change government only by the events of their own history
            foreach (var t in new[] { "GBR", "FRA", "USA", "HOL", "POR", "GER", "RUS" }) g.Nations[t].Flags["revolution_cooldown"] = 1000;

            // the Philippine–American War was under way in 1900 (since February 1899)
            var phw = new War { Id = g.NextWarId++, Name = "Philippine–American War", Started = g.Now - 11 };
            phw.Attackers.Add("USA");
            phw.Defenders.Add("PHI");
            g.Wars.Add(phw);
            g.Flags["philippine_war"] = 1;
            foreach (var pp in g.Provinces)
                if (pp != null && pp.Owner == "PHI" && !pp.Claims.Contains("USA")) pp.Claims.Add("USA");

            // the cabinets and the network of 1900, then the twelve years to the abdication as they happened
            Leaders.Init(g);
            Roads.BuildInitialNetwork(g);
            Naval.InitPorts(g);
            EventsHistorical.ReplayTo(g, StartDate);
            Roads.LayLinesUpTo(g, StartDate);
            foreach (var (a, b, v) in Relations1912) if (g.Nations.ContainsKey(a) && g.Nations.ContainsKey(b)) Relations.Set(g, a, b, v);
            // the morning after the abdication: an exhausted but relieved country, a republic nobody yet quite believes in
            var rep = g.Nations["CHI"];
            rep.Stability = Math.Max(rep.Stability, 32);
            rep.WarSupport = Math.Max(rep.WarSupport, 25);

            // the armies and fleets of February 1912
            var byName = new Dictionary<string, int>();
            foreach (var p in g.Provinces) if (p.Id > 0) byName[p.Name] = p.Id;
            foreach (var n in g.Nations.Values)
            {
                if (!n.Alive) continue;
                if (Navies1912.TryGetValue(n.Tag, out var navy)) { n.Navy[(int)ShipType.BB] = navy.bb; n.Navy[(int)ShipType.CR] = navy.cr; }
                NationData.ByTag.TryGetValue(n.Tag, out var def);
                int total = Armies1912.TryGetValue(n.Tag, out int size) ? size : def?.Army ?? 1;
                if (Garrisons1912.TryGetValue(n.Tag, out var gar) || Garrisons.TryGetValue(n.Tag, out gar))
                    foreach (var (pname, type, count) in gar)
                    {
                        if (!byName.TryGetValue(pname, out int pid) || g.Provinces[pid].Owner != n.Tag) continue;
                        for (int k = 0; k < count; k++) Place(g, n.Tag, pid, type);
                        total -= count;
                    }
                var home = g.Provinces.Where(p => p.Id > 0 && p.Owner == n.Tag && p.Cores.Contains(n.Tag)).OrderByDescending(p => p.Vp + p.Dev).ToList();
                if (home.Count == 0) continue;
                int spread = Math.Min(home.Count, Math.Max(4, (int)Math.Ceiling(total * 0.5)));
                for (int k = 0; k < Math.Max(0, total); k++)
                {
                    var p = k == 0 && n.Capital > 0 ? g.Provinces[n.Capital] : home[k % spread];
                    var type = k % 5 == 4 ? UnitType.Art : k % 7 == 5 && (def?.Tech ?? 1) <= 2 ? UnitType.Cav : UnitType.Inf;
                    Place(g, n.Tag, p.Id, type);
                }
            }

            // the governments of 1912 take office before the economy is calibrated (their ministers' traits count)
            Leaders.Init(g);
            // harbours, fleets, the chain of command
            Naval.InitNavies(g);
            foreach (var n in g.Nations.Values)
                if (n.Alive) Formations.Organise(g, n.Tag, n.Major && Q.DivisionCount(g, n.Tag) >= 12);
            Leaders.InitGenerals(g);
            Weather.Update(g);
            Cache.TouchMods(g);
            Cache.TouchUnits(g);
            Economy.Calibrate(g);
            Economy.InitEconomy(g);
            // Peking lives on foreign loans (the bankers' advances and the Crisp loan of 1912) and, while Yuan lives, on
            // the provinces' remittances and the salt gabelle reorganised under foreign inspectors
            var chi = g.Nations["CHI"];
            ModsCalc.AddModifier(g, "CHI", "yuan_government", "Yuan Shikai's Government", 52, new Mods { Tax = 0.45 });
            double loan = 30e6 * Economy.Cpi(g);
            chi.Treasury += loan;
            chi.Debt += loan;
            Military.ResetDays(g);
            g.MonthsPerTurn = Turns.MonthsPerTurnFor(g);
            Military.ResetDays(g);
            GameLog.Add(g, "13 February 1912: the Qing has abdicated. Yuan Shikai is to be President of the Republic in Peking; the revolutionary provinces of the south keep their own governments and armies.", LogKind.Event, g.Nations["CHI"].Capital, "CHI");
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
