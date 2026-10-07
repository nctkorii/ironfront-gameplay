using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Cabinets, generals and elections. Every nation has a head of government and five ministers or chiefs, each
    /// with a trait; democracies choose their head (and the party the ministers come from) at the ballot box on their
    /// own calendars, while other regimes appoint. Generals are hired and given command of a division, lending their
    /// skill to every division fighting beside it.
    /// </summary>
    public static class Leaders
    {
        public const double AppointHeadPp = 100, AppointMinisterPp = 40, HireGeneralPp = 25;

        public static LeaderDef Get(string id)
        {
            if (id == null) return null;
            LeaderData.Load();
            if (LeaderData.ById.TryGetValue(id, out var d)) return d;
            if (id.StartsWith("gen:"))
            {
                var f = id.Split(':');
                if (f.Length == 5 && int.TryParse(f[3], out int era) && int.TryParse(f[4], out int party))
                    return LeaderData.Generated(f[1], f[2], 1896 + era * 8, (Ideology)party);
            }
            return null;
        }

        public static Mods TraitMods(string trait) => trait switch
        {
            "statesman" => new Mods { Pp = 0.5, Stability = 5 },
            "reformer" => new Mods { Gdp = 0.02, Stability = 3, Research = 0.05 },
            "war_leader" => new Mods { WarSupport = 10, Atk = 0.03 },
            "populist" => new Mods { Stability = 5, WarSupport = 5, Tax = -0.05 },
            "technocrat" => new Mods { Industry = 0.05, Research = 0.05 },
            "autocrat" => new Mods { Stability = 8, Pp = 0.5, Gdp = -0.01 },
            "revolutionary" => new Mods { Industry = 0.08, Stability = -3, Pp = 0.5 },
            "caretaker" => new Mods { Stability = 2 },
            "appeaser" => new Mods { WarSupport = -10, Stability = 3 },
            "diplomat" => new Mods { Pp = 0.3 },
            "hawk" => new Mods { WarSupport = 5 },
            "dove" => new Mods { WarSupport = -3, Pp = 0.2, Stability = 2 },
            "financier" => new Mods { Tax = 0.06 },
            "industrialist" => new Mods { Industry = 0.08 },
            "planner" => new Mods { Industry = 0.1, Gdp = -0.01 },
            "economist" => new Mods { Gdp = 0.02, Tax = 0.03 },
            "policeman" => new Mods { Stability = 5 },
            "police_state" => new Mods { Stability = 8, WarSupport = 3, Research = -0.05 },
            "liberal" => new Mods { Stability = 2, Research = 0.03 },
            "offensive" => new Mods { Atk = 0.05 },
            "defensive" => new Mods { Def = 0.05, Entrench = 0.05 },
            "mobile" => new Mods { Speed = 0.1, AtkTank = 0.05 },
            "organiser" => new Mods { Manpower = 0.1, Def = 0.02 },
            "cavalry" => new Mods { AtkCav = 0.1 },
            "sea_power" => new Mods { Naval = 0.1, NavalBB = 0.05 },
            "submarine" => new Mods { Naval = 0.05 },
            "carrier" => new Mods { Naval = 0.08 },
            _ => new Mods(),
        };

        /// <summary>The cabinet's combined effect (added to the nation's modifiers).</summary>
        public static Mods CabinetMods(Nation n)
        {
            var m = new Mods();
            foreach (var id in n.Cabinet.Values) { var d = Get(id); if (d != null) m.Add(TraitMods(d.Trait)); }
            return m;
        }

        // ---- government type -----------------------------------------------------------------------------

        static readonly HashSet<string> Appointed = new HashSet<string>
        {
            "JAP", "AUH", "OTT", "CHI", "RUS", "PER", "SIA", "ETH", "AFG", "NEP", "SAU", "YEM", "ARA", "MON", "KOR", "MOR", "EGY", "OMA", "TIB", "IRQ",
            // China's parties, cliques and client regimes: none of them answered to a ballot box before 1947
            "KMT", "CCP", "ANH", "ZHI", "FNG", "SHX", "GXI", "YUN", "SZC", "GMJ", "MAC", "XNJ", "MAN", "MNG", "RNG", "ETR", "TUV",
            "PHI", "BHU", "VNM", "NKO", "SKO", "BRM", "INS",
        };

        /// <summary>A government answerable to elections (the head and governing party come from the ballot box).</summary>
        public static bool IsDemocracy(GameState g, Nation n) =>
            (n.Gov == Gov.Republic || n.Gov == Gov.ConstitutionalMonarchy) && !Appointed.Contains(n.Tag) && !(n.Tag == "GER" && n.Gov != Gov.Republic);

        static Ideology? RegimeParty(Nation n) => n.Gov switch
        {
            Gov.Fascist => Ideology.Nat,
            Gov.Communist => Ideology.Soc,
            _ => (Ideology?)null,
        };

        // ---- elections ---------------------------------------------------------------------------------------

        /// <summary>Historical general-election results (the winning side), used to steer the historical AI.</summary>
        static readonly Dictionary<string, Dictionary<int, Ideology>> History = new Dictionary<string, Dictionary<int, Ideology>>
        {
            ["USA"] = new Dictionary<int, Ideology>
            {
                [1900] = Ideology.Con, [1904] = Ideology.Con, [1908] = Ideology.Con, [1912] = Ideology.Lib, [1916] = Ideology.Lib, [1920] = Ideology.Con,
                [1924] = Ideology.Con, [1928] = Ideology.Con, [1932] = Ideology.Lib, [1936] = Ideology.Lib, [1940] = Ideology.Lib, [1944] = Ideology.Lib,
            },
            ["GBR"] = new Dictionary<int, Ideology>
            {
                [1900] = Ideology.Con, [1906] = Ideology.Lib, [1910] = Ideology.Lib, [1918] = Ideology.Con, [1922] = Ideology.Con, [1923] = Ideology.Con,
                [1924] = Ideology.Con, [1929] = Ideology.Soc, [1931] = Ideology.Con, [1935] = Ideology.Con, [1945] = Ideology.Soc,
            },
            ["FRA"] = new Dictionary<int, Ideology>
            {
                [1902] = Ideology.Lib, [1906] = Ideology.Lib, [1910] = Ideology.Lib, [1914] = Ideology.Lib, [1919] = Ideology.Con, [1924] = Ideology.Lib,
                [1928] = Ideology.Con, [1932] = Ideology.Lib, [1936] = Ideology.Soc,
            },
            ["GER"] = new Dictionary<int, Ideology> { [1919] = Ideology.Soc, [1920] = Ideology.Soc, [1924] = Ideology.Con, [1928] = Ideology.Soc, [1930] = Ideology.Con },
        };

        /// <summary>Historical dates of British general elections (a Parliament could sit up to seven, later five, years).</summary>
        static readonly (int y, int m)[] BritishElections =
        {
            (1900, 10), (1906, 1), (1910, 1), (1910, 12), (1918, 12), (1922, 11), (1923, 12), (1924, 10), (1929, 5), (1931, 10), (1935, 11), (1945, 7),
        };

        static int MonthIndex(int y, int m) => (y - 1900) * 12 + (m - 1);

        /// <summary>When the next election falls due after <paramref name="now"/>.</summary>
        public static int NextElectionAfter(GameState g, Nation n, int now)
        {
            int y = 1900 + now / 12;
            switch (n.Tag)
            {
                case "USA":
                {
                    int ey = y + (4 - y % 4) % 4;
                    int idx = MonthIndex(ey, 11);
                    return idx > now ? idx : MonthIndex(ey + 4, 11);
                }
                case "GBR":
                    if (g.HistoricalAI) foreach (var (by, bm) in BritishElections) { int i = MonthIndex(by, bm); if (i > now) return i; }
                    return now + 60;
                case "FRA":
                {
                    int ey = y + (4 - (y - 1902) % 4 + 4) % 4;
                    int idx = MonthIndex(ey, 5);
                    return idx > now ? idx : MonthIndex(ey + 4, 5);
                }
            }
            int h = Math.Abs(Turns.TagSeed(n.Tag)) % 12;
            return now + 48 - (now % 12) + h;
        }

        static LeaderDef Pick(GameState g, string tag, string office, int year, Func<LeaderDef, bool> ok)
        {
            LeaderData.Load();
            return LeaderData.All.Where(d => d.Tag == tag && d.Office == office && d.From <= year && year <= d.To && ok(d))
                .OrderByDescending(d => d.From).FirstOrDefault();
        }

        static LeaderDef Choose(GameState g, Nation n, string office, int year, Ideology? party)
        {
            bool dem = IsDemocracy(g, n);
            var regime = RegimeParty(n);
            LeaderDef d;
            if (office == "head")
            {
                var want = dem ? party : regime;
                d = Pick(g, n.Tag, office, year, x => want == null || x.Party == want);
                if (d == null && !dem && regime == null) d = Pick(g, n.Tag, office, year, x => x.Party != Ideology.Soc && x.Party != Ideology.Nat || n.Gov == Gov.AbsoluteMonarchy);
                return d ?? LeaderData.Generated(n.Tag, office, year, want ?? n.Ruling);
            }
            var need = dem ? party : regime;
            d = Pick(g, n.Tag, office, year, x => x.Party == null || need == null || x.Party == need);
            return d ?? LeaderData.Generated(n.Tag, office, year, need ?? n.Ruling);
        }

        /// <summary>Seat the 1900 governments: incumbents from the roster, generated officials elsewhere.</summary>
        public static void Init(GameState g)
        {
            LeaderData.Load();
            int year = g.Date.Y;
            foreach (var n in g.Nations.Values)
            {
                var head = Pick(g, n.Tag, "head", year, x => true);
                if (head?.Party != null) n.Ruling = head.Party.Value;
                else n.Ruling = RegimeParty(n) ?? (Ideology)Array.IndexOf(n.Pop, n.Pop.Max());
                n.Cabinet.Clear();
                foreach (var office in LeaderData.Offices) n.Cabinet[office] = (office == "head" && head != null ? head : Choose(g, n, office, year, n.Ruling)).Id;
                n.NextElection = IsDemocracy(g, n) ? NextElectionAfter(g, n, g.Now) : 0;
            }
        }

        /// <summary>Retirements and deaths, regime changes, elections, and the generals' careers.</summary>
        public static void Monthly(GameState g)
        {
            LeaderData.Load();
            int year = g.Date.Y;
            foreach (var n in Q.Alive(g).ToList())
            {
                bool dem = IsDemocracy(g, n);
                var regime = RegimeParty(n);
                if (regime != null) n.Ruling = regime.Value;
                // elections
                if (!dem) n.NextElection = 0;
                else if (n.NextElection <= 0) n.NextElection = NextElectionAfter(g, n, g.Now);
                else if (g.Now >= n.NextElection)
                {
                    if (n.Tag != "USA" && Q.WarsOf(g, n.Tag).Any(w => w.Total))
                    {
                        // a wartime coalition postpones the vote
                        n.NextElection = g.Now + 12;
                        if (n.Tag == g.Player) GameLog.Add(g, "Parliament extends its term: no general election while the nation fights for its life.", LogKind.Info, 0, n.Tag);
                    }
                    else HoldElection(g, n);
                }
                // office-holders who retire, die or no longer fit the regime
                foreach (var office in LeaderData.Offices)
                {
                    n.Cabinet.TryGetValue(office, out var id);
                    var d = Get(id);
                    bool partisan = office != "army" && office != "navy";
                    bool fits = d != null && year <= d.To;
                    if (fits && office == "head" && regime != null && d.Party != regime) fits = false;          // a new regime installs its own leader
                    if (fits && dem && partisan && d.Party != null && d.Party != n.Ruling) fits = false;      // the governing party fills the cabinet
                    if (fits) continue;
                    var next = Choose(g, n, office, year, n.Ruling);
                    if (next.Id == id) continue;
                    n.Cabinet[office] = next.Id;
                    Cache.TouchMods(g);
                    if (n.Tag == g.Player && d != null)
                        GameLog.Add(g, $"{d.Name} leaves office; {next.Name} becomes {LeaderData.OfficeNames[office]}.", LogKind.Info, 0, n.Tag);
                }
                // generals retire
                foreach (var gid in n.Generals.ToList())
                {
                    var d = Get(gid);
                    if (d != null && year <= d.To) continue;
                    n.Generals.Remove(gid);
                    foreach (var u in g.Units.Values) if (u.General == gid) u.General = null;
                    if (n.Tag == g.Player && d != null) GameLog.Add(g, $"General {d.Name} retires from active command.", LogKind.Info, 0, n.Tag);
                }
            }
        }

        static void HoldElection(GameState g, Nation n)
        {
            var share = new double[4];
            for (int i = 0; i < 4; i++) share[i] = Math.Max(0, n.Pop[i]);
            share[(int)n.Ruling] += (n.Stability - 50) / 4 - n.WarExhaustion / 10;
            int year = g.Date.Y;
            if (g.HistoricalAI && History.TryGetValue(n.Tag, out var h) && h.TryGetValue(year, out var hist)) share[(int)hist] += 15;
            for (int i = 0; i < 4; i++) share[i] = Math.Max(0.5, share[i] + Rand.Range(g, -4, 4));
            // parties outside the democratic mainstream need a mass movement to win outright
            share[(int)Ideology.Nat] *= 0.8;
            double total = share.Sum();
            int win = Array.IndexOf(share, share.Max());
            var old = n.Ruling;
            n.Ruling = (Ideology)win;
            var head = Choose(g, n, "head", year, n.Ruling);
            n.Cabinet.TryGetValue("head", out var oldHead);
            n.Cabinet["head"] = head.Id;
            foreach (var office in LeaderData.Offices)
            {
                if (office == "head") continue;
                var d = Get(n.Cabinet.TryGetValue(office, out var id) ? id : null);
                if (d != null && (d.Party == null || d.Party == n.Ruling) && year <= d.To) continue;
                n.Cabinet[office] = Choose(g, n, office, year, n.Ruling).Id;
            }
            n.NextElection = NextElectionAfter(g, n, g.Now);
            n.Stability = Math.Min(100, n.Stability + (old == n.Ruling ? 2 : 4));
            Cache.TouchMods(g);
            string party = LeaderData.PartyNames[win];
            string pct = Math.Round(share[win] / total * 100) + "%";
            string title = n.Tag == "USA" ? $"Presidential Election of {year}" : $"General Election of {year}";
            string text = old == n.Ruling
                ? $"The {party}s are returned to power with {pct} of the vote. {head.Name} leads the government."
                : $"The {party}s sweep to power with {pct} of the vote. {head.Name} forms a new government.";
            if (n.Major || n.Tag == g.Player) GameLog.Add(g, $"{n.Name}: {title.ToLower()} — {text}", LogKind.Diplo, 0, n.Tag);
            if (n.Tag == g.Player)
                g.Pending.Add(new Pending
                {
                    Id = g.NextPendingId++, Kind = PendingKind.Election, Title = title, Pic = "politics", Desc = text, Subject = n.Tag,
                    Options = { new PendingOption { Label = "The people have spoken" } },
                });
        }

        public static void ResolveElectionNotice(GameState g, Pending p, int option) { }

        // ---- appointments -----------------------------------------------------------------------------------

        /// <summary>Flag officers available to command our fleets: the navy's own men, one or two more than there are fleets.</summary>
        public static List<LeaderDef> Admirals(GameState g, string tag) =>
            Candidates(g, tag, "navy", Math.Max(2, Math.Min(12, g.Fleets.Values.Count(f => f.Owner == tag) + 2)));

        /// <summary>Give a fleet an admiral (null relieves him); an admiral commands one fleet at a time.</summary>
        public static string AssignAdmiral(GameState g, string tag, int fleetId, string id)
        {
            if (!g.Fleets.TryGetValue(fleetId, out var f) || f.Owner != tag) return "No such fleet";
            if (string.IsNullOrEmpty(id)) { f.Admiral = null; return null; }
            if (!Admirals(g, tag).Any(c => c.Id == id)) return "Not available";
            foreach (var o in g.Fleets.Values) if (o.Owner == tag && o.Admiral == id) o.Admiral = null;
            f.Admiral = id;
            if (tag == g.Player) GameLog.Add(g, $"Admiral {Get(id)?.Name} takes command of the {f.Name}.", LogKind.Info, 0, tag);
            return null;
        }

        public static List<LeaderDef> Candidates(GameState g, string tag, string office, int needOverride = 0)
        {
            LeaderData.Load();
            var n = g.Nations[tag];
            int year = g.Date.Y;
            bool dem = IsDemocracy(g, n);
            var regime = RegimeParty(n);
            var list = LeaderData.All.Where(d => d.Tag == tag && d.Office == office && d.From <= year && year <= d.To).ToList();
            if (office != "general")
            {
                if (dem) list = list.Where(d => d.Party == null || d.Party == n.Ruling).ToList();
                else if (regime != null) list = list.Where(d => d.Party == null || d.Party == regime).ToList();
            }
            int need = needOverride > 0 ? needOverride : office == "general" ? Math.Max(3, Math.Min(60, MaxGenerals(g, tag) + 4)) : 2;
            if (list.Count < need)
            {
                // fill out with generated officers and officials
                var parties = office == "general" || office == "army" || office == "navy" ? new[] { n.Ruling } : new[] { n.Ruling, regime ?? n.Ruling };
                for (int k = 0; k < need * 2 && list.Count < need + (office == "general" ? n.Generals.Count : 0); k++)
                {
                    var d = LeaderData.Generated(tag + (k > 0 ? k.ToString() : ""), office, year, parties[k % parties.Length]);
                    d.Tag = tag;
                    d.Id = "gen:" + tag + (k > 0 ? k.ToString() : "") + ":" + office + ":" + ((year - 1896) / 8) + ":" + (int)parties[k % parties.Length];
                    if (!list.Any(x => x.Name == d.Name)) list.Add(d);
                }
            }
            return list;
        }

        public static string CanAppoint(GameState g, string tag, string office, string id)
        {
            var n = g.Nations[tag];
            if (office == "head" && IsDemocracy(g, n)) return "In a democracy the voters choose the head of government";
            var d = Get(id);
            if (d == null || !Candidates(g, tag, office).Any(c => c.Id == id)) return "Not available";
            if (n.Cabinet.TryGetValue(office, out var cur) && cur == id) return "Already in office";
            double cost = office == "head" ? AppointHeadPp : AppointMinisterPp;
            if (n.Pp < cost) return $"Needs {cost} political power";
            return null;
        }

        public static string Appoint(GameState g, string tag, string office, string id)
        {
            var err = CanAppoint(g, tag, office, id);
            if (err != null) return err;
            var n = g.Nations[tag];
            n.Pp -= office == "head" ? AppointHeadPp : AppointMinisterPp;
            n.Cabinet[office] = id;
            Cache.TouchMods(g);
            if (tag == g.Player) GameLog.Add(g, $"{Get(id).Name} is appointed {LeaderData.OfficeNames[office]}.", LogKind.Info, 0, tag);
            return null;
        }

        /// <summary>Generals on active command: enough to staff the corps, armies and army groups.</summary>
        public static int MaxGenerals(GameState g, string tag) => 3 + Q.DivisionCount(g, tag) / 5 + g.Formations.Values.Count(f => f.Owner == tag && f.Level != FormationLevel.Corps);

        public static string HireGeneral(GameState g, string tag, string id)
        {
            var n = g.Nations[tag];
            if (n.Generals.Contains(id)) return "Already on active command";
            if (!Candidates(g, tag, "general").Any(c => c.Id == id)) return "Not available";
            if (n.Generals.Count >= MaxGenerals(g, tag)) return "No formation needs another general (raise more divisions or armies)";
            if (n.Pp < HireGeneralPp) return $"Needs {HireGeneralPp} political power";
            n.Pp -= HireGeneralPp;
            n.Generals.Add(id);
            return null;
        }

        public static void DismissGeneral(GameState g, string tag, string id)
        {
            var n = g.Nations[tag];
            n.Generals.Remove(id);
            foreach (var u in g.Units.Values) if (u.Owner == tag && u.General == id) u.General = null;
            foreach (var f in g.Formations.Values) if (f.Owner == tag) f.Commanders.Remove(id);
        }

        public static string AssignGeneral(GameState g, string tag, string id, int unitId)
        {
            var n = g.Nations[tag];
            if (id != null && !n.Generals.Contains(id)) return "Hire the general first";
            if (!g.Units.TryGetValue(unitId, out var u) || u.Owner != tag) return "No such division";
            // generals command formations: give the division's corps (raising one if need be) this general
            var f = Formations.Get(g, u.Formation) ?? Formations.Merge(g, new List<Unit> { u }, 0);
            if (id == null) { f.Commanders.Clear(); return null; }
            var err = Formations.AddCommander(g, tag, f.Id, id);
            if (err != null) return err;
            Formations.Appoint(g, f.Id, id);
            return null;
        }

        /// <summary>A general's bonus to a division (through its chain of command).</summary>
        public static double CommandBonus(GameState g, Unit u, bool attacking) => Formations.CommandBonus(g, u, attacking);

        static double OldCommandBonus(GameState g, Unit u, bool attacking)
        {
            string gid = u.General;
            if (gid == null)
                foreach (var o in Q.UnitsIn(g, u.Prov))
                    if (o.Owner == u.Owner && o.General != null) { gid = o.General; break; }
            var d = Get(gid);
            if (d == null) return 0;
            double b = d.Skill * 0.03;
            switch (d.Trait)
            {
                case "offensive": if (attacking) b += 0.05; break;
                case "defensive": if (!attacking) b += 0.05; break;
                case "armour": if (u.Type == UnitType.Tank || u.Type == UnitType.Mot) b += 0.06; break;
                case "cavalry": if (u.Type == UnitType.Cav) b += 0.06; break;
                case "siege": if (attacking && u.Type == UnitType.Art) b += 0.06; break;
                case "infantry": if (u.Type == UnitType.Inf) b += 0.03; break;
                case "mobile": if (attacking) b += 0.03; break;
            }
            return b;
        }

        /// <summary>
        /// The generals of 1900 take their commands: every army and army group gets a commander, and the largest corps
        /// too (the historical names first, then officers of the period).
        /// </summary>
        public static void InitGenerals(GameState g)
        {
            foreach (var n in Q.Alive(g).ToList())
            {
                var forms = g.Formations.Values.Where(f => f.Owner == n.Tag)
                    .OrderByDescending(f => (int)f.Level * 100 + Formations.AllDivisions(g, f.Id).Count).ToList();
                if (forms.Count == 0) continue;
                int armies = forms.Count(f => f.Level != FormationLevel.Corps);
                int want = Math.Min(forms.Count, armies + (n.Major ? Math.Max(2, (forms.Count - armies) / 2) : 1));
                var cands = Candidates(g, n.Tag, "general").Where(c => !n.Generals.Contains(c.Id)).OrderByDescending(c => c.Skill).ToList();
                for (int i = 0; i < want && i < cands.Count; i++)
                {
                    n.Generals.Add(cands[i].Id);
                    Formations.AddCommander(g, n.Tag, forms[i].Id, cands[i].Id);
                }
            }
        }

        /// <summary>Computer nations hire generals when war threatens and give them the largest stacks.</summary>
        public static void AiMonthly(GameState g, Nation n)
        {
            bool war = Q.IsAtWar(g, n.Tag);
            int forms = g.Formations.Values.Count(f => f.Owner == n.Tag);
            int armies = g.Formations.Values.Count(f => f.Owner == n.Tag && f.Level != FormationLevel.Corps);
            int want = Math.Min(MaxGenerals(g, n.Tag), war ? 2 + armies + forms / 3 : Math.Max(1, armies));
            for (int k = 0; k < 2 && n.Generals.Count < want && n.Pp >= HireGeneralPp + 20; k++)
            {
                var best = Candidates(g, n.Tag, "general").Where(c => !n.Generals.Contains(c.Id)).OrderByDescending(c => c.Skill).FirstOrDefault();
                if (best == null || HireGeneral(g, n.Tag, best.Id) != null) break;
            }
            var free = n.Generals.Where(id => Formations.StaffOf(g, id) == null).ToList();
            if (free.Count == 0) return;
            // the highest formations and the biggest corps get commanders first
            var need = g.Formations.Values.Where(f => f.Owner == n.Tag && f.Commanders.Count == 0)
                .OrderByDescending(f => (int)f.Level * 100 + Formations.AllDivisions(g, f.Id).Count).ToList();
            for (int i = 0; i < free.Count && i < need.Count; i++) Formations.AddCommander(g, n.Tag, need[i].Id, free[i]);
        }
    }
}
