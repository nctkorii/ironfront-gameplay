using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>Runtime caches hanging off a game state (never saved).</summary>
    public sealed class SimCache
    {
        public int ModsVersion = 1;
        public readonly Dictionary<string, (int v, Mods m)> Mods = new Dictionary<string, (int, Mods)>();
        public int UnitsVersion = 1, IndexVersion;
        public Dictionary<int, List<Unit>> UnitIndex = new Dictionary<int, List<Unit>>();
        public readonly Dictionary<string, HashSet<int>> Visible = new Dictionary<string, HashSet<int>>();
        public int VisibleTurn = -1;
        /// <summary>Zones of control by nation (provinces next to its enemies' troops), for the day and units version stamped.</summary>
        public readonly Dictionary<string, (long stamp, HashSet<int> set)> Zoc = new Dictionary<string, (long, HashSet<int>)>();
        /// <summary>Each division's state when last looked at (for the development log of transitions).</summary>
        public readonly Dictionary<int, ArmyState> ArmyStates = new Dictionary<int, ArmyState>();
        /// <summary>Halt notices already given today (formation or division, and the reason), so one stop is one message.</summary>
        public readonly HashSet<string> Notices = new HashSet<string>();
        public int NoticeDay = -1;
        /// <summary>Diplomatic state (wars, alliances, access, subjects) — bumped whenever it changes; caches below follow it.</summary>
        public int DiploVersion = 1, DiploCached = -1, DiploDay = -1;
        public readonly Dictionary<(string, string), bool> Friend = new Dictionary<(string, string), bool>();
        public readonly Dictionary<(string, string), bool> War = new Dictionary<(string, string), bool>();
        public readonly Dictionary<string, HashSet<string>> Allies = new Dictionary<string, HashSet<string>>();
        public readonly Dictionary<string, HashSet<string>> Enemies = new Dictionary<string, HashSet<string>>();

        public void CheckDiplo(GameState g)
        {
            if (DiploCached == DiploVersion && DiploDay == g.Day) return;
            Friend.Clear(); War.Clear(); Allies.Clear(); Enemies.Clear();
            DiploCached = DiploVersion;
            DiploDay = g.Day;
        }
    }

    public static class Cache
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameState, SimCache> Table = new System.Runtime.CompilerServices.ConditionalWeakTable<GameState, SimCache>();
        public static SimCache Of(GameState g) => Table.GetValue(g, _ => new SimCache());
        public static void TouchMods(GameState g) => Of(g).ModsVersion++;
        public static void TouchUnits(GameState g) { var c = Of(g); c.UnitsVersion++; c.VisibleTurn = -1; }
        public static void TouchDiplo(GameState g) { var c = Of(g); c.DiploVersion++; c.VisibleTurn = -1; }
    }

    public static class Rand
    {
        public static double Next(GameState g) => Rng.Next(ref g.Rng);
        public static double Range(GameState g, double a, double b) => a + (b - a) * Next(g);
        public static T Pick<T>(GameState g, IList<T> l) => l[(int)(Next(g) * l.Count)];
        public static List<T> Shuffle<T>(GameState g, List<T> l)
        {
            for (int i = l.Count - 1; i > 0; i--)
            {
                int j = (int)(Next(g) * (i + 1));
                (l[i], l[j]) = (l[j], l[i]);
            }
            return l;
        }
    }

    public static class Relations
    {
        public static string Key(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
        public static double Get(GameState g, string a, string b) => g.Relations.TryGetValue(Key(a, b), out var v) ? v : 0;
        public static void Set(GameState g, string a, string b, double v) { if (a != b) g.Relations[Key(a, b)] = Math.Round(Math.Max(-100, Math.Min(100, v))); }
        public static void Add(GameState g, string a, string b, double d) => Set(g, a, b, Get(g, a, b) + d);

        public static string Word(double v) =>
            v >= 75 ? "Allied" : v >= 40 ? "Friendly" : v >= 10 ? "Cordial" : v > -10 ? "Neutral" : v > -40 ? "Cool" : v > -75 ? "Hostile" : "Enemies";
    }

    public static class GameLog
    {
        /// <summary>Raised for every new entry (UI notifications, tools).</summary>
        public static event Action<GameState, LogEntry> Added;

        public static void Add(GameState g, string text, LogKind kind = LogKind.Info, int prov = 0, params string[] tags)
        {
            var e = new LogEntry { Turn = g.Turn, Date = g.Date, Text = text, Kind = kind, Prov = prov, Tags = tags.Length > 0 ? new List<string>(tags) : null };
            g.Log.Add(e);
            if (g.Log.Count > 500) g.Log.RemoveRange(0, g.Log.Count - 500);
            Added?.Invoke(g, e);
        }
    }

    public static class Names
    {
        /// <summary>"a" or "an" before a word ("an autonomous dominion", "a client state").</summary>
        public static string A(string word) => !string.IsNullOrEmpty(word) && "aeiouAEIOU".IndexOf(word[0]) >= 0 ? "an" : "a";

        public static readonly Dictionary<Gov, string> GovNames = new Dictionary<Gov, string>
        {
            [Gov.AbsoluteMonarchy] = "Absolute Monarchy",
            [Gov.ConstitutionalMonarchy] = "Constitutional Monarchy",
            [Gov.Republic] = "Democratic Republic",
            [Gov.Communist] = "Communist State",
            [Gov.Fascist] = "Fascist Regime",
        };

        public static readonly string[] IdeologyNames = { "Liberal", "Conservative", "Socialist", "Nationalist" };

        public static Ideology GovIdeology(Gov g) => g switch
        {
            Gov.Republic => Ideology.Lib,
            Gov.Communist => Ideology.Soc,
            Gov.Fascist => Ideology.Nat,
            _ => Ideology.Con,
        };

        public static string Nation(GameState g, string tag) => g.Nations.TryGetValue(tag, out var n) ? n.Name : tag;
    }

    public static class ModsCalc
    {
        static readonly Dictionary<Gov, Mods> GovEffects = new Dictionary<Gov, Mods>
        {
            [Gov.AbsoluteMonarchy] = new Mods { Pp = 0.5, Research = -0.1, WarSupport = 5 },
            [Gov.ConstitutionalMonarchy] = new Mods { Gdp = 0.01 },
            [Gov.Republic] = new Mods { Gdp = 0.02, Research = 0.1 },
            [Gov.Communist] = new Mods { Industry = 0.3, Gdp = -0.03, Pp = 1, Tax = 0.4 },
            [Gov.Fascist] = new Mods { Industry = 0.2, WarSupport = 20, Pp = 1, Tax = 0.15 },
        };

        public static Mods Get(GameState g, string tag)
        {
            var c = Cache.Of(g);
            if (c.Mods.TryGetValue(tag, out var e) && e.v == c.ModsVersion) return e.m;
            var m = new Mods();
            if (g.Nations.TryGetValue(tag, out var n))
            {
                foreach (var t in n.Techs) if (TechData.ById.TryGetValue(t, out var def)) m.Add(def.Effects);
                foreach (var lawId in n.Laws.Values) if (LawData.ById.TryGetValue(lawId, out var l)) m.Add(l.Effects);
                m.Add(GovEffects[n.Gov]);
                foreach (var mod in n.Modifiers) m.Add(mod.Effects);
                m.Add(Leaders.CabinetMods(n));
                m.Add(Council.PolicyMods(n));
            }
            c.Mods[tag] = (c.ModsVersion, m);
            return m;
        }

        public static void AddModifier(GameState g, string tag, string id, string name, int months, Mods effects)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return;
            n.Modifiers.RemoveAll(x => x.Id == id);
            n.Modifiers.Add(new Modifier { Id = id, Name = name, Months = months, Effects = effects });
            Cache.TouchMods(g);
        }

        public static void RemoveModifier(GameState g, string tag, string id)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return;
            n.Modifiers.RemoveAll(x => x.Id == id);
            Cache.TouchMods(g);
        }
    }

    /// <summary>Queries about wars, alliances, units and strength.</summary>
    public static class Q
    {
        public static IEnumerable<Nation> Alive(GameState g) => g.Nations.Values.Where(n => n.Alive);

        public static List<Unit> UnitsIn(GameState g, int prov)
        {
            var c = Cache.Of(g);
            if (c.IndexVersion != c.UnitsVersion)
            {
                c.UnitIndex = new Dictionary<int, List<Unit>>();
                foreach (var u in g.Units.Values)
                {
                    if (u.Transit != null) continue;
                    if (!c.UnitIndex.TryGetValue(u.Prov, out var l)) c.UnitIndex[u.Prov] = l = new List<Unit>();
                    l.Add(u);
                }
                c.IndexVersion = c.UnitsVersion;
            }
            return c.UnitIndex.TryGetValue(prov, out var r) ? r : Empty;
        }
        static readonly List<Unit> Empty = new List<Unit>();

        public static List<Unit> UnitsOf(GameState g, string tag) => g.Units.Values.Where(u => u.Owner == tag).ToList();

        public static char SideOf(War w, string tag) => w.Attackers.Contains(tag) ? 'A' : w.Defenders.Contains(tag) ? 'D' : '\0';

        public static IEnumerable<War> WarsOf(GameState g, string tag) => g.Wars.Where(w => w.Attackers.Contains(tag) || w.Defenders.Contains(tag));

        public static bool AtWar(GameState g, string a, string b)
        {
            if (a == b || a == null || b == null) return false;
            var c = Cache.Of(g);
            c.CheckDiplo(g);
            if (c.War.TryGetValue((a, b), out bool v)) return v;
            v = AtWarRaw(g, a, b);
            c.War[(a, b)] = v;
            return v;
        }

        static bool AtWarRaw(GameState g, string a, string b)
        {
            foreach (var w in g.Wars)
            {
                char sa = SideOf(w, a);
                if (sa == '\0') continue;
                char sb = SideOf(w, b);
                if (sb != '\0' && sb != sa) return true;
            }
            return false;
        }

        public static bool IsAtWar(GameState g, string tag) => g.Wars.Any(w => w.Attackers.Contains(tag) || w.Defenders.Contains(tag));

        /// <summary>The nations at war with this one (a shared set: do not modify).</summary>
        public static HashSet<string> EnemiesOf(GameState g, string tag)
        {
            var c = Cache.Of(g);
            c.CheckDiplo(g);
            if (tag != null && c.Enemies.TryGetValue(tag, out var hit)) return hit;
            var r = EnemiesRaw(g, tag);
            if (tag != null) c.Enemies[tag] = r;
            return r;
        }

        static HashSet<string> EnemiesRaw(GameState g, string tag)
        {
            var s = new HashSet<string>();
            foreach (var w in g.Wars)
            {
                char side = SideOf(w, tag);
                if (side == '\0') continue;
                foreach (var t in side == 'A' ? w.Defenders : w.Attackers) s.Add(t);
            }
            return s;
        }

        /// <summary>The nations fighting beside this one (a shared set: do not modify).</summary>
        public static HashSet<string> WarAllies(GameState g, string tag)
        {
            var c = Cache.Of(g);
            c.CheckDiplo(g);
            if (tag != null && c.Allies.TryGetValue(tag, out var hit)) return hit;
            var r = AlliesRaw(g, tag);
            if (tag != null) c.Allies[tag] = r;
            return r;
        }

        static HashSet<string> AlliesRaw(GameState g, string tag)
        {
            var s = new HashSet<string>();
            foreach (var w in g.Wars)
            {
                char side = SideOf(w, tag);
                if (side == '\0') continue;
                foreach (var t in side == 'A' ? w.Attackers : w.Defenders) if (t != tag) s.Add(t);
            }
            return s;
        }

        public static Faction FactionOf(GameState g, string tag)
        {
            var f = g.Nations.TryGetValue(tag, out var n) ? n.Faction : null;
            return f == null ? null : g.Factions.FirstOrDefault(x => x.Id == f);
        }

        public static bool SameFaction(GameState g, string a, string b)
        {
            var fa = g.Nations.TryGetValue(a, out var na) ? na.Faction : null;
            return fa != null && g.Nations.TryGetValue(b, out var nb) && fa == nb.Faction;
        }

        /// <summary>May units of `tag` stand in provinces controlled by `other` without fighting?</summary>
        public static bool Friendly(GameState g, string tag, string other)
        {
            if (tag == other) return true;
            if (tag == null || other == null) return false;
            var c = Cache.Of(g);
            c.CheckDiplo(g);
            if (c.Friend.TryGetValue((tag, other), out bool v)) return v;
            v = FriendlyRaw(g, tag, other);
            c.Friend[(tag, other)] = v;
            return v;
        }

        static bool FriendlyRaw(GameState g, string tag, string other)
        {
            if (AtWar(g, tag, other)) return false;
            if (WarAllies(g, tag).Contains(other)) return true;
            if (SameFaction(g, tag, other) && !IsCoalition(g, tag)) return true;
            if (!g.Nations.TryGetValue(tag, out var n)) return false;
            if (n.Overlord == other || (other != null && g.Nations.TryGetValue(other, out var o) && o.Overlord == tag)) return true;
            return n.Access.Contains(other);
        }

        /// <summary>A coalition is not an alliance: members do not garrison each other's lands in peacetime.</summary>
        static bool IsCoalition(GameState g, string tag)
        {
            var f = FactionOf(g, tag);
            return f != null && f.Against != null;
        }

        /// <summary>'m' = move, 'a' = attack, '\0' = not allowed.</summary>
        public static char CanEnter(GameState g, string tag, Province p)
        {
            if (p.Dmz > g.Now && p.Owner == tag) return '\0';
            if (Friendly(g, tag, p.Controller)) return 'm';
            if (AtWar(g, tag, p.Controller)) return 'a';
            return '\0';
        }

        public static List<Unit> HostileUnitsIn(GameState g, string tag, int prov) => UnitsIn(g, prov).Where(u => AtWar(g, tag, u.Owner)).ToList();

        public static double UnitPower(Unit u)
        {
            var d = UnitData.Land[u.Type];
            return (d.Atk + d.Def) / 2 * (u.Str / 100) * (0.5 + 0.5 * Math.Max(0, u.Org) / 100);
        }

        public static double ArmyStrength(GameState g, string tag) => g.Units.Values.Where(u => u.Owner == tag).Sum(UnitPower);
        public static int DivisionCount(GameState g, string tag) => g.Units.Values.Count(u => u.Owner == tag);
        public static double MenUnderArms(GameState g, string tag) => g.Units.Values.Where(u => u.Owner == tag).Sum(u => UnitData.Land[u.Type].Men * u.Str / 100);

        public static double NavalPower(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return 0;
            var m = ModsCalc.Get(g, tag);
            double p = 0;
            foreach (var d in UnitData.Ships.Values)
            {
                if ((int)d.Type >= n.Navy.Length) continue;
                double v = n.Navy[(int)d.Type] * d.Power;
                if (d.Type == ShipType.BB) v *= 1 + m.NavalBB;
                p += v;
            }
            return p * (1 + m.Naval) * (n.GetFlag("oilShortage") > 0 ? 0.7 : 1);
        }

        public static double AirPower(GameState g, string tag)
        {
            if (!g.Nations.TryGetValue(tag, out var n)) return 0;
            var m = ModsCalc.Get(g, tag);
            double p = 0;
            foreach (var w in g.Wings.Values) if (w.Owner == tag) p += Sim.Air.Power(g, w);
            return p * (n.GetFlag("oilShortage") > 0 ? 0.7 : 1);
        }

        public static double SideNavalPower(GameState g, IEnumerable<string> tags) => tags.Sum(t => NavalPower(g, t));

        public static bool IsBlockaded(GameState g, string tag)
        {
            var enemies = EnemiesOf(g, tag);
            if (enemies.Count == 0) return false;
            if (!g.Provinces.Any(p => p != null && p.Owner == tag && p.Coastal)) return false;
            double mine = NavalPower(g, tag) + WarAllies(g, tag).Sum(t => NavalPower(g, t) * TheatreWeight(g, t, tag)) * 0.5;
            double theirs = EnemyNavalPower(g, tag, enemies);
            return theirs > 20 && theirs > mine * 1.3;
        }

        /// <summary>
        /// Share of a navy that can be brought to bear in another nation's waters: fleets are spread across
        /// home waters and distant stations, so power falls off with the distance between capitals.
        /// </summary>
        public static double TheatreWeight(GameState g, string navyOf, string near)
        {
            if (navyOf == near) return 1;
            var a = g.Nations.TryGetValue(navyOf, out var na) && na.Capital > 0 ? g.Provinces[na.Capital] : null;
            var b = g.Nations.TryGetValue(near, out var nb) && nb.Capital > 0 ? g.Provinces[nb.Capital] : null;
            if (a == null || b == null) return 0.5;
            double km = Map.Projection.Haversine(a.Lat, a.Lon, b.Lat, b.Lon);
            return Math.Max(0.3, Math.Min(1, 1.15 - km / 9000));
        }

        public static double EnemyNavalPower(GameState g, string tag, IEnumerable<string> enemies) =>
            enemies.Sum(t => NavalPower(g, t) * TheatreWeight(g, t, tag));

        public static IEnumerable<Province> Owned(GameState g, string tag)
        {
            for (int i = 1; i < g.Provinces.Length; i++) if (g.Provinces[i].Owner == tag) yield return g.Provinces[i];
        }

        public static int TotalVP(GameState g, string tag)
        {
            int v = 0;
            for (int i = 1; i < g.Provinces.Length; i++) if (g.Provinces[i].Owner == tag) v += g.Provinces[i].Vp;
            return v;
        }

        public static double CorePop(GameState g, string tag)
        {
            double s = 0;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Owner == tag && p.Cores.Contains(tag)) s += p.Pop;
            }
            return s;
        }

        public static double WrapDist(Province a, Province b)
        {
            double dx = Math.Abs(a.X - b.X);
            if (Map.Projection.Wraps && dx > Map.Projection.W / 2.0) dx = Map.Projection.W - dx;
            return Math.Sqrt(dx * dx + (a.Y - b.Y) * (a.Y - b.Y));
        }
    }
}
