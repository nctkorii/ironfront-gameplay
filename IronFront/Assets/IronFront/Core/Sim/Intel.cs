using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>How well the player knows a province right now.</summary>
    public enum IntelLevel { Unknown, Outdated, Estimated, Confirmed }

    /// <summary>
    /// Fog of war. A nation sees its own soil and troops; at war, the ground in contact with its armies and borders;
    /// what allies agree to share; what its reconnaissance aircraft photograph, its fleets and patrol aircraft sight
    /// off the coasts, its radar detects, and its agents report. Everything else fades: troops that leave the picture
    /// are remembered where they were last seen, and that memory ages from confirmed to estimated to outdated.
    /// Foreign cities are hidden except the capitals and the great cities everyone knows; war and invasion half-reveal
    /// them (their industry and defences only estimated); only reconnaissance aircraft survey them in full.
    /// </summary>
    public static class Intel
    {
        public const double EstimateThreshold = 30, ExactThreshold = 80;
        /// <summary>Days an observation stays fresh (estimated) before it counts as outdated.</summary>
        public const int FreshDays = 5;
        /// <summary>Days a reconnaissance survey of a city stays current.</summary>
        public const int SurveyDays = 60;

        /// <summary>Kept for old saves and the monthly accounts: the intelligence service's budget levels.</summary>
        public static readonly (string label, double shareOfGdp)[] BudgetLevels =
        {
            ("None", 0), ("Modest", 0.00005), ("Substantial", 0.00015), ("Lavish", 0.0004),
        };

        public static double BudgetFor(GameState g, Nation n, int level) => Math.Max(20_000 * Economy.Cpi(g), n.Last.Gdp * BudgetLevels[Math.Max(0, Math.Min(3, level))].shareOfGdp) * (level > 0 ? 1 : 0);

        public static int BudgetLevel(GameState g, Nation n, string target)
        {
            if (!n.IntelBudget.TryGetValue(target, out double b) || b <= 0) return 0;
            for (int l = 3; l >= 1; l--) if (b >= BudgetFor(g, n, l) * 0.99) return l;
            return 1;
        }

        public static void SetBudget(GameState g, string tag, string target, int level)
        {
            var n = g.Nations[tag];
            if (level <= 0) n.IntelBudget.Remove(target);
            else n.IntelBudget[target] = BudgetFor(g, n, level);
        }

        /// <summary>Monthly: networks built by agents (see <see cref="Espionage"/>) decay without them. Returns money spent.</summary>
        public static double Monthly(GameState g, Nation n) => Espionage.Monthly(g, n);

        public static double Network(GameState g, string viewer, string target) =>
            viewer != null && target != null && g.Nations.TryGetValue(viewer, out var n) && n.Intel.TryGetValue(target, out var v) ? v : 0;

        /// <summary>Does <paramref name="owner"/> share its troop dispositions with <paramref name="viewer"/> (an ally that agreed to)?</summary>
        public static bool SharesWith(GameState g, string owner, string viewer) =>
            g.Nations.TryGetValue(owner, out var n) && n.IntelShare.Contains(viewer) && (Q.SameFaction(g, owner, viewer) || Q.WarAllies(g, owner).Contains(viewer) || n.Overlord == viewer);

        // ---- what is watched right now ---------------------------------------------------------------------------

        /// <summary>Provinces the viewer watches today (confirmed): own soil, contact at war, allies sharing, surveys and sightings.</summary>
        public static HashSet<int> Visible(GameState g, string viewer)
        {
            var c = Cache.Of(g);
            if (c.VisibleTurn != c.UnitsVersion + g.Day * 100000) { c.Visible.Clear(); c.VisibleTurn = c.UnitsVersion + g.Day * 100000; }
            if (c.Visible.TryGetValue(viewer, out var cached)) return cached;
            var vis = new HashSet<int>();
            bool war = Q.IsAtWar(g, viewer);
            var sharing = g.Nations.Values.Where(n => n.Alive && n.Tag != viewer && SharesWith(g, n.Tag, viewer)).Select(n => n.Tag).ToHashSet();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != viewer && p.Owner != viewer && !sharing.Contains(p.Controller)) continue;
                vis.Add(i);
                if (!war) continue;
                foreach (int nb in p.Neighbors) vis.Add(nb);
                foreach (int nb in p.Straits) vis.Add(nb);
            }
            foreach (var u in g.Units.Values)
            {
                if (u.Transit != null || (u.Owner != viewer && !sharing.Contains(u.Owner))) continue;
                vis.Add(u.Prov);
                // a force scouting ahead (reconnaissance posture) watches two provinces out, in war or peace
                if (u.Stance == Stance.Recon)
                {
                    foreach (int nb in g.Provinces[u.Prov].Neighbors)
                    {
                        vis.Add(nb);
                        foreach (int nb2 in g.Provinces[nb].Neighbors) vis.Add(nb2);
                    }
                    continue;
                }
                if (!war) continue;
                foreach (int nb in g.Provinces[u.Prov].Neighbors) vis.Add(nb);
            }
            foreach (var b in g.Battles) if (b.AttackerTags.Contains(viewer) || b.DefenderTags.Contains(viewer)) vis.Add(b.Prov);
            // today's sightings: reconnaissance flights, fleets off the coast
            if (viewer == g.Player)
                foreach (var kv in g.Intel)
                    if (kv.Value.Seen == g.Day && kv.Value.Source != null && kv.Value.Source != "memory") vis.Add(kv.Key);
            c.Visible[viewer] = vis;
            return vis;
        }

        /// <summary>The player's knowledge of a province.</summary>
        public static IntelLevel LevelAt(GameState g, string viewer, int prov)
        {
            if (viewer == null) return IntelLevel.Confirmed;
            if (Visible(g, viewer).Contains(prov)) return IntelLevel.Confirmed;
            var p = g.Provinces[prov];
            if (viewer == g.Player && g.Intel.TryGetValue(prov, out var rec) && rec.Seen >= 0 && g.Day - rec.Seen <= FreshDays) return IntelLevel.Estimated;
            double net = Math.Max(Network(g, viewer, p.Controller), Network(g, viewer, p.Owner));
            if (net >= EstimateThreshold) return IntelLevel.Estimated;
            if (viewer == g.Player && g.Intel.TryGetValue(prov, out rec) && rec.Seen >= 0) return IntelLevel.Outdated;
            return IntelLevel.Unknown;
        }

        /// <summary>A stable, fuzzy estimate of how many divisions stand in a province (false reports from turned agents skew it).</summary>
        public static int Estimate(GameState g, string viewer, int prov, int actual)
        {
            var p = g.Provinces[prov];
            double net = Math.Max(Network(g, viewer, p.Controller), Network(g, viewer, p.Owner));
            double err = Math.Max(0.1, 0.6 - net / 150);
            double r = Util.Rng.Hash(prov, g.Now, viewer[0] * 961 + viewer[1] * 31 + viewer[2]) * 2 - 1;
            double bias = Espionage.Deception(g, viewer, p.Controller);
            return Math.Max(actual > 0 ? 1 : 0, (int)Math.Round(actual * (1 + r * err + bias)));
        }

        /// <summary>Should the viewer's map show this division at all (exactly)?</summary>
        public static bool CanSee(GameState g, string viewer, Unit u)
        {
            if (u.Owner == viewer || SharesWith(g, u.Owner, viewer)) return true;
            if (u.Transit != null) return ConvoySighted(g, viewer, u);
            var p = g.Provinces[u.Prov];
            // foreign troops on our own soil
            if (p.Controller == viewer || p.Owner == viewer) return true;
            if (u.Battle != 0 && g.Battles.Any(b => b.Id == u.Battle && (b.DefenderTags.Contains(viewer) || b.AttackerTags.Contains(viewer)))) return true;
            return Visible(g, viewer).Contains(u.Prov);
        }

        /// <summary>A foreign convoy at sea is seen by warships and patrol aircraft nearby, or off our coasts.</summary>
        static bool ConvoySighted(GameState g, string viewer, Unit u)
        {
            var (x, y) = Naval.Position(u.Transit);
            foreach (var f in g.Fleets.Values)
                if ((f.Owner == viewer || SharesWith(g, f.Owner, viewer)) && SeaLanes.Dist(f.X, f.Y, x, y) < 300) return true;
            foreach (var w in g.Wings.Values)
                if (w.Owner == viewer && w.Mission == AirMission.NavalPatrol && w.Sorties > 0) { var (ax, ay) = Air.Area(g, w); if (SeaLanes.Dist(ax, ay, x, y) < 450) return true; }
            // coast watchers and radar
            var home = g.Provinces[u.Transit.From];
            double range = g.Nations.TryGetValue(viewer, out var vn) && vn.HasTech("radar") ? 220 : 60;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != viewer || !p.Coastal) continue;
                if (Math.Abs(p.Y - y) > 60) continue;
                var (hx, hy) = SeaLanes.Harbour(g, i);
                if (SeaLanes.Dist(hx, hy, x, y) < range) return true;
            }
            return false;
        }

        /// <summary>Can the viewer see this fleet?</summary>
        public static bool CanSeeFleet(GameState g, string viewer, Fleet f)
        {
            if (viewer == null || f.Owner == viewer || SharesWith(g, f.Owner, viewer)) return true;
            // a fleet in harbour is seen only where we see the port in full (a recent reconnaissance survey, occupation,
            // shared intelligence) or where our agents have a close network in its country; at sea it must be found
            var (hx, hy) = SeaLanes.Harbour(g, f.Base);
            if (SeaLanes.Dist(f.X, f.Y, hx, hy) < 60 && (CityVis(g, viewer, f.Base) >= 3 || Network(g, viewer, f.Owner) >= ExactThreshold)) return true;
            foreach (var o in g.Fleets.Values)
                // a squadron at sea scouts its waters; one riding at anchor sees only what lies at the harbour mouth
                if ((o.Owner == viewer || SharesWith(g, o.Owner, viewer)) && SeaLanes.Dist(o.X, o.Y, f.X, f.Y) < (o.Mission == FleetMission.Port ? 60 : Math.Max(250, o.Radius * 0.8))) return true;
            if (Air.PatrolSpotting(g, viewer, f.X, f.Y) > 0) return true;
            double range = g.Nations.TryGetValue(viewer, out var vn) && vn.HasTech("radar") ? 250 : 80;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p.Controller != viewer || !p.Coastal || Math.Abs(p.Y - f.Y) > 80) continue;
                var (px, py) = SeaLanes.Harbour(g, i);
                if (SeaLanes.Dist(px, py, f.X, f.Y) < (Structures.HasRadar(g, p, viewer) ? 400 : range)) return true;
            }
            return false;
        }

        public static bool CanSeeWing(GameState g, string viewer, AirWing w)
        {
            if (viewer == null || w.Owner == viewer || SharesWith(g, w.Owner, viewer)) return true;
            if (w.Sorties > 0)
            {
                var (x, y) = Air.Area(g, w);
                int prov = w.Target;
                if (prov > 0 && Visible(g, viewer).Contains(prov)) return true;
                if (g.Nations.TryGetValue(viewer, out var vn) && vn.HasTech("radar"))
                    for (int i = 1; i < g.Provinces.Length; i++)
                    {
                        var p = g.Provinces[i];
                        if (p.Controller == viewer && SeaLanes.PointKm(p.X, p.Y, x, y) < 250) return true;
                    }
            }
            // an airfield we have surveyed or can see shows its wings
            return Visible(g, viewer).Contains(w.Base) && CityVis(g, viewer, w.Base) >= 2;
        }

        // ---- memory -----------------------------------------------------------------------------------------------

        static ProvIntel Rec(GameState g, int prov)
        {
            if (!g.Intel.TryGetValue(prov, out var r)) g.Intel[prov] = r = new ProvIntel();
            return r;
        }

        static void Snapshot(GameState g, int prov, string source)
        {
            var r = Rec(g, prov);
            r.Seen = g.Day;
            r.Source = source;
            r.Troops.Clear();
            foreach (var grp in Q.UnitsIn(g, prov).Where(u => u.Owner != g.Player).GroupBy(u => u.Owner))
            {
                var l = grp.ToList();
                var dom = l.GroupBy(u => u.Type).OrderByDescending(x => x.Count()).First().Key;
                r.Troops.Add(new GhostStack { Owner = grp.Key, Count = l.Count, Type = UnitData.Land[dom].Id, Str = Math.Round(l.Average(u => u.Str)), Name = l.Count == 1 ? l[0].Name : null });
            }
            var p = g.Provinces[prov];
            // what could be seen of the city from outside (or better, by a survey)
            if (CityVis(g, g.Player, prov) >= 2 || source == "recon")
            {
                r.Fort = p.Fort; r.Port = p.Port; r.Airfield = p.Airfield;
                if (source == "recon" || source == "own" || source == "occupation" || source == "ally") r.Ind = p.Ind;
            }
        }

        /// <summary>A reconnaissance flight or patrol surveys everything within a radius of a point.</summary>
        public static void Survey(GameState g, string tag, (float x, float y) at, double km, string source, bool coastOnly = false)
        {
            if (tag != g.Player) return;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (coastOnly && !p.Coastal) continue;
                if (Math.Abs(p.Y - at.y) > km / 5) continue;
                if (SeaLanes.PointKm(p.X, p.Y, at.x, at.y) > km) continue;
                Snapshot(g, i, source);
                if (source == "recon") Rec(g, i).Surveyed = g.Day;
            }
            Cache.Of(g).VisibleTurn = -1;
        }

        /// <summary>A day of intelligence for the player: record what is watched, and let the rest age.</summary>
        public static void Day(GameState g)
        {
            string me = g.Player;
            if (me == null || !g.Nations.TryGetValue(me, out var n) || !n.Alive) return;
            // fleets on patrol watch the coasts they steam past
            foreach (var f in g.Fleets.Values)
            {
                if (f.Owner != me || f.Mission == FleetMission.Port) continue;
                for (int i = 1; i < g.Provinces.Length; i++)
                {
                    var p = g.Provinces[i];
                    if (!p.Coastal || Math.Abs(p.Y - f.Y) > 30) continue;
                    var (hx, hy) = SeaLanes.Harbour(g, i);
                    if (SeaLanes.Dist(hx, hy, f.X, f.Y) < 120) Snapshot(g, i, "naval");
                }
            }
            var vis = Visible(g, me);
            foreach (int prov in vis)
            {
                var p = g.Provinces[prov];
                string src = p.Controller == me || p.Owner == me ? (p.Owner == me ? "own" : "occupation") : SharesWithAny(g, me, p.Controller) ? "ally" : "contact";
                // only keep records where there is something to remember
                if (src == "own" && Q.UnitsIn(g, prov).All(u => u.Owner == me)) { if (g.Intel.TryGetValue(prov, out var r0)) { r0.Seen = g.Day; r0.Troops.Clear(); r0.Source = src; } continue; }
                Snapshot(g, prov, src);
            }
            // records of provinces no longer watched stay as they were (the age tells)
            if (g.Day % 30 == 0)
                foreach (var k in g.Intel.Where(kv => kv.Value.Troops.Count == 0 && kv.Value.Surveyed < 0 && g.Day - kv.Value.Seen > 365).Select(kv => kv.Key).ToList()) g.Intel.Remove(k);
        }

        static bool SharesWithAny(GameState g, string viewer, string owner) => owner != null && SharesWith(g, owner, viewer);

        // ---- cities -----------------------------------------------------------------------------------------------

        /// <summary>A capital or one of the world's great cities: known to everyone.</summary>
        public static bool Famous(GameState g, Province p) =>
            p.Vp >= 8 || (g.Nations.TryGetValue(p.Owner, out var n) && n.Capital == p.Id) || p.Pop >= 1.5e6;

        /// <summary>
        /// How much the viewer knows of a province's city: 0 hidden, 1 name and silhouette only (capitals and great
        /// cities), 2 half-revealed (at war or in contact: size and defences estimated), 3 full (own, shared, occupied
        /// or recently surveyed by reconnaissance aircraft).
        /// </summary>
        public static int CityVis(GameState g, string viewer, int prov)
        {
            if (viewer == null) return 3;
            var p = g.Provinces[prov];
            if (p.Owner == viewer || p.Controller == viewer) return 3;
            if (SharesWith(g, p.Owner, viewer) || (g.Nations.TryGetValue(p.Owner, out var o) && o.Overlord == viewer)) return 3;
            if (viewer == g.Player && g.Intel.TryGetValue(prov, out var r) && r.Surveyed >= 0 && g.Day - r.Surveyed <= SurveyDays) return 3;
            bool contact = Visible(g, viewer).Contains(prov);
            if (contact && (Q.AtWar(g, viewer, p.Controller) || Q.SameFaction(g, viewer, p.Owner) || Q.WarAllies(g, viewer).Contains(p.Owner))) return 2;
            if (Famous(g, p)) return 1;
            // our own agents in the country report on its main towns
            if (Network(g, viewer, p.Owner) >= ExactThreshold && p.Vp >= 3) return 2;
            return 0;
        }
    }
}
