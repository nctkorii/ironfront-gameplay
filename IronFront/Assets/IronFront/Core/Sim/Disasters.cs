using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Earthquakes, floods, hurricanes, droughts, epidemics and eruptions. A disaster kills people outright,
    /// wrecks property (provincial output falls through devastation, railways are cut) and leaves many more
    /// at risk of hunger and disease. The government chooses how much relief to pay for: relief prevents
    /// most of the secondary deaths and speeds reconstruction; neglect costs lives and stability.
    /// </summary>
    public static class Disasters
    {
        public const string EventId = "disaster";

        public static readonly string[] KindNames = { "Earthquake", "Flood", "Hurricane", "Drought", "Famine", "Fire", "Epidemic", "Volcanic Eruption", "Explosion", "Pandemic" };

        // ------------------------------------------------------------------ hazard geography

        struct Box { public double Lat0, Lat1, Lon0, Lon1, W; public Box(double a, double b, double c, double d, double w = 1) { Lat0 = a; Lat1 = b; Lon0 = c; Lon1 = d; W = w; } }

        static readonly Box[] Quake =
        {
            new Box(30, 46, 128, 146, 3),     // Japan
            new Box(36, 42.5, 12, 17, 1.5),   // southern Italy & Sicily
            new Box(34, 42, 19, 30, 1.2),     // Greece & the Aegean
            new Box(36, 42, 30, 45, 1.5),     // Anatolia
            new Box(25, 42, 44, 62, 1.2),     // Persia & the Caucasus
            new Box(25, 37, 62, 98, 1.3),     // Himalaya, Afghanistan, Baluchistan
            new Box(22, 42, 95, 110, 1.3),    // western China
            new Box(-46, 0, -82, -68, 2),     // Chile, Peru, Ecuador
            new Box(8, 22, -106, -83, 1.5),   // Mexico & Central America
            new Box(32, 42, -125, -115, 1.2), // California
            new Box(-11, 20, 95, 130, 1.5),   // Philippines & the Indies
            new Box(17, 20.5, -78, -68, 1),   // Jamaica & Hispaniola
            new Box(-47, -34, 166, 179, 1),   // New Zealand
            new Box(40, 47, 19, 30, 0.4),     // Balkans & Carpathians
        };
        static readonly Box[] Storm =
        {
            new Box(10, 35, -100, -60, 1.5),  // Caribbean & Gulf of Mexico
            new Box(10, 36, 105, 145, 2),     // western Pacific typhoons
            new Box(15, 24, 80, 95, 1.5),     // Bay of Bengal cyclones
            new Box(-25, -10, 40, 60, 0.6),   // Madagascar & Mauritius
            new Box(-25, -12, 110, 155, 0.5), // northern Australia
        };
        static readonly Box[] FloodZone =
        {
            new Box(22, 40, 105, 122, 3),     // Yangtze & Yellow River
            new Box(20, 30, 75, 93, 2),       // Ganges & Brahmaputra
            new Box(29, 42, -95, -84, 1.2),   // Mississippi
            new Box(10, 22, 95, 110, 1),      // Irrawaddy & Mekong
            new Box(43, 50, 8, 30, 0.5),      // Danube & Po
            new Box(22, 32, 29, 33, 0.8),     // the Nile
        };
        static readonly Box[] DroughtZone =
        {
            new Box(8, 30, 68, 90, 2.5),      // monsoon India
            new Box(32, 42, 100, 120, 2.5),   // northern China
            new Box(44, 56, 30, 58, 1.5),     // Volga & the Ukraine
            new Box(10, 18, -15, 40, 1.5),    // the Sahel & Ethiopia
            new Box(30, 45, -105, -95, 0.8),  // the Great Plains
            new Box(-10, -3, -42, -35, 1),    // north-east Brazil
            new Box(-38, -20, 115, 152, 0.6), // Australia
            new Box(25, 40, 44, 62, 0.8),     // Persia
        };
        static readonly Box[] Volcano =
        {
            new Box(-11, 8, 95, 130, 2),      // the Indies
            new Box(37, 41.5, 13.5, 16, 1.5), // Vesuvius & Etna
            new Box(30, 44, 129, 146, 1),     // Japan
            new Box(8, 20, -100, -83, 1),     // Central America
            new Box(12, 19, -63, -60, 1),     // Martinique, St Vincent, Montserrat
            new Box(5, 20, 118, 127, 1),      // Philippines
            new Box(-46, 0, -80, -68, 0.8),   // the Andes
        };

        static double Zone(Box[] zones, double lat, double lon)
        {
            double w = 0;
            foreach (var z in zones) if (lat >= z.Lat0 && lat <= z.Lat1 && lon >= z.Lon0 && lon <= z.Lon1) w = Math.Max(w, z.W);
            return w;
        }

        static double Hazard(DisasterKind k, Province p, int month)
        {
            if (p.Pop < 20_000) return 0;
            double pop = Math.Sqrt(p.Pop / 1e6);
            bool northern = p.Lat >= 0;
            switch (k)
            {
                case DisasterKind.Earthquake: return Zone(Quake, p.Lat, p.Lon) * pop * (p.Terrain == 'M' || p.Terrain == 'H' ? 1.3 : 1);
                case DisasterKind.Hurricane:
                    if (!p.Coastal) return 0;
                    bool season = northern ? month >= 6 && month <= 11 : month <= 4 || month == 12;
                    return season ? Zone(Storm, p.Lat, p.Lon) * pop : 0;
                case DisasterKind.Flood:
                {
                    double z = Zone(FloodZone, p.Lat, p.Lon);
                    if (z == 0) z = p.Terrain == 'P' || p.Terrain == 'S' ? 0.15 : 0;
                    bool wet = northern ? month >= 5 && month <= 9 : month <= 3 || month >= 11;
                    return z * pop * (wet ? 1.6 : 0.4) * (p.Terrain == 'S' || p.Terrain == 'P' ? 1.2 : 0.6);
                }
                case DisasterKind.Drought:
                {
                    bool summer = northern ? month >= 6 && month <= 9 : month <= 3 || month == 12;
                    return summer ? Zone(DroughtZone, p.Lat, p.Lon) * pop * (p.Dev <= 4 ? 1.5 : 0.6) : 0;
                }
                case DisasterKind.Epidemic: return p.Dev <= 4 ? pop * (Math.Abs(p.Lat) < 35 ? 0.6 : 0.3) * (5 - p.Dev) * 0.3 : 0;
                case DisasterKind.Fire: return p.Pop > 1_000_000 && p.Dev >= 4 ? pop * 0.3 : 0;
                case DisasterKind.Eruption: return Zone(Volcano, p.Lat, p.Lon) * pop;
            }
            return 0;
        }

        // Monthly probability that the world sees a notable disaster of each kind.
        static readonly (DisasterKind kind, double rate)[] Rates =
        {
            (DisasterKind.Earthquake, 0.07), (DisasterKind.Flood, 0.07), (DisasterKind.Hurricane, 0.08),
            (DisasterKind.Drought, 0.035), (DisasterKind.Epidemic, 0.03), (DisasterKind.Fire, 0.015), (DisasterKind.Eruption, 0.006),
        };

        /// <summary>Roll for random disasters this month.</summary>
        public static void Monthly(GameState g)
        {
            foreach (var (kind, rate) in Rates)
            {
                if (Rand.Next(g) > rate) continue;
                double total = 0;
                var w = new double[g.Provinces.Length];
                for (int i = 1; i < g.Provinces.Length; i++)
                {
                    var p = g.Provinces[i];
                    if (p == null || !g.Nations.TryGetValue(p.Owner ?? "", out var o) || !o.Alive) continue;
                    w[i] = Hazard(kind, p, g.Date.M);
                    total += w[i];
                }
                if (total <= 0) continue;
                double r = Rand.Next(g) * total;
                int pick = 1;
                for (; pick < w.Length - 1; pick++) { r -= w[pick]; if (r <= 0 && w[pick] > 0) break; }
                if (w[pick] <= 0) continue;
                var d = Random(g, kind, g.Provinces[pick]);
                if (d != null) Strike(g, d);
            }
        }

        static double U(GameState g, double a, double b) => a + (b - a) * Rand.Next(g);

        /// <summary>Strike a province with a disaster of this kind now (the developers' preview of the map effects).</summary>
        public static void Trigger(GameState g, DisasterKind kind, int prov)
        {
            var p = g.Provinces[prov];
            if (p?.Owner == null) return;
            Strike(g, Random(g, kind, p));
        }

        static Disaster Random(GameState g, DisasterKind kind, Province p)
        {
            double pop = p.Pop, dev = p.Dev;
            double poor = Math.Max(0.1, 1.3 - dev / 10); // poorer places suffer more deaths
            bool severe = Rand.Next(g) < 0.08;
            var d = new Disaster { Kind = kind, Tag = p.Owner };
            d.Provs.Add(p.Id);
            switch (kind)
            {
                case DisasterKind.Earthquake:
                    d.Devastation = U(g, 0.06, 0.25) * (severe ? 1.8 : 1);
                    d.Deaths = pop * U(g, 0.0003, 0.004) * poor * (severe ? 8 : 1);
                    d.AtRisk = d.Deaths * 0.4;
                    d.Homeless = pop * d.Devastation * 0.8;
                    d.Name = $"The {p.Name} Earthquake";
                    d.Desc = $"The ground has heaved beneath {p.Name}. Whole streets have collapsed and fires are burning out of control among the ruins.";
                    break;
                case DisasterKind.Flood:
                    d.Devastation = U(g, 0.05, 0.2) * (severe ? 1.6 : 1);
                    d.Deaths = pop * U(g, 0.0001, 0.0015) * poor * (severe ? 5 : 1);
                    d.AtRisk = pop * U(g, 0.001, 0.012) * poor * (severe ? 4 : 1);
                    d.Homeless = pop * d.Devastation * 1.5;
                    d.Name = $"The {p.Name} Floods";
                    d.Desc = $"Weeks of rain have burst the dykes around {p.Name}. The harvest is under water, villages have been swept away, and cholera follows the flood.";
                    AddNeighbours(g, d, p, 1);
                    break;
                case DisasterKind.Hurricane:
                    bool pacific = p.Lon > 60;
                    d.Devastation = U(g, 0.05, 0.18) * (severe ? 1.6 : 1);
                    d.Deaths = pop * U(g, 0.0001, 0.0015) * poor * (severe ? 6 : 1);
                    d.AtRisk = d.Deaths * 0.5;
                    d.Homeless = pop * d.Devastation * 0.7;
                    d.Name = $"The {p.Name} {(pacific ? (p.Lon < 100 ? "Cyclone" : "Typhoon") : "Hurricane")}";
                    d.Desc = $"A great storm has come ashore at {p.Name}. The sea surge drowned the low-lying quarters and the wind has flattened everything else.";
                    break;
                case DisasterKind.Drought:
                    d.Kind = dev <= 4 ? DisasterKind.Famine : DisasterKind.Drought;
                    d.Devastation = U(g, 0.04, 0.12);
                    d.Deaths = pop * 0.0002 * poor;
                    d.AtRisk = pop * U(g, 0.004, 0.03) * Math.Max(0.05, 1 - dev / 9) * (severe ? 3 : 1);
                    d.Name = d.Kind == DisasterKind.Famine ? $"Famine in {p.Name}" : $"Drought in {p.Name}";
                    d.Desc = $"The rains have failed around {p.Name}. The crops have withered in the fields; grain prices have tripled and the villagers are eating their seed corn.";
                    AddNeighbours(g, d, p, 2);
                    break;
                case DisasterKind.Epidemic:
                    string disease = p.Lon > 60 && p.Lon < 125 && Rand.Next(g) < 0.5 ? "Plague" : Rand.Next(g) < 0.6 ? "Cholera" : "Typhus";
                    d.Devastation = 0.02;
                    d.Deaths = pop * 0.0005 * poor;
                    d.AtRisk = pop * U(g, 0.002, 0.01) * poor;
                    d.Name = $"{disease} in {p.Name}";
                    d.Desc = $"{disease} has broken out in the crowded quarters of {p.Name}. The hospitals are full and the sick are dying in the streets.";
                    break;
                case DisasterKind.Fire:
                    d.Devastation = U(g, 0.04, 0.15);
                    d.Deaths = U(g, 100, 2500);
                    d.AtRisk = d.Deaths * 0.3;
                    d.Homeless = pop * d.Devastation * 0.6;
                    d.Name = $"The Great Fire of {p.Name}";
                    d.Desc = $"Fire has swept through {p.Name} for three days. Warehouses, docks and thousands of homes are ashes.";
                    break;
                case DisasterKind.Eruption:
                    d.Devastation = U(g, 0.08, 0.35);
                    d.Deaths = pop * U(g, 0.0005, 0.01) * poor * (severe ? 4 : 1);
                    d.AtRisk = d.Deaths * 0.3;
                    d.Homeless = pop * d.Devastation * 0.5;
                    d.Name = $"Eruption near {p.Name}";
                    d.Desc = $"The volcano above {p.Name} has exploded. Ash has buried the fields and a burning cloud swept down upon the towns below.";
                    break;
            }
            d.Deaths = Math.Round(Math.Min(d.Deaths, pop * 0.2));
            d.AtRisk = Math.Round(Math.Min(d.AtRisk, pop * 0.25));
            d.Homeless = Math.Round(d.Homeless);
            return d.Deaths < 50 && d.AtRisk < 500 && d.Devastation < 0.05 ? null : d;
        }

        static void AddNeighbours(GameState g, Disaster d, Province p, int n)
        {
            foreach (int nb in p.Neighbors.Where(x => g.Provinces[x].Owner == p.Owner).OrderByDescending(x => g.Provinces[x].Pop).Take(n))
                d.Provs.Add(nb);
        }

        // ------------------------------------------------------------------ strike & response

        /// <summary>Estimated property damage in current dollars: output lost × capital-output ratio.</summary>
        static double EstimateDamage(GameState g, Disaster d)
        {
            var mods = ModsCalc.Get(g, d.Tag);
            double gdp = d.Provs.Sum(id => Economy.ProvinceGdpReal(g, g.Provinces[id], mods));
            return gdp * d.Devastation * 2.8 * Economy.Cpi(g);
        }

        /// <summary>The disaster happens: immediate deaths and destruction, then the government must respond.</summary>
        public static void Strike(GameState g, Disaster d)
        {
            d.Day = g.Day;
            if (!g.Nations.TryGetValue(d.Tag, out var n) || !n.Alive) return;
            d.Id = g.NextDisasterId++;
            d.Month = g.Now;
            d.Damage = d.Damage > 0 ? d.Damage : EstimateDamage(g, d);
            double popAll = d.Provs.Sum(id => g.Provinces[id].Pop);
            foreach (int id in d.Provs)
            {
                var p = g.Provinces[id];
                double share = popAll > 0 ? p.Pop / popAll : 1.0 / d.Provs.Count;
                p.Pop = Math.Max(1000, p.Pop - d.Deaths * share);
                double dv = id == d.Provs[0] ? d.Devastation : d.Devastation * 0.6;
                p.Devastation = Math.Min(0.8, p.Devastation + dv);
                if (d.Kind != DisasterKind.Drought && d.Kind != DisasterKind.Famine && d.Kind != DisasterKind.Epidemic && d.Kind != DisasterKind.Pandemic)
                    Roads.Damage(g, id, Math.Min(0.8, dv * 1.5));
            }
            n.Manpower = Math.Max(0, n.Manpower - d.Deaths * 0.12);
            g.Flags["mapDirty"] = 1;
            g.Disasters.Add(d);

            GameLog.Add(g, $"{d.Name}: {Fmt.People(d.Deaths)} dead, {Fmt.Money(d.Damage)} in damage.", LogKind.Event, d.Provs[0], d.Tag);

            if (d.Tag == g.Player)
            {
                var pend = new Pending { Id = g.NextPendingId++, Kind = PendingKind.Event, EventId = EventId, Ref = d.Id, Title = d.Name, Pic = "disaster", Subject = d.Tag, Desc = Describe(g, d) };
                foreach (var o in Options(g, d)) pend.Options.Add(new PendingOption { Label = o.label, Tooltip = o.tip });
                g.Pending.Add(pend);
                return;
            }
            Resolve(g, d.Id, AiChoice(g, d));
            if (n.Major && d.Deaths + d.AtRisk > 20_000)
            {
                var opts = Options(g, d);
                int k = Math.Max(0, Math.Min(opts.Count - 1, d.Historical));
                if (opts.Count > 0) Sim.Fx.News(g, d.Name, Describe(g, d) + $"\n\n{n.Name}: {opts[k].label}.", "disaster");
            }
        }

        public static string Describe(GameState g, Disaster d)
        {
            var s = d.Desc;
            s += $"\n\nDead: {Fmt.People(d.Deaths)}";
            if (d.Homeless > 0) s += $"  ·  Homeless: {Fmt.People(d.Homeless)}";
            if (d.AtRisk > 0) s += $"  ·  At risk of hunger and disease: {Fmt.People(d.AtRisk)}";
            s += $"\nProperty destroyed: {Fmt.Money(d.Damage)}  ·  Output of the region down {Math.Round(d.Devastation * 100)}%";
            return s;
        }

        /// <summary>Relief cost per person at risk (food, shelter, medicine) in 1900 dollars.</summary>
        const double ReliefPerHead = 12;
        const double ShelterPerHead = 6;

        static double FullCost(GameState g, Disaster d) => d.Damage * 0.2 + (d.AtRisk * ReliefPerHead + d.Homeless * ShelterPerHead) * Economy.Cpi(g);
        static double EmergencyCost(GameState g, Disaster d) => d.Damage * 0.04 + (d.AtRisk * ReliefPerHead * 0.5 + d.Homeless * ShelterPerHead * 0.5) * Economy.Cpi(g);

        static string Donor(GameState g, Disaster d)
        {
            if (d.AtRisk < 5_000) return null;
            // rich great powers do not go cap in hand
            if (g.Nations.TryGetValue(d.Tag, out var victim) && victim.Major && AverageDev(g, d.Tag) >= 4.5) return null;
            return new[] { "USA", "GBR", "FRA" }.Where(t => t != d.Tag && g.Nations.TryGetValue(t, out var n) && n.Alive && !Q.AtWar(g, t, d.Tag) && Relations.Get(g, t, d.Tag) > -30)
                .OrderByDescending(t => g.Nations[t].Last.Gdp).FirstOrDefault();
        }

        static double AverageDev(GameState g, string tag)
        {
            double pop = 0, dev = 0;
            foreach (var p in g.Provinces) if (p != null && p.Owner == tag && p.Cores.Contains(tag)) { pop += p.Pop; dev += p.Pop * p.Dev; }
            return pop > 0 ? dev / pop : 0;
        }

        /// <summary>What a foreign donor actually pays: a share of the emergency cost, within its means.</summary>
        static double Aid(GameState g, Disaster d, string donor) => Math.Min(EmergencyCost(g, d) * 0.35, g.Nations[donor].Last.Revenue * 0.3);

        public static List<(string label, string tip)> Options(GameState g, Disaster d)
        {
            var list = new List<(string, string)>
            {
                ("Full relief and reconstruction", $"Costs {Fmt.Money(FullCost(g, d))}. Saves about 85% of those at risk; rebuilds half the damage at once."),
                ("Emergency relief only", $"Costs {Fmt.Money(EmergencyCost(g, d))}. Saves about half of those at risk."),
                ("Leave it to local authorities and charity", $"No cost. All {Fmt.People(d.AtRisk)} at risk are in danger; stability falls."),
            };
            var donor = Donor(g, d);
            if (donor != null) list.Add(($"Appeal to {g.Nations[donor].Name} for aid", $"{g.Nations[donor].Name} pays for relief; saves about half of those at risk. −3 stability (loss of face), better relations."));
            return list;
        }

        static int AiChoice(GameState g, Disaster d)
        {
            if (g.HistoricalAI && d.Historical >= 0) return d.Historical;
            var n = g.Nations[d.Tag];
            double full = FullCost(g, d), emergency = EmergencyCost(g, d);
            if (n.Treasury > full * 3 && n.Treasury > n.Last.Revenue) return 0;
            if (n.Treasury > emergency * 2) return 1;
            return Donor(g, d) != null && n.Gov != Gov.Communist && n.Gov != Gov.Fascist ? 3 : 2;
        }

        public static void Resolve(GameState g, int id, int option)
        {
            var d = g.Disasters.FirstOrDefault(x => x.Id == id);
            if (d == null || d.Resolved || !g.Nations.TryGetValue(d.Tag, out var n)) return;
            d.Resolved = true;
            if (d.Historical < 0) d.Historical = option;
            double saved, rebuild, stab;
            double natPop = Math.Max(1, Q.CorePop(g, d.Tag));
            double toll = (d.Deaths + d.AtRisk) / natPop;
            double shock = Math.Min(12, 1 + toll * 1500);
            switch (option)
            {
                case 0: n.Treasury -= FullCost(g, d); saved = 0.85; rebuild = 0.5; stab = shock * 0.2; break;
                case 1: n.Treasury -= EmergencyCost(g, d); saved = 0.5; rebuild = 0.1; stab = shock * 0.5; break;
                case 3:
                {
                    var donor = Donor(g, d);
                    if (donor != null)
                    {
                        double aid = Aid(g, d, donor);
                        g.Nations[donor].Treasury -= aid;
                        Relations.Add(g, donor, d.Tag, 20);
                        GameLog.Add(g, $"{g.Nations[donor].Name} sends {Fmt.Money(aid)} in relief to {n.Name}.", LogKind.Diplo, d.Provs[0], donor, d.Tag);
                    }
                    saved = 0.5; rebuild = 0.05; stab = shock * 0.45 + 3; break;
                }
                default: saved = 0; rebuild = 0; stab = shock; break;
            }
            double died = d.AtRisk * (1 - saved);
            double popAll = d.Provs.Sum(p => g.Provinces[p].Pop);
            foreach (int pid in d.Provs)
            {
                var p = g.Provinces[pid];
                p.Pop = Math.Max(1000, p.Pop - died * (popAll > 0 ? p.Pop / popAll : 1.0 / d.Provs.Count));
                p.Devastation = Math.Max(0, p.Devastation - (pid == d.Provs[0] ? d.Devastation : d.Devastation * 0.6) * rebuild);
            }
            d.Deaths += died;
            n.Manpower = Math.Max(0, n.Manpower - died * 0.12);
            Sim.Fx.Stability(g, d.Tag, -stab);
            if (option == 2 && toll > 0.005) Politics.AddPopularity(n, n.Gov == Gov.Communist ? Ideology.Nat : Ideology.Soc, Math.Min(6, toll * 400));
            if (died > 1000) GameLog.Add(g, $"{d.Name}: a further {Fmt.People(died)} died of hunger and disease.", LogKind.Event, d.Provs[0], d.Tag);
            g.Disasters.RemoveAll(x => x.Resolved && g.Now - x.Month > 24);
        }

        // ------------------------------------------------------------------ historical disasters

        sealed class Hist
        {
            public string Id, Name, Desc; public int Y, M; public DisasterKind Kind; public string[] Provs;
            public double Deaths, AtRisk, Homeless, Devastation, Damage1900; public int Choice = -1;
            public Func<GameState, bool> Trigger;
        }

        static readonly List<Hist> History = new List<Hist>
        {
            new Hist { Id = "kangra", Y = 1905, M = 4, Kind = DisasterKind.Earthquake, Provs = new[] { "Lahore" }, Name = "The Kangra Earthquake", Deaths = 20_000, AtRisk = 8_000, Homeless = 100_000, Devastation = 0.08, Choice = 1,
                Desc = "A great earthquake in the Himalayan foothills has destroyed Kangra and Dharamsala and shaken the whole of the Punjab." },
            new Hist { Id = "china_flood_1911", Y = 1911, M = 7, Kind = DisasterKind.Flood, Provs = new[] { "Wuchang", "Nanchang", "Hangchow" }, Name = "The Yangtze Floods", Deaths = 100_000, AtRisk = 400_000, Homeless = 3_000_000, Devastation = 0.15, Choice = 2,
                Desc = "The Yangtze has burst its banks. Hundreds of thousands have drowned and millions face famine. The dynasty's inability to help is fuelling revolutionary anger." },
            new Hist { Id = "haiyuan", Y = 1920, M = 12, Kind = DisasterKind.Earthquake, Provs = new[] { "Kuyuan", "Pingliang", "Ningsia" }, Name = "The Haiyuan Earthquake", Deaths = 200_000, AtRisk = 40_000, Homeless = 500_000, Devastation = 0.25, Choice = 2,
                Desc = "An earthquake in Kansu has buried whole villages of cave dwellings under landslides of loess. Survivors are freezing in the winter cold." },
            new Hist { Id = "kanto", Y = 1923, M = 9, Kind = DisasterKind.Earthquake, Provs = new[] { "Tokyo" }, Name = "The Great Kantō Earthquake", Deaths = 105_000, AtRisk = 20_000, Homeless = 1_900_000, Devastation = 0.4, Damage1900 = 1.4e9, Choice = 0,
                Desc = "At noon, as charcoal stoves were lit for lunch, a great earthquake struck the Kantō plain. Firestorms have consumed Tokyo and Yokohama. Damage is estimated at a third of the national income." },
            new Hist { Id = "china_famine_1928", Y = 1928, M = 8, Kind = DisasterKind.Famine, Provs = new[] { "Sian", "Taiyuan", "Lanchow", "Weinan" }, Name = "Famine in Northern China", Deaths = 100_000, AtRisk = 3_000_000, Devastation = 0.12, Choice = 2,
                Desc = "Three years of drought, locusts and warlord requisitions have brought famine to Shensi, Shansi and Kansu." },
            new Hist { Id = "china_flood_1931", Y = 1931, M = 7, Kind = DisasterKind.Flood, Provs = new[] { "Wuchang", "Mienyang", "Kingchow", "Kiukiang", "Anking", "Nanking", "Hwaian" }, Name = "The Central China Floods", Deaths = 150_000, AtRisk = 2_000_000, Homeless = 25_000_000, Devastation = 0.25, Choice = 3,
                Desc = "After months of torrential rain, the Yangtze, the Huai and the Yellow River are all in flood. An area the size of England is under water and twenty-five million people are homeless. Cholera and typhoid are spreading through the refugee camps." },
            new Hist { Id = "henan_famine", Y = 1942, M = 8, Kind = DisasterKind.Famine, Provs = new[] { "Loyang", "Chengchow", "Kaifeng", "Nanyang" }, Name = "Famine in Honan", Deaths = 100_000, AtRisk = 2_500_000, Devastation = 0.15, Choice = 2,
                Trigger = g => Q.IsAtWar(g, "KMT") || Q.IsAtWar(g, "CHI"),
                Desc = "Drought and locusts have destroyed the harvest in Honan, yet the army still collects its grain tax. Starving refugees flee west along the Lunghai railway." },
            new Hist { Id = "bengal_famine", Y = 1943, M = 5, Kind = DisasterKind.Famine, Provs = new[] { "Dacca", "Calcutta", "Chittagong", "Cuttack" }, Name = "The Bengal Famine", Deaths = 100_000, AtRisk = 3_000_000, Devastation = 0.12, Choice = 1,
                Trigger = g => Q.IsAtWar(g, "GBR") && g.Nations.TryGetValue("JAP", out var j) && j.Alive && g.Provinces.Any(p => p != null && p.Name == "Rangoon" && p.Controller == "JAP"),
                Desc = "The loss of Burmese rice, a cyclone, wartime hoarding and the diversion of shipping have sent grain prices soaring in Bengal. Starving villagers are pouring into Calcutta. The War Cabinet must decide whether to divert ships from the war effort to carry grain." },
            new Hist { Id = "manchurian_plague", Y = 1910, M = 11, Kind = DisasterKind.Epidemic, Provs = new[] { "Harbin", "Mukden", "Changchun" }, Name = "The Manchurian Plague", Deaths = 60_000, AtRisk = 20_000, Devastation = 0.03, Choice = 1,
                Desc = "Pneumonic plague, caught from the marmots trapped for their fur, is spreading along the railway from Manchouli to Harbin and Mukden. Dr Wu Lien-teh asks for masks, quarantine cordons — and permission to burn the frozen corpses no one can bury." },
            new Hist { Id = "pearl_river_1915", Y = 1915, M = 7, Kind = DisasterKind.Flood, Provs = new[] { "Canton", "Shiuhing", "Wuchow" }, Name = "The Pearl River Flood", Deaths = 100_000, AtRisk = 50_000, Homeless = 1_000_000, Devastation = 0.08, Choice = 1,
                Desc = "The West, North and East rivers have all burst their banks at once. Canton is under water for a week." },
            new Hist { Id = "north_china_famine", Y = 1920, M = 9, Kind = DisasterKind.Famine, Provs = new[] { "Paoting", "Chengting", "Hokien", "Tsinan", "Anyang", "Taiyuan" }, Name = "The North China Famine", Deaths = 500_000, AtRisk = 1_500_000, Devastation = 0.06, Choice = 3,
                Desc = "Three seasons without rain in Zhili, Shandong, Henan and Shanxi: twenty million are destitute. Foreign relief committees and the International Famine Relief Commission offer grain and work on the roads." },
            new Hist { Id = "swatow_typhoon", Y = 1922, M = 8, Kind = DisasterKind.Hurricane, Provs = new[] { "Swatow" }, Name = "The Swatow Typhoon", Deaths = 60_000, Homeless = 200_000, Devastation = 0.15, Choice = 1,
                Desc = "A typhoon and a storm surge ten metres high have swept the delta of the Han river at Swatow." },
            new Hist { Id = "gulang", Y = 1927, M = 5, Kind = DisasterKind.Earthquake, Provs = new[] { "Liangchow", "Lanchow" }, Name = "The Gulang Earthquake", Deaths = 40_000, Homeless = 100_000, Devastation = 0.08, Choice = 2,
                Desc = "A great earthquake has shaken the Gansu corridor, burying villages under landslides of loess." },
            new Hist { Id = "yellow_river_1933", Y = 1933, M = 8, Kind = DisasterKind.Flood, Provs = new[] { "Kaifeng", "Tsaochow", "Taming" }, Name = "The Yellow River Flood", Deaths = 18_000, Homeless = 3_000_000, Devastation = 0.08, Choice = 1,
                Desc = "The Yellow River has broken its dikes in more than fifty places in Henan, Hebei and Shandong." },
            new Hist { Id = "bihar_earthquake", Y = 1934, M = 1, Kind = DisasterKind.Earthquake, Provs = new[] { "Patna", "Biratnagar" }, Name = "The Bihar–Nepal Earthquake", Deaths = 10_000, Homeless = 300_000, Devastation = 0.06, Choice = 1,
                Desc = "A great earthquake has struck Bihar and the Kathmandu valley; the ground liquefied in the plains of north Bihar." },
            new Hist { Id = "yangtze_1935", Y = 1935, M = 7, Kind = DisasterKind.Flood, Provs = new[] { "Wuchang", "Ichang", "Kingchow", "Changteh" }, Name = "The Yangtze and Han Floods", Deaths = 145_000, Homeless = 4_000_000, Devastation = 0.07, Choice = 1,
                Desc = "Torrential rain has sent the Han and the middle Yangtze over their dikes. The Jianghan plain is a lake." },
            new Hist { Id = "tientsin_flood", Y = 1939, M = 8, Kind = DisasterKind.Flood, Provs = new[] { "Tientsin", "Hokien" }, Name = "The Tientsin Flood", Deaths = 20_000, Homeless = 1_000_000, Devastation = 0.06, Choice = 2,
                Desc = "The Hai river has flooded Tientsin; the Japanese army and its puppet authorities must feed a million homeless." },
        };

        public static void CheckHistorical(GameState g)
        {
            foreach (var h in History)
            {
                if (g.Date.Y != h.Y || g.Date.M < h.M || g.Date.M > h.M + 2) continue;
                string key = "dz_" + h.Id;
                if (g.GetFlag(key) > 0) continue;
                if (h.Trigger != null && !h.Trigger(g)) continue;
                var provs = h.Provs.Select(nm => g.Provinces.FirstOrDefault(p => p != null && p.Name == nm)).Where(p => p != null).ToList();
                if (provs.Count == 0) continue;
                string owner = provs[0].Owner;
                if (!g.Nations.TryGetValue(owner, out var o) || !o.Alive) continue;
                g.Flags[key] = 1;
                var d = new Disaster
                {
                    Kind = h.Kind, Name = h.Name, Desc = h.Desc, Tag = owner, Deaths = h.Deaths, AtRisk = h.AtRisk, Homeless = h.Homeless,
                    Devastation = h.Devastation, Historical = h.Choice,
                };
                d.Provs.AddRange(provs.Where(p => p.Owner == owner).Select(p => p.Id));
                if (h.Damage1900 > 0) d.Damage = h.Damage1900 * Economy.Cpi(g);
                Strike(g, d);
                if (h.Id == "dust_bowl") DustBowlMigration(g, d);
                if (h.Id == "kanto") Sim.Fx.AddModifier(g, owner, "kanto", "Kantō Reconstruction", 24, new Mods { Gdp = -0.04 });
            }
        }

        static void DustBowlMigration(GameState g, Disaster d)
        {
            var la = g.Provinces.FirstOrDefault(p => p != null && p.Name == "Los Angeles" && p.Owner == d.Tag);
            if (la == null) return;
            double moved = 0;
            foreach (int id in d.Provs) { var p = g.Provinces[id]; double m = p.Pop * 0.05; p.Pop -= m; moved += m; }
            la.Pop += moved;
            Sim.Fx.AddModifier(g, d.Tag, "dust_bowl", "The Dust Bowl", 48, new Mods { Gdp = -0.01 });
        }

        // ------------------------------------------------------------------ the 1918 influenza

        /// <summary>Share of the population the 1918–19 influenza killed, by region.</summary>
        static double FluRate(Province p)
        {
            if (p.Lon > 60 && p.Lon < 100 && p.Lat > 5 && p.Lat < 36) return 0.05;     // India
            if (p.Lon > -20 && p.Lon < 52 && p.Lat < 20) return 0.025;                  // Africa
            if (p.Lon > 95 && p.Lon < 145 && p.Lat < 45) return 0.012;                  // China, Japan, the Indies
            if (p.Lon < -30 && p.Lat < 20) return 0.01;                                  // Latin America
            if (p.Lon > 150 || (p.Lon > 110 && p.Lat < -10)) return 0.006;              // Oceania
            return 0.006;                                                                // Europe & North America
        }

        public static void SpanishFlu(GameState g)
        {
            if (g.GetFlag("spanish_flu") > 0 || g.Date.Y != 1918 || g.Date.M < 10) return;
            g.Flags["spanish_flu"] = 1;
            double world = 0;
            foreach (var n in g.Nations.Values.Where(x => x.Alive).ToList())
            {
                var provs = g.Provinces.Where(p => p != null && p.Id > 0 && p.Owner == n.Tag).ToList();
                if (provs.Count == 0) continue;
                double toll = provs.Sum(p => p.Pop * FluRate(p));
                if (toll < 2000) continue;
                world += toll;
                var d = new Disaster { Kind = DisasterKind.Pandemic, Tag = n.Tag, Name = "The Spanish Influenza", Deaths = Math.Round(toll * 0.4), AtRisk = Math.Round(toll * 0.6), Devastation = 0.02, Historical = 1, Damage = 1 };
                d.Desc = "A new influenza, deadlier than any in living memory, has spread along the troop trains and ships of a world at war. It kills the young and strong within days. Closing schools, theatres and churches and banning public gatherings slows its spread — at a cost.";
                d.Provs.AddRange(provs.OrderByDescending(p => p.Pop).Select(p => p.Id));
                Strike(g, d);
                Sim.Fx.AddModifier(g, n.Tag, "flu", "Spanish Influenza", 6, new Mods { Gdp = -0.03, Manpower = -0.1 });
            }
            GameLog.Add(g, $"The Spanish Influenza sweeps the world: some {Fmt.People(world)} are expected to die.", LogKind.Event, 0);
        }
    }
}
