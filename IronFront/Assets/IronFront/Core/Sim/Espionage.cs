using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Espionage and counter-intelligence. Agents are recruited from candidates (each with a cost, training time, skill,
    /// traits, specialty, loyalty and a cover), trained, sent abroad, and must get themselves taken on inside the target's
    /// institutions — a ministry, the general staff, a party office, an armaments trust. The better placed, the more they
    /// learn; positions near the top are rare. They build networks of informants and run missions, each with a duration
    /// and a risk. The target's police and counter-intelligence may catch them: arrested, expelled, or turned to feed
    /// false reports home.
    /// </summary>
    public static class Espionage
    {
        public static readonly Dictionary<string, string> TraitNames = new Dictionary<string, string>
        {
            ["linguist"] = "Linguist", ["charming"] = "Charming", ["ruthless"] = "Ruthless", ["cautious"] = "Cautious", ["bold"] = "Bold",
            ["cryptographer"] = "Cryptographer", ["socialite"] = "Socialite", ["veteran"] = "Old Soldier", ["engineer"] = "Engineer",
            ["incorruptible"] = "Incorruptible", ["gambler"] = "Gambler", ["idealist"] = "Idealist",
        };

        public static readonly Dictionary<string, string> TraitDesc = new Dictionary<string, string>
        {
            ["linguist"] = "Speaks the target's language like a native: better cover, faster placement.",
            ["charming"] = "Wins confidences easily: builds networks of informants twice as fast.",
            ["ruthless"] = "Stops at nothing: sabotage is more effective, but loyalty is shaky.",
            ["cautious"] = "Never takes chances: half the risk of discovery, missions take longer.",
            ["bold"] = "Takes chances: missions go faster, the risk of discovery is higher.",
            ["cryptographer"] = "Reads ciphers: stealing technology and codes is easier.",
            ["socialite"] = "At home in salons and parliaments: better political positions.",
            ["veteran"] = "An old soldier: better placed in military institutions.",
            ["engineer"] = "Knows machines: industrial intelligence and sabotage are easier.",
            ["incorruptible"] = "Can never be turned by the enemy.",
            ["gambler"] = "Lives beyond their means: cheaper, but open to bribery.",
            ["idealist"] = "Believes in the cause: loyal, works for less.",
        };

        public static readonly string[] Specialties = { "military", "political", "industrial", "counterintelligence" };

        static readonly string[] Covers = { "journalist", "diplomat", "businessman", "academic", "engineer", "priest", "émigré", "arms dealer", "art dealer", "shipping agent" };
        static readonly string[] Codenames =
        {
            "Kestrel", "Sparrow", "Magpie", "Heron", "Lynx", "Marten", "Otter", "Badger", "Falcon", "Raven", "Jackdaw", "Wren", "Plover", "Curlew",
            "Viper", "Adder", "Fox", "Hare", "Stoat", "Merlin", "Osprey", "Kite", "Linnet", "Siskin", "Rook", "Crane", "Ibis", "Pike", "Carp", "Tench",
            "Juniper", "Hawthorn", "Rowan", "Aspen", "Hazel", "Sorrel", "Tansy", "Yarrow", "Nettle", "Thistle",
        };

        public static readonly Dictionary<SpyMission, (string name, int days, double risk, string desc)> Missions = new Dictionary<SpyMission, (string, int, double, string)>
        {
            [SpyMission.BuildNetwork] = ("Build network", 0, 0.004, "Recruit informants around the agent: raises the intelligence network in the country (estimates of its forces)."),
            [SpyMission.MilitaryIntel] = ("Military intelligence", 20, 0.05, "Order of battle: confirms the position and strength of every division in the country (as of the report)."),
            [SpyMission.PoliticalIntel] = ("Political intelligence", 25, 0.04, "The government's intentions: its real attitude in negotiations and its plans (90 days)."),
            [SpyMission.IndustrialIntel] = ("Industrial intelligence", 25, 0.04, "Factories, production and resources: the true size of its industry (90 days)."),
            [SpyMission.TechTheft] = ("Steal technology", 60, 0.08, "Blueprints of a technology the target has and we lack: half its research cost."),
            [SpyMission.InfrastructureRecon] = ("Infrastructure survey", 20, 0.04, "Surveys the country's main cities: forts, harbours, airfields and railways."),
            [SpyMission.Sabotage] = ("Sabotage", 15, 0.14, "Wreck a factory, railway junction or harbour in a province; delays production."),
            [SpyMission.SupportResistance] = ("Support the resistance", 30, 0.09, "Arms and money for the resistance in occupied provinces."),
            [SpyMission.Propaganda] = ("Propaganda", 30, 0.05, "Leaflets, bribed newspapers and rumours: lowers stability and war support."),
            [SpyMission.Infiltrate] = ("Rise in the institution", 45, 0.06, "Seek promotion to a more senior position (more secrets, more danger)."),
            [SpyMission.CounterIntel] = ("Counter-intelligence", 0, 0.0, "At home: watches foreign agents (raises the chance of catching them)."),
            [SpyMission.HuntSpies] = ("Hunt enemy agents", 30, 0.0, "At home or in an ally: unmask enemy agents; our best may turn them."),
        };

        /// <summary>Institutions an agent can be placed in, by specialty; three levels of seniority.</summary>
        static readonly Dictionary<string, string[][]> Positions = new Dictionary<string, string[][]>
        {
            ["military"] = new[]
            {
                new[] { "clerk at the War Ministry", "cipher clerk at a corps headquarters", "supply officer", "draughtsman at the Admiralty" },
                new[] { "staff officer at Army Headquarters", "officer of the Naval Staff", "aide to a corps commander" },
                new[] { "officer of the General Staff's operations section", "aide-de-camp to the Chief of Staff" },
            },
            ["political"] = new[]
            {
                new[] { "secretary at the Foreign Ministry", "parliamentary clerk", "party office secretary", "court official" },
                new[] { "private secretary to a minister", "deputy in the legislature", "councillor of state" },
                new[] { "confidant of the head of government", "member of the inner cabinet's secretariat" },
            },
            ["industrial"] = new[]
            {
                new[] { "engineer at a munitions works", "railway board clerk", "shipyard foreman" },
                new[] { "manager at an armaments trust", "official of the Armaments Office" },
                new[] { "director of the national munitions programme" },
            },
            ["counterintelligence"] = new[]
            {
                new[] { "police informant", "clerk at the security service" },
                new[] { "officer of the security police" },
                new[] { "deputy head of the counter-espionage bureau" },
            },
        };

        // ---- limits and costs ----------------------------------------------------------------------------------------

        public static int MaxAgents(GameState g, Nation n)
        {
            int k = 2 + (n.Major ? 2 : 0) + (n.HasTech("codebreaking") ? 1 : 0) + (n.HasTech("signals_intelligence") ? 1 : 0) + (n.HasTech("cryptography") ? 1 : 0);
            if (n.Policies.Contains("intelligence_service")) k += 2;
            return k;
        }

        public static IEnumerable<Spy> AgentsOf(GameState g, string tag) => g.Spies.Values.Where(s => s.Owner == tag && s.Status != SpyStatus.Dead && s.Status != SpyStatus.Captured && s.Status != SpyStatus.Retired);

        /// <summary>How hard it is to spy in a country: its police laws, its counter-intelligence and its own agents at home.</summary>
        public static double Security(GameState g, string target)
        {
            if (!g.Nations.TryGetValue(target, out var t)) return 1;
            double law = t.Law(LawCategory.Society) switch { "repression" => 1.7, "propaganda" => 1.1, "traditional" => 0.8, _ => 0.55 };
            double ci = 1 + t.CounterIntel * 0.3 + ModsCalc.Get(g, target).CounterIntel;
            ci += AgentsOf(g, target).Count(s => s.Target == null && s.Status == SpyStatus.Active && (s.Mission == SpyMission.CounterIntel || s.Mission == SpyMission.HuntSpies)) * 0.25;
            if (Q.IsAtWar(g, target)) ci *= 1.25;
            return law * ci;
        }

        static string Culture(string tag) => tag switch
        {
            "GBR" or "USA" or "CAN" or "AST" or "NZL" or "SAF" or "IRE" => "en",
            "GER" or "AUS" or "AUH" or "SWI" => "de",
            "FRA" or "BEL" => "fr",
            "ITA" => "it",
            "RUS" or "UKR" or "SER" or "BUL" or "POL" or "CZE" => "sl",
            "JAP" => "jp",
            "SPA" or "POR" or "MEX" or "ARG" or "BRA" or "CHL" => "es",
            "CHI" or "KMT" or "CCP" or "ANH" or "ZHI" or "FNG" or "SHX" or "GXI" or "YUN" or "SZC" or "GMJ" or "MAC" or "XNJ" or "MAN" or "RNG" => "zh",
            "KOR" or "NKO" or "SKO" => "ko",
            _ => tag,
        };

        // ---- candidates ----------------------------------------------------------------------------------------------

        static Spy Candidate(GameState g, Nation n)
        {
            double r = Rand.Next(g);
            int skill = 1 + (int)Math.Floor(Math.Pow(Rand.Next(g), 1.6) * 9.99);
            var s = new Spy
            {
                Owner = n.Tag, Skill = skill, Loyalty = Math.Round(Rand.Range(g, 45, 100)), Exp = 0,
                Specialty = Specialties[(int)(Rand.Next(g) * Specialties.Length)],
                CoverStory = Covers[(int)(Rand.Next(g) * Covers.Length)], Cover = Math.Round(Rand.Range(g, 25, 90)),
                Codename = Codenames[(int)(Rand.Next(g) * Codenames.Length)],
                Name = LeaderData.Generated(n.Tag, "general", 1896 + (int)(Rand.Next(g) * 60), Ideology.Con).Name,
            };
            var traits = TraitNames.Keys.ToList();
            int nt = r < 0.35 ? 1 : 2;
            for (int i = 0; i < nt; i++)
            {
                string t = traits[(int)(Rand.Next(g) * traits.Count)];
                if (!s.Traits.Contains(t)) s.Traits.Add(t);
            }
            if (s.Traits.Contains("ruthless") || s.Traits.Contains("gambler")) s.Loyalty = Math.Max(30, s.Loyalty - 20);
            if (s.Traits.Contains("idealist")) s.Loyalty = Math.Min(100, s.Loyalty + 15);
            double F = Economy.Cpi(g);
            s.Cost = Math.Round((25_000 + skill * skill * 5_000) * F * (s.Traits.Contains("gambler") ? 0.7 : s.Traits.Contains("idealist") ? 0.85 : 1));
            s.TotalDays = 20 + skill * 6;
            return s;
        }

        /// <summary>A fresh list of candidates each month.</summary>
        public static void RefreshPool(GameState g, Nation n)
        {
            n.SpyPool.Clear();
            for (int i = 0; i < 4; i++) n.SpyPool.Add(Candidate(g, n));
        }

        public static string Recruit(GameState g, string tag, int index)
        {
            var n = g.Nations[tag];
            if (index < 0 || index >= n.SpyPool.Count) return "No such candidate";
            if (AgentsOf(g, tag).Count() >= MaxAgents(g, n)) return $"The service can run only {MaxAgents(g, n)} agents (research codebreaking and cryptography, or pass an Intelligence Service Act)";
            var c = n.SpyPool[index];
            if (n.Treasury < c.Cost) return "Needs " + Util.Fmt.Money(c.Cost);
            n.Treasury -= c.Cost;
            n.SpyPool.RemoveAt(index);
            c.Id = g.NextSpyId++;
            c.Status = SpyStatus.Training;
            c.Days = c.TotalDays;
            g.Spies[c.Id] = c;
            return null;
        }

        // ---- orders ----------------------------------------------------------------------------------------------------

        public static string Deploy(GameState g, string tag, int id, string target)
        {
            if (!g.Spies.TryGetValue(id, out var s) || s.Owner != tag) return "No such agent";
            if (s.Status == SpyStatus.Training) return "Still in training";
            if (s.Status != SpyStatus.Active && s.Status != SpyStatus.Expelled) return "Not available";
            if (s.Status == SpyStatus.Expelled && s.Days > 0) return $"Lying low for {Math.Ceiling(s.Days)} more days";
            if (target == tag || target == null)
            {
                s.Target = null; s.Position = null; s.Level = 0; s.Network = 0; s.Status = SpyStatus.Active; s.Mission = SpyMission.CounterIntel; s.Days = 0;
                return null;
            }
            if (!g.Nations.TryGetValue(target, out var t) || !t.Alive) return "No such country";
            var home = g.Nations[tag];
            double km = home.Capital > 0 && t.Capital > 0 ? Q.WrapDist(g.Provinces[home.Capital], g.Provinces[t.Capital]) * 1.8 : 1500;
            s.Target = target;
            s.Status = SpyStatus.Travelling;
            s.Days = s.TotalDays = Math.Max(3, Math.Round(km / 400));
            s.Position = null;
            s.Level = 0;
            s.Network = 0;
            s.Mission = SpyMission.None;
            return null;
        }

        public static string SetMission(GameState g, string tag, int id, SpyMission m, int prov = 0, string arg = null)
        {
            if (!g.Spies.TryGetValue(id, out var s) || s.Owner != tag) return "No such agent";
            if (s.Status != SpyStatus.Active) return "The agent is not in place yet";
            bool home = s.Target == null;
            if (home && m != SpyMission.CounterIntel && m != SpyMission.HuntSpies) return "At home the agent can only work against foreign spies";
            if (!home && m == SpyMission.CounterIntel) return "Counter-intelligence is work for home";
            if (!home && s.Position == null && m != SpyMission.BuildNetwork) return "Not yet placed inside an institution";
            if (m == SpyMission.Sabotage)
            {
                if (prov <= 0 || g.Provinces[prov].Controller != s.Target) return "Choose a province of the target to sabotage";
            }
            if (m == SpyMission.TechTheft)
            {
                var t = g.Nations[s.Target];
                var mine = g.Nations[tag];
                if (arg == null) arg = t.Techs.Where(x => !mine.Techs.Contains(x) && Economy.CanResearch(mine, x)).OrderByDescending(x => TechData.ById.TryGetValue(x, out var d) ? d.Year : 0).FirstOrDefault();
                if (arg == null) return "They know nothing we could use";
            }
            var def = Missions[m];
            s.Mission = m;
            s.Prov = prov;
            s.Arg = arg;
            double speed = s.Traits.Contains("bold") ? 0.75 : s.Traits.Contains("cautious") ? 1.3 : 1;
            s.TotalDays = s.Days = Math.Round(def.days * speed * (1.2 - s.Skill * 0.04));
            return null;
        }

        public static string Recall(GameState g, string tag, int id)
        {
            if (!g.Spies.TryGetValue(id, out var s) || s.Owner != tag) return "No such agent";
            s.Target = null; s.Position = null; s.Level = 0; s.Network = 0; s.Mission = SpyMission.None; s.Status = SpyStatus.Active;
            return null;
        }

        public static void Dismiss(GameState g, string tag, int id)
        {
            if (g.Spies.TryGetValue(id, out var s) && s.Owner == tag) s.Status = SpyStatus.Retired;
        }

        // ---- risk -----------------------------------------------------------------------------------------------------

        /// <summary>Daily chance of discovery for an agent on its current work.</summary>
        public static double DailyRisk(GameState g, Spy s)
        {
            if (s.Target == null || s.Status == SpyStatus.Travelling) return 0;
            double baseRisk = s.Status == SpyStatus.Infiltrating ? 0.004 : 0.0015;
            if (Missions.TryGetValue(s.Mission, out var d))
            {
                if (d.days > 0) baseRisk += d.risk / d.days;
                else if (s.Mission == SpyMission.BuildNetwork) baseRisk += d.risk / 10;
            }
            double r = baseRisk * Security(g, s.Target) / (0.5 + s.Cover / 100) / (0.6 + s.Skill * 0.08);
            if (s.Traits.Contains("cautious")) r *= 0.5;
            if (s.Traits.Contains("bold")) r *= 1.5;
            if (s.Traits.Contains("linguist")) r *= 0.8;
            r *= 1 + s.Level * 0.3; // the higher, the closer watched
            return Math.Min(0.2, r);
        }

        /// <summary>Chance of being caught over a whole mission (for the orders panel).</summary>
        public static double MissionRisk(GameState g, Spy s, SpyMission m)
        {
            var copy = new Spy { Target = s.Target, Status = SpyStatus.Active, Mission = m, Cover = s.Cover, Skill = s.Skill, Traits = s.Traits, Level = s.Level };
            double daily = DailyRisk(g, copy);
            int days = Math.Max(1, Missions[m].days);
            return 1 - Math.Pow(1 - daily, days);
        }

        // ---- the daily round -------------------------------------------------------------------------------------------

        public static void Day(GameState g)
        {
            foreach (var s in g.Spies.Values.ToList())
            {
                if (s.Status == SpyStatus.Dead || s.Status == SpyStatus.Captured || s.Status == SpyStatus.Retired) continue;
                if (!g.Nations.TryGetValue(s.Owner, out var owner) || !owner.Alive) { s.Status = SpyStatus.Retired; continue; }
                if (s.Target != null && (!g.Nations.TryGetValue(s.Target, out var tn) || !tn.Alive)) { Recall(g, s.Owner, s.Id); continue; }
                if (s.Target == null && (s.Status == SpyStatus.Travelling || s.Status == SpyStatus.Infiltrating)) { s.Status = SpyStatus.Active; s.Mission = SpyMission.None; continue; }
                switch (s.Status)
                {
                    case SpyStatus.Training:
                        if (--s.Days <= 0) { s.Status = SpyStatus.Active; s.Mission = SpyMission.None; if (s.Owner == g.Player) GameLog.Add(g, $"Agent “{s.Codename}” has completed training and awaits orders.", LogKind.Info, 0, s.Owner); }
                        continue;
                    case SpyStatus.Expelled:
                        if (s.Days > 0) s.Days--;
                        continue;
                    case SpyStatus.Travelling:
                        if (--s.Days <= 0) { s.Status = SpyStatus.Infiltrating; s.Mission = SpyMission.BuildNetwork; }
                        continue;
                }
                if (Discovered(g, s)) continue;
                if (s.Status == SpyStatus.Infiltrating) { TryPlace(g, s); continue; }
                if (s.Status != SpyStatus.Active) continue;
                Work(g, s);
            }
        }

        static void TryPlace(GameState g, Spy s)
        {
            // every day the agent seeks a post inside an institution of the target
            double p = 0.012 * (0.5 + s.Skill * 0.1) * (0.5 + s.Cover / 100) / Math.Sqrt(Security(g, s.Target));
            if (s.Traits.Contains("linguist")) p *= 1.4;
            if (Culture(s.Owner) == Culture(s.Target)) p *= 1.5;
            if (s.Traits.Contains("socialite") && s.Specialty == "political") p *= 1.3;
            if (s.Traits.Contains("veteran") && s.Specialty == "military") p *= 1.3;
            s.Network = Math.Min(20, s.Network + (Rand.Next(g) < 0.1 * (s.Traits.Contains("charming") ? 2 : 1) ? 1 : 0));
            if (Rand.Next(g) > p) return;
            int level = 0;
            double r = Rand.Next(g);
            if (r < 0.03 * s.Skill / 10) level = 2;
            else if (r < 0.2 * s.Skill / 10 + 0.05) level = 1;
            var list = Positions[s.Specialty][level];
            s.Position = list[(int)(Rand.Next(g) * list.Length)];
            s.Level = level + 1;
            s.Status = SpyStatus.Active;
            if (s.Mission == SpyMission.None) s.Mission = SpyMission.BuildNetwork;
            if (s.Owner == g.Player) GameLog.Add(g, $"Agent “{s.Codename}” is in place in {Names.Nation(g, s.Target)}: {s.Position}.", LogKind.Good, 0, s.Owner, s.Target);
        }

        static void Work(GameState g, Spy s)
        {
            if (s.Target == null)
            {
                if (s.Mission == SpyMission.HuntSpies && --s.Days <= 0) { Hunt(g, s, s.Owner); s.Mission = SpyMission.CounterIntel; }
                return;
            }
            // informants gather around a well-placed agent
            double grow = (s.Mission == SpyMission.BuildNetwork ? 0.25 : 0.06) * (0.5 + s.Skill * 0.1) * (s.Traits.Contains("charming") ? 2 : 1);
            if (Rand.Next(g) < grow) s.Network = Math.Min(40, s.Network + 1);
            if (s.Mission == SpyMission.BuildNetwork || s.Mission == SpyMission.None) return;
            if (--s.Days > 0) return;
            Complete(g, s);
        }

        static void Complete(GameState g, Spy s)
        {
            string me = s.Owner, tgt = s.Target;
            var t = g.Nations[tgt];
            bool player = me == g.Player;
            s.Exp += 1;
            if (s.Exp % 3 == 0 && s.Skill < 10) s.Skill++;
            string msg = null;
            var kind = LogKind.Good;
            switch (s.Mission)
            {
                case SpyMission.MilitaryIntel:
                {
                    if (player)
                        for (int i = 1; i < g.Provinces.Length; i++)
                            if (g.Provinces[i].Controller == tgt || Q.UnitsIn(g, i).Any(u => u.Owner == tgt)) SnapshotSpy(g, i, s);
                    g.Nations[me].Intel[tgt] = Math.Min(100, Intel.Network(g, me, tgt) + 10);
                    msg = $"“{s.Codename}” reports the {t.Adj} order of battle{(s.Turned ? "" : "")}.";
                    break;
                }
                case SpyMission.PoliticalIntel:
                    g.Nations[me].Flags["polintel:" + tgt] = g.Day + 90;
                    msg = $"“{s.Codename}” reports on the intentions of the {t.Adj} government: their true position in negotiations is known for 90 days.";
                    break;
                case SpyMission.IndustrialIntel:
                    g.Nations[me].Flags["indintel:" + tgt] = g.Day + 90;
                    if (player) foreach (var p in Q.Owned(g, tgt).Where(p => p.Ind > 0)) { if (!g.Intel.TryGetValue(p.Id, out var r)) g.Intel[p.Id] = r = new ProvIntel(); r.Ind = p.Ind; if (r.Seen < 0) r.Seen = g.Day; }
                    msg = $"“{s.Codename}” obtains figures on {t.Adj} industry and production.";
                    break;
                case SpyMission.TechTheft:
                {
                    var mine = g.Nations[me];
                    if (s.Arg != null && TechData.ById.TryGetValue(s.Arg, out var td) && !mine.Techs.Contains(s.Arg))
                    {
                        double half = Economy.TechCost(g, mine, s.Arg) * 0.5;
                        if (mine.Research == s.Arg) mine.ResearchProgress += half;
                        else mine.Flags["stolen:" + s.Arg] = half;
                        msg = $"“{s.Codename}” steals the plans for {td.Name} from {t.Name}: half its research is done.";
                    }
                    break;
                }
                case SpyMission.InfrastructureRecon:
                    if (player)
                        foreach (var p in Q.Owned(g, tgt).OrderByDescending(p => p.Vp + p.Port + p.Airfield + p.Fort).Take(12))
                        {
                            SnapshotSpy(g, p.Id, s);
                            g.Intel[p.Id].Surveyed = g.Day;
                        }
                    msg = $"“{s.Codename}” surveys the forts, harbours and airfields of {t.Name}.";
                    break;
                case SpyMission.Sabotage:
                {
                    var p = g.Provinces[s.Prov];
                    double power = (0.3 + s.Skill * 0.07) * (s.Traits.Contains("ruthless") ? 1.4 : 1) * (s.Traits.Contains("engineer") ? 1.3 : 1) * (1 + s.Network * 0.02);
                    var hits = new List<string>();
                    // a wrecked factory is a rare coup (Black Tom, 1916): at most one a quarter in any country
                    string qk = "sabotaged:" + (g.Now / 3);
                    if (p.Ind > 0 && t.GetFlag(qk) == 0 && Rand.Next(g) < 0.12 * power) { p.Ind--; t.Flags[qk] = 1; t.Flags.Remove("sabotaged:" + (g.Now / 3 - 1)); hits.Add("a factory destroyed"); }
                    if (Rand.Next(g) < 0.7 * power) { Roads.Damage(g, p.Id, 0.15 * power); hits.Add("railways cut"); }
                    if (p.Port > 0 && Rand.Next(g) < 0.15 * power) { p.Port--; hits.Add("the harbour wrecked"); }
                    p.Devastation = Math.Min(0.7, p.Devastation + 0.05 * power);
                    foreach (var it in t.Production) it.Days += 1.5 * power;
                    msg = $"Sabotage in {p.Name}: {(hits.Count > 0 ? string.Join(", ", hits) : "some damage")}; {t.Adj} production delayed.";
                    break;
                }
                case SpyMission.SupportResistance:
                {
                    int k = 0;
                    for (int i = 1; i < g.Provinces.Length; i++)
                    {
                        var p = g.Provinces[i];
                        if (p.Controller != tgt || p.Owner == tgt) continue;
                        p.Resistance = Math.Min(100, p.Resistance + 12 + s.Skill);
                        k++;
                    }
                    msg = k > 0 ? $"“{s.Codename}” arms the resistance in {k} province{(k == 1 ? "" : "s")} under {t.Adj} occupation." : $"There is no resistance to support under {t.Adj} rule.";
                    break;
                }
                case SpyMission.Propaganda:
                {
                    // a great power's press drowns out foreign leaflets; and however many agents are at it, a country's mood
                    // shifts only so far in a month
                    double scale = t.Major ? 0.5 : 1;
                    string key = "propaganda:" + g.Now;
                    double room = Math.Max(0, 4 - t.GetFlag(key));
                    double ws = Math.Min(room, (1.5 + s.Skill * 0.25) * scale);
                    t.Flags[key] = t.GetFlag(key) + ws;
                    t.Flags.Remove("propaganda:" + (g.Now - 1));
                    t.Stability = Math.Max(0, t.Stability - ws * 0.6);
                    t.WarSupport = Math.Max(0, t.WarSupport - ws);
                    msg = ws > 0.5 ? $"Our propaganda spreads in {t.Name}: stability and war support fall." : $"Our propaganda in {t.Name} changes few minds: its people have heard it all before.";
                    break;
                }
                case SpyMission.Infiltrate:
                    if (s.Level < 3 && Rand.Next(g) < s.Skill / 15.0 * (s.Traits.Contains("socialite") || s.Traits.Contains("veteran") ? 1.3 : 1))
                    {
                        s.Level++;
                        var list = Positions[s.Specialty][s.Level - 1];
                        s.Position = list[(int)(Rand.Next(g) * list.Length)];
                        msg = $"“{s.Codename}” is promoted: {s.Position}.";
                    }
                    else { msg = $"“{s.Codename}” was passed over for promotion."; kind = LogKind.Info; }
                    break;
                case SpyMission.HuntSpies:
                    Hunt(g, s, tgt);
                    break;
            }
            if (msg != null && player) GameLog.Add(g, msg, kind, s.Mission == SpyMission.Sabotage ? s.Prov : 0, me, tgt);
            s.Mission = SpyMission.BuildNetwork;
        }

        static void SnapshotSpy(GameState g, int prov, Spy s)
        {
            if (!g.Intel.TryGetValue(prov, out var r)) g.Intel[prov] = r = new ProvIntel();
            r.Seen = g.Day;
            r.Source = s.Turned ? "spy?" : "spy";
            r.Troops.Clear();
            foreach (var grp in Q.UnitsIn(g, prov).Where(u => u.Owner != g.Player).GroupBy(u => u.Owner))
            {
                var l = grp.ToList();
                int count = l.Count;
                // a turned agent's report is doctored
                if (s.Turned) count = Math.Max(1, (int)Math.Round(count * (Rand.Next(g) < 0.5 ? 1.6 : 0.5)));
                var dom = l.GroupBy(u => u.Type).OrderByDescending(x => x.Count()).First().Key;
                r.Troops.Add(new GhostStack { Owner = grp.Key, Count = count, Type = UnitData.Land[dom].Id, Str = Math.Round(l.Average(u => u.Str)) });
            }
            var p = g.Provinces[prov];
            r.Fort = p.Fort; r.Port = p.Port; r.Airfield = p.Airfield;
            if (s.Specialty == "industrial" || s.Mission == SpyMission.InfrastructureRecon) r.Ind = p.Ind;
        }

        /// <summary>Counter-intelligence: unmask foreign agents in a country; the best hunters turn them.</summary>
        static void Hunt(GameState g, Spy hunter, string country)
        {
            var found = new List<Spy>();
            foreach (var s in g.Spies.Values)
            {
                if (s.Target != country || s.Owner == hunter.Owner || s.Status != SpyStatus.Active && s.Status != SpyStatus.Infiltrating) continue;
                if (Q.SameFaction(g, s.Owner, hunter.Owner)) continue;
                double p = 0.2 * (0.5 + hunter.Skill * 0.1) / (0.5 + s.Skill * 0.08) / (0.5 + s.Cover / 100);
                if (Rand.Next(g) < p) found.Add(s);
            }
            foreach (var s in found)
            {
                bool turn = hunter.Skill >= 6 && !s.Traits.Contains("incorruptible") && s.Loyalty < 70 && Rand.Next(g) < 0.4;
                Caught(g, s, country, turn ? "turn" : Rand.Next(g) < 0.65 ? "arrest" : "expel");
            }
            if (hunter.Owner == g.Player) GameLog.Add(g, found.Count > 0 ? $"“{hunter.Codename}” unmasks {found.Count} foreign agent{(found.Count == 1 ? "" : "s")}." : $"“{hunter.Codename}” finds no foreign agents at work.", found.Count > 0 ? LogKind.Good : LogKind.Info, 0, hunter.Owner);
        }

        static bool Discovered(GameState g, Spy s)
        {
            if (s.Target == null) return false;
            double r = DailyRisk(g, s);
            if (Rand.Next(g) > r) return false;
            string outcome = !s.Traits.Contains("incorruptible") && s.Loyalty < 65 && Rand.Next(g) < 0.18 ? "turn" : Rand.Next(g) < 0.6 ? "arrest" : "expel";
            Caught(g, s, s.Target, outcome);
            return true;
        }

        static void Caught(GameState g, Spy s, string by, string outcome)
        {
            string owner = s.Owner;
            switch (outcome)
            {
                case "arrest":
                    s.Status = SpyStatus.Captured;
                    Relations.Add(g, owner, by, -12);
                    if (owner == g.Player) GameLog.Add(g, $"Agent “{s.Codename}” ({s.Name}) has been arrested in {Names.Nation(g, by)}. Relations suffer.", LogKind.Bad, 0, owner, by);
                    else if (by == g.Player) GameLog.Add(g, $"Our police arrest a {Names.Nation(g, owner)} agent posing as a {s.CoverStory}.", LogKind.Good, 0, by, owner);
                    break;
                case "expel":
                    s.Status = SpyStatus.Expelled;
                    s.Days = 90;
                    s.Target = null; s.Position = null; s.Level = 0; s.Network = 0; s.Mission = SpyMission.None;
                    Relations.Add(g, owner, by, -6);
                    if (owner == g.Player) GameLog.Add(g, $"Agent “{s.Codename}” has been exposed and expelled from {Names.Nation(g, by)}. They must lie low for three months.", LogKind.Bad, 0, owner, by);
                    else if (by == g.Player) GameLog.Add(g, $"A {Names.Nation(g, owner)} agent has been expelled.", LogKind.Good, 0, by, owner);
                    break;
                case "turn":
                    // the agent keeps reporting home — what the target wants them to report
                    s.Turned = true;
                    if (by == g.Player) GameLog.Add(g, $"Our counter-intelligence has turned a {Names.Nation(g, owner)} agent: from now on they feed their masters false reports.", LogKind.Good, 0, by, owner);
                    break;
            }
        }

        /// <summary>
        /// Bias in the viewer's estimates of a country's forces from turned agents feeding false reports (0 = none).
        /// The owner of a turned network makes the enemy overestimate it.
        /// </summary>
        public static double Deception(GameState g, string viewer, string target)
        {
            if (viewer == null || target == null) return 0;
            foreach (var s in g.Spies.Values)
                if (s.Owner == viewer && s.Target == target && s.Turned && s.Status == SpyStatus.Active) return 0.45;
            return 0;
        }

        // ---- monthly ------------------------------------------------------------------------------------------------------

        /// <summary>The intelligence service's monthly salaries and expenses.</summary>
        public static double Upkeep(GameState g, Nation n)
        {
            double F = Economy.Cpi(g);
            return AgentsOf(g, n.Tag).Sum(s => (3_000 + s.Skill * 800) * (1 + s.Level) * F) + n.CounterIntel * 15_000 * F * (n.Major ? 2 : 1);
        }

        /// <summary>Networks follow the agents in place; salaries are paid. Returns the month's spending.</summary>
        public static double Monthly(GameState g, Nation n)
        {
            double F = Economy.Cpi(g);
            double spent = 0;
            var net = new Dictionary<string, double>();
            foreach (var s in AgentsOf(g, n.Tag))
            {
                spent += (3_000 + s.Skill * 800) * (1 + s.Level) * F;
                if (s.Target == null || s.Status != SpyStatus.Active) continue;
                if (s.Loyalty < 40 && Rand.Next(g) < 0.05) { s.Turned = true; }
                net.TryGetValue(s.Target, out double v);
                net[s.Target] = v + s.Level * 12 + s.Network * 1.2 + s.Skill * 1.5;
            }
            foreach (var kv in net) n.Intel[kv.Key] = Math.Min(100, Math.Max(n.Intel.TryGetValue(kv.Key, out var old) ? old * 0.9 : 0, kv.Value));
            foreach (var k in n.Intel.Keys.ToList()) if (!net.ContainsKey(k)) n.Intel[k] = Math.Max(0, n.Intel[k] - 3);
            // only the player browses candidates; the computer draws its recruits when it needs them
            if (n.Tag == g.Player) RefreshPool(g, n);
            else n.SpyPool.Clear();
            // the old budget system: carried over as agents in place
            if (n.IntelBudget.Count > 0)
            {
                foreach (var t in n.IntelBudget.Keys.ToList())
                {
                    if (AgentsOf(g, n.Tag).Count() >= MaxAgents(g, n)) break;
                    if (n.SpyPool.Count == 0) RefreshPool(g, n);
                    var c = n.SpyPool[0];
                    n.SpyPool.RemoveAt(0);
                    c.Id = g.NextSpyId++;
                    c.Status = SpyStatus.Active;
                    c.Target = t;
                    c.Level = 1;
                    c.Position = Positions[c.Specialty][0][0];
                    c.Mission = SpyMission.BuildNetwork;
                    g.Spies[c.Id] = c;
                }
                n.IntelBudget.Clear();
            }
            return spent;
        }

        // ---- the computer's intelligence services -----------------------------------------------------------------------

        public static void AiMonthly(GameState g, Nation n)
        {
            if (g.Now % 2 != (n.Tag[0] % 2)) return;
            var enemies = Q.EnemiesOf(g, n.Tag);
            var want = new List<string>();
            want.AddRange(enemies.Where(e => g.Nations[e].Major).Concat(enemies));
            if (n.Major)
                foreach (var o in g.Nations.Values.Where(o => o.Alive && o.Tag != n.Tag && o.Major && Relations.Get(g, n.Tag, o.Tag) < -20)) want.Add(o.Tag);
            want = want.Distinct().ToList();
            var agents = AgentsOf(g, n.Tag).ToList();
            int max = MaxAgents(g, n);
            double spare = n.Treasury - Math.Max(1, n.Last.Revenue - n.Last.Net) * 3;
            if ((want.Count > 0 || n.Major) && agents.Count < Math.Min(max, want.Count + 1) && spare > 0)
            {
                if (n.SpyPool.Count == 0) RefreshPool(g, n);
                int best = n.SpyPool.Select((c, i) => (c, i)).Where(x => x.c.Cost < spare * 0.2).OrderByDescending(x => x.c.Skill).Select(x => x.i).DefaultIfEmpty(-1).First();
                if (best >= 0) Recruit(g, n.Tag, best);
                n.SpyPool.Clear();
            }
            int k = 0;
            foreach (var s in AgentsOf(g, n.Tag).Where(s => s.Status == SpyStatus.Active || s.Status == SpyStatus.Expelled && s.Days <= 0).ToList())
            {
                if (s.Target == null && s.Mission != SpyMission.CounterIntel && s.Mission != SpyMission.HuntSpies)
                {
                    string t = want.Count > 0 ? want[k++ % want.Count] : null;
                    if (t == null || (s.Specialty == "counterintelligence" && k > 1)) { Deploy(g, n.Tag, s.Id, null); continue; }
                    Deploy(g, n.Tag, s.Id, t);
                    continue;
                }
                if (s.Target == null || s.Status != SpyStatus.Active || s.Position == null) continue;
                if (s.Mission != SpyMission.BuildNetwork && s.Mission != SpyMission.None) continue;
                if (s.Network < 5) continue;
                bool war = enemies.Contains(s.Target);
                SpyMission m = war
                    ? (Rand.Next(g) < 0.4 ? SpyMission.MilitaryIntel : Rand.Next(g) < 0.5 ? SpyMission.Sabotage : SpyMission.Propaganda)
                    : (Rand.Next(g) < 0.5 ? SpyMission.TechTheft : SpyMission.PoliticalIntel);
                int prov = m == SpyMission.Sabotage ? Q.Owned(g, s.Target).Where(p => p.Controller == s.Target).OrderByDescending(p => p.Ind).Select(p => p.Id).FirstOrDefault() : 0;
                if (MissionRisk(g, s, m) < 0.45) SetMission(g, n.Tag, s.Id, m, prov);
            }
        }
    }
}
