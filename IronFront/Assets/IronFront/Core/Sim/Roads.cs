using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Map;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// The road and railway network. Every land link between neighbouring provinces is an edge with a road
    /// level and a railway level; armies march along edges at speeds set by the road, and may only leave the
    /// roads in a war zone.
    /// </summary>
    public static class Roads
    {
        // ---- network construction ---------------------------------------------------------------

        /// <summary>Province pairs whose link crosses a major river (from the map baker), key = MapData.PairKey.</summary>
        public static HashSet<int> RiverPairs = new HashSet<int>();

        public static void BuildIndex(GameState g)
        {
            g.RoadIndex = new Dictionary<int, int>();
            g.RoadsOf = new List<int>[g.Provinces.Length];
            for (int i = 0; i < g.RoadsOf.Length; i++) g.RoadsOf[i] = new List<int>();
            for (int i = 0; i < g.Roads.Count; i++)
            {
                var e = g.Roads[i];
                g.RoadIndex[MapData.PairKey(e.A, e.B)] = i;
                e.River = RiverPairs.Contains(MapData.PairKey(e.A, e.B));
                g.RoadsOf[e.A].Add(i);
                g.RoadsOf[e.B].Add(i);
            }
        }

        public static RoadEdge Edge(GameState g, int a, int b) =>
            g.RoadIndex.TryGetValue(MapData.PairKey(a, b), out int i) ? g.Roads[i] : null;

        static float Rough(Province a, Province b) =>
            (float)((UnitData.TerrainRough[a.Terrain] + UnitData.TerrainRough[b.Terrain]) / 2);

        static double Quality(GameState g, Province p)
        {
            double q = NationData.ByTag.TryGetValue(p.Owner, out var d) ? d.Rail : 0.2;
            if (p.Colony) q *= 0.55;
            else if (!p.Cores.Contains(p.Owner)) q *= 0.8;
            return q;
        }

        /// <summary>Lay out the 1900 network from development levels plus the historical trunk railways.</summary>
        public static void BuildInitialNetwork(GameState g)
        {
            g.Roads.Clear();
            var seen = new HashSet<int>();
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                foreach (int nb in p.Neighbors)
                {
                    int key = MapData.PairKey(i, nb);
                    if (!seen.Add(key)) continue;
                    var q = g.Provinces[nb];
                    double km = Projection.Haversine(p.Lat, p.Lon, q.Lat, q.Lon) * 1.2;
                    var e = new RoadEdge { A = Math.Min(i, nb), B = Math.Max(i, nb), Km = (float)Math.Max(20, km), Rough = Rough(p, q) };
                    double quality = Math.Min(Quality(g, p), Quality(g, q));
                    double devAvg = (p.Dev + q.Dev) / 2.0;
                    double score = devAvg * (0.5 + quality) / Math.Sqrt(e.Rough);
                    e.Road = score >= 6 ? RoadLevel.Road : score >= 1.6 ? RoadLevel.Track : RoadLevel.None;
                    // the post roads and cart tracks of the settled lands: neighbouring seats in well-peopled country are
                    // always joined by at least a track (the imperial courier roads ran to every prefecture, over the
                    // passes too); only the empty mountains, deserts and jungles go without
                    if (e.Road == RoadLevel.None && p.Pop >= 250_000 && q.Pop >= 250_000 && e.Rough <= 2.4) e.Road = RoadLevel.Track;
                    double rail = Math.Min(p.Dev, q.Dev) * quality / Math.Sqrt(e.Rough);
                    bool border = p.Owner != q.Owner;
                    if (!border || (quality >= 0.6 && Math.Min(p.Dev, q.Dev) >= 5))
                        e.Rail = rail >= 7 ? (byte)2 : rail >= 3.6 ? (byte)1 : (byte)0;
                    g.Roads.Add(e);
                }
                foreach (int st in p.Straits)
                {
                    int key = MapData.PairKey(i, st);
                    if (!seen.Add(key)) continue;
                    var q = g.Provinces[st];
                    double km = Projection.Haversine(p.Lat, p.Lon, q.Lat, q.Lon);
                    g.Roads.Add(new RoadEdge
                    {
                        A = Math.Min(i, st), B = Math.Max(i, st), Km = (float)Math.Max(20, km), Rough = 1, Ferry = true,
                        Road = p.Dev >= 2 && q.Dev >= 2 ? RoadLevel.Track : RoadLevel.None,
                    });
                }
            }
            BuildIndex(g);
            foreach (var line in RailwayData.Lines) if (line.Year == 0) LayLine(g, line);
            EnsureConnected(g);
            g.Flags["roadsBuilt"] = 1;
        }

        /// <summary>Makes sure every inhabited province has at least a dirt track to a neighbour.</summary>
        static void EnsureConnected(GameState g)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                if (g.RoadsOf[i].Any(ei => g.Roads[ei].Road > 0 || g.Roads[ei].Rail > 0)) continue;
                var p = g.Provinces[i];
                RoadEdge best = null;
                double bestScore = double.MinValue;
                foreach (int ei in g.RoadsOf[i])
                {
                    var e = g.Roads[ei];
                    if (e.Ferry) continue;
                    var q = g.Provinces[e.Other(i)];
                    double s = (q.Owner == p.Owner ? 10 : 0) + q.Pop / 1e6 - e.Km / 500.0;
                    if (s > bestScore) { bestScore = s; best = e; }
                }
                if (best != null) best.Road = RoadLevel.Track;
            }
        }

        /// <summary>Lay a railway along a sequence of waypoints (joined by shortest overland routes).</summary>
        public static bool LayLine(GameState g, RailwayData.Line line)
        {
            var ids = new List<int>();
            foreach (var name in line.Via)
            {
                var p = g.Provinces.FirstOrDefault(x => x != null && x.Name == name);
                if (p == null) return false;
                ids.Add(p.Id);
            }
            if (ids.Count == 1)
            {
                foreach (int ei in g.RoadsOf[ids[0]]) if (!g.Roads[ei].Ferry && g.Roads[ei].Rail == 0) g.Roads[ei].Rail = 1;
                return true;
            }
            for (int k = 0; k + 1 < ids.Count; k++)
            {
                var path = ShortestLandPath(g, ids[k], ids[k + 1]);
                if (path == null) continue;
                int cur = ids[k];
                foreach (int nx in path)
                {
                    var e = Edge(g, cur, nx);
                    if (e != null)
                    {
                        e.Rail = Math.Max(e.Rail, line.Double ? (byte)2 : (byte)1);
                        if (e.Road == RoadLevel.None) e.Road = RoadLevel.Track;
                    }
                    cur = nx;
                }
            }
            return true;
        }

        /// <summary>Shortest route by kilometres over land links (ignores ownership and road quality).</summary>
        public static List<int> ShortestLandPath(GameState g, int from, int to, Func<int, bool> allowed = null)
        {
            if (from == to) return new List<int>();
            var dist = new Dictionary<int, double> { [from] = 0 };
            var prev = new Dictionary<int, int>();
            var pq = new SortedSet<(double, int)> { (0, from) };
            while (pq.Count > 0)
            {
                var (d, id) = pq.Min;
                pq.Remove(pq.Min);
                if (id == to) break;
                if (d > dist[id]) continue;
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    if (e.Ferry) continue;
                    int nb = e.Other(id);
                    if (allowed != null && nb != to && !allowed(nb)) continue;
                    double nd = d + e.Km * e.Rough;
                    if (dist.TryGetValue(nb, out double old) && old <= nd) continue;
                    if (dist.ContainsKey(nb)) pq.Remove((old, nb));
                    dist[nb] = nd;
                    prev[nb] = id;
                    pq.Add((nd, nb));
                }
            }
            if (!prev.ContainsKey(to)) return null;
            var path = new List<int>();
            int c = to;
            while (c != from) { path.Add(c); c = prev[c]; }
            path.Reverse();
            return path;
        }

        /// <summary>Economic benefit of good communications (multiplies output per head).</summary>
        public static double Connectivity(GameState g, Province p)
        {
            if (g.RoadsOf == null || p.Id >= g.RoadsOf.Length) return 1;
            int best = 0;
            bool rail = false;
            foreach (int ei in g.RoadsOf[p.Id])
            {
                var e = g.Roads[ei];
                if ((int)e.Road > best) best = (int)e.Road;
                if (e.Rail > 0) rail = true;
            }
            return 0.88 + 0.03 * best + (rail ? 0.09 : 0);
        }

        // ---- movement --------------------------------------------------------------------------------

        public const double RailKmPerDay = 320, RailLoadDays = 1.5, FerryKmPerDay = 250, FerryLoadDays = 2;

        /// <summary>'r' railway, 'd' road, 'o' off-road (an assault into hostile ground), 'f' ferry, '\0' impassable.</summary>
        public static char Mode(GameState g, string tag, RoadEdge e, int from, int to, bool preferRail = true)
        {
            var dest = g.Provinces[to];
            char enter = Q.CanEnter(g, tag, dest);
            if (enter == '\0') return '\0';
            if (e.Ferry) return enter == 'm' && !Q.IsBlockaded(g, tag) ? 'f' : '\0'; // assaults across water need a naval landing
            var src = g.Provinces[from];
            if (preferRail && e.Rail > 0 && enter == 'm' && Q.Friendly(g, tag, src.Controller) && !Frontline(g, tag, from) && !Frontline(g, tag, to)
                && src.RailReady <= g.Day && dest.RailReady <= g.Day) return 'r';
            if (e.Road > 0) return 'd';
            // off the roads only in combat: an assault straight into hostile ground (marching, even in a war zone, keeps to
            // roads, railways and ferries)
            if (enter == 'a') return 'o';
            return '\0';
        }

        /// <summary>A province is a war zone for `tag` if it or a neighbour is held by an enemy.</summary>
        public static bool WarZone(GameState g, string tag, int prov)
        {
            var p = g.Provinces[prov];
            if (Q.AtWar(g, tag, p.Controller)) return true;
            foreach (int nb in p.Neighbors) if (Q.AtWar(g, tag, g.Provinces[nb].Controller)) return true;
            return false;
        }

        static bool Frontline(GameState g, string tag, int prov)
        {
            foreach (int nb in g.Provinces[prov].Neighbors) if (Q.AtWar(g, tag, g.Provinces[nb].Controller)) return true;
            return false;
        }

        /// <summary>March speed in km/day for a unit on an edge in the given mode.</summary>
        public static double Speed(GameState g, Unit u, RoadEdge e, char mode)
        {
            var d = UnitData.Land[u.Type];
            double s = d.Speed * (1 + ModsCalc.Get(g, u.Owner).Speed);
            // the weather at either end of the link (the worse counts); starved columns crawl
            var wa = (Wx)g.Provinces[e.A].Wx;
            var wb = (Wx)g.Provinces[e.B].Wx;
            bool paved = mode == 'r' || e.Road >= RoadLevel.Road;
            double wx = Math.Min(Weather.Move(wa, paved), Weather.Move(wb, paved));
            double sup = 0.75 + 0.25 * Math.Max(0, Math.Min(1, u.Supply));
            // postures: forced marches push on harder, strategic redeployment moves as fast as the roads and trains allow
            if (u.Stance == Stance.ForcedMarch && mode != 'r' && mode != 'f') s *= 1.3;
            if (u.Stance == Stance.Redeploy) s *= mode == 'r' ? 1 : 1.6;
            // a zone of control: moving between provinces both watched by enemy troops is slow and wary
            if (mode != 'r' && mode != 'f' && InZoc(g, u.Owner, e.A) && InZoc(g, u.Owner, e.B)) s *= 0.67;
            switch (mode)
            {
                case 'r': return RailKmPerDay * (wa == Wx.Blizzard || wb == Wx.Blizzard ? 0.7 : 1) * (u.Stance == Stance.Redeploy ? 1.5 : 1);
                case 'f': return FerryKmPerDay * Math.Min(Weather.Sea(wa), Weather.Sea(wb));
                case 'o': return s * (d.Motor ? 0.35 : 0.5) / e.Rough * wx * sup;
                default:
                    switch (e.Road)
                    {
                        case RoadLevel.Track: return s * (d.Motor ? 0.55 : 0.75) / Math.Sqrt(e.Rough) * wx * sup;
                        case RoadLevel.Road: return s * (d.Motor ? 1.2 : 1.0) / Math.Pow(e.Rough, 0.25) * wx * sup;
                        default: return s * (d.Motor ? 1.8 : 1.1) * wx * sup;
                    }
            }
        }

        /// <summary>Crossing a major river: bridges on the roads, fords and pontoons elsewhere.</summary>
        public static double RiverDays(RoadEdge e, char mode) => !e.River || mode == 'r' || mode == 'f' ? 0 : e.Road >= RoadLevel.Road ? 0.1 : 0.6;

        public static double EdgeDays(GameState g, Unit u, RoadEdge e, char mode, double kmDone = 0)
        {
            double extra = mode == 'r' && kmDone <= 0 ? RailLoadDays : mode == 'f' && kmDone <= 0 ? FerryLoadDays : 0;
            if (kmDone <= 0) extra += RiverDays(e, mode);
            return extra + Math.Max(0, e.Km - kmDone) / Math.Max(1, Speed(g, u, e, mode));
        }

        /// <summary>Days a battle on the way is reckoned to cost when an offensive is planned through defended provinces.</summary>
        public const double BattleDays = 8;

        // ---- zones of control ------------------------------------------------------------------------------------

        /// <summary>
        /// The provinces an enemy of <paramref name="tag"/> holds with troops, and those next to them by land (not across
        /// straits, nor over mountain passes, which troops cannot watch from the far side).
        /// </summary>
        public static HashSet<int> Zoc(GameState g, string tag)
        {
            var c = Cache.Of(g);
            long stamp = (long)g.Day * 1_000_000 + c.UnitsVersion;
            if (c.Zoc.TryGetValue(tag, out var hit) && hit.stamp == stamp) return hit.set;
            var set = new HashSet<int>();
            var enemies = Q.EnemiesOf(g, tag);
            if (enemies.Count > 0)
            {
                foreach (var u in g.Units.Values)
                {
                    if (u.Transit != null || !enemies.Contains(u.Owner)) continue;
                    set.Add(u.Prov);
                    foreach (int ei in g.RoadsOf[u.Prov])
                    {
                        var e = g.Roads[ei];
                        if (e.Ferry || e.Rough >= 2.2f) continue;
                        set.Add(e.Other(u.Prov));
                    }
                }
            }
            c.Zoc[tag] = (stamp, set);
            return set;
        }

        public static bool InZoc(GameState g, string tag, int prov) => g.RoadsOf != null && Zoc(g, tag).Contains(prov);

        /// <summary>
        /// Fastest route (in days) for a group. Hostile provinces may only be the destination — unless
        /// <paramref name="through"/> (a standing order to press on), when the route may cross enemy ground that no enemy
        /// troops hold. A route never slips from one province in the enemy's zone of control to another that we do not
        /// hold: enemy troops cannot simply be walked past.
        /// </summary>
        public static List<int> FindPath(GameState g, List<Unit> group, int from, int to, out double days, bool through = false, bool assault = false)
        {
            days = 0;
            if (from == to) return new List<int>();
            string tag = group[0].Owner;
            var zoc = Zoc(g, tag);
            var dist = new Dictionary<int, double> { [from] = 0 };
            var prev = new Dictionary<int, int>();
            var pq = new SortedSet<(double, int)> { (0, from) };
            while (pq.Count > 0)
            {
                var (d, id) = pq.Min;
                pq.Remove(pq.Min);
                if (id == to) break;
                if (d > dist[id]) continue;
                if (id != from)
                {
                    char ce = Q.CanEnter(g, tag, g.Provinces[id]);
                    // cannot pass through hostile ground (unless pressing on through enemy land: undefended, or — on an
                    // offensive — fighting through the provinces the enemy holds with troops)
                    if (ce != 'm' && !(through && ce == 'a' && (assault || Q.HostileUnitsIn(g, tag, id).Count == 0))) continue;
                }
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    int nb = e.Other(id);
                    char mode = Mode(g, tag, e, id, nb);
                    if (mode == '\0') continue;
                    if (nb != to && zoc.Contains(id) && zoc.Contains(nb) && g.Provinces[nb].Controller != tag && Q.HostileUnitsIn(g, tag, nb).Count == 0) continue;
                    double t = 0;
                    foreach (var u in group) t = Math.Max(t, EdgeDays(g, u, e, mode));
                    // a battle on the way costs time (and the route avoids it where it can)
                    if (assault && nb != to && Q.HostileUnitsIn(g, tag, nb).Count > 0) t += BattleDays;
                    double nd = d + t;
                    if (dist.TryGetValue(nb, out double old) && old <= nd) continue;
                    if (dist.ContainsKey(nb)) pq.Remove((old, nb));
                    dist[nb] = nd;
                    prev[nb] = id;
                    pq.Add((nd, nb));
                }
            }
            if (!prev.ContainsKey(to)) return null;
            days = dist[to];
            var path = new List<int>();
            int c = to;
            while (c != from) { path.Add(c); c = prev[c]; }
            path.Reverse();
            return path;
        }

        // ---- construction ------------------------------------------------------------------------------

        public sealed class RouteQuote
        {
            public List<int> Path;
            public List<int> Edges = new List<int>();
            public double Km, Cost;
            public int Months;
            public string Error;
        }

        /// <summary>Price a road (level 1–3) or railway (rail = true, level 1–2) from one province to another through our own land.</summary>
        public static RouteQuote Quote(GameState g, string tag, int from, int to, int level, bool rail)
        {
            var qte = new RouteQuote();
            bool Own(int id) => g.Provinces[id].Owner == tag && g.Provinces[id].Controller == tag;
            if (!Own(from) || !Own(to)) { qte.Error = "Both ends must be under our control"; return qte; }
            if (from == to) { qte.Error = "Choose two different provinces"; return qte; }
            qte.Path = ShortestLandPath(g, from, to, Own);
            if (qte.Path == null) { qte.Error = "No overland route through our territory"; return qte; }
            double F = Economy.Cpi(g);
            int cur = from;
            double kmPerMonth = rail ? BuildCosts.RailKmPerMonth : BuildCosts.RoadKmPerMonth[level];
            double longest = 0;
            foreach (int nx in qte.Path)
            {
                var e = Edge(g, cur, nx);
                cur = nx;
                if (e == null) continue;
                bool needed = rail ? e.Rail < level : (int)e.Road < level;
                if (!needed) continue;
                int ei = g.RoadIndex[MapData.PairKey(e.A, e.B)];
                qte.Edges.Add(ei);
                qte.Km += e.Km;
                double perKm = rail ? (level >= 2 && e.Rail >= 1 ? BuildCosts.DoubleTrackPerKm : BuildCosts.RailPerKm + (level >= 2 ? BuildCosts.DoubleTrackPerKm : 0))
                                    : BuildCosts.RoadPerKm[level];
                qte.Cost += e.Km * perKm * e.Rough * F;
                longest = Math.Max(longest, e.Km * e.Rough / kmPerMonth);
            }
            if (qte.Edges.Count == 0) { qte.Error = "This route is already built to that standard"; return qte; }
            qte.Months = (int)Math.Ceiling(Math.Max(1, longest));
            var n = g.Nations[tag];
            if (n.Treasury < qte.Cost) qte.Error = "Needs " + Fmt.Money(qte.Cost);
            return qte;
        }

        /// <summary>Length of a drawn route relative to the straight line between its ends (at least 1).</summary>
        static double Detour(float[] shape)
        {
            if (shape == null || shape.Length < 4) return 1;
            double len = 0;
            for (int i = 2; i + 1 < shape.Length; i += 2)
                len += Math.Sqrt(Math.Pow(Projection.WrapDx(shape[i - 2], shape[i]), 2) + Math.Pow(shape[i + 1] - shape[i - 1], 2));
            double straight = Math.Sqrt(Math.Pow(Projection.WrapDx(shape[0], shape[shape.Length - 2]), 2) + Math.Pow(shape[shape.Length - 1] - shape[1], 2));
            return Math.Max(1, Math.Min(3, len / Math.Max(1, straight)));
        }

        /// <summary>
        /// Price a route the player drew: the provinces it crosses in order (gaps between non-adjacent ones are joined by
        /// the shortest route through our land), each link costed by the length of its drawn curve.
        /// </summary>
        public static RouteQuote QuotePath(GameState g, string tag, List<int> provs, int level, bool rail, List<float[]> shapes, out List<float[]> edgeShapes)
        {
            var qte = new RouteQuote();
            edgeShapes = new List<float[]>();
            bool Own(int id) => id > 0 && id < g.Provinces.Length && g.Provinces[id].Owner == tag && g.Provinces[id].Controller == tag;
            var seq = new List<int>();
            foreach (int p in provs) if (seq.Count == 0 || seq[seq.Count - 1] != p) seq.Add(p);
            if (seq.Count < 2) { qte.Error = "Draw the route across at least two provinces"; return qte; }
            if (!seq.All(Own)) { qte.Error = "The route must stay within territory we control"; return qte; }
            qte.Path = new List<int>();
            var shapeOf = new List<float[]>();
            for (int k = 0; k + 1 < seq.Count; k++)
            {
                var e = Edge(g, seq[k], seq[k + 1]);
                float[] sh = shapes != null && k < shapes.Count ? shapes[k] : null;
                if (e != null && !e.Ferry) { qte.Path.Add(seq[k + 1]); shapeOf.Add(sh); continue; }
                var sub = ShortestLandPath(g, seq[k], seq[k + 1], Own);
                if (sub == null) { qte.Error = "No overland link between two of the provinces on this route"; return qte; }
                foreach (int x in sub) { qte.Path.Add(x); shapeOf.Add(null); }
            }
            double F = Economy.Cpi(g);
            double kmPerMonth = rail ? BuildCosts.RailKmPerMonth : BuildCosts.RoadKmPerMonth[level];
            double longest = 0;
            int cur = seq[0];
            for (int k = 0; k < qte.Path.Count; k++)
            {
                int nx = qte.Path[k];
                var e = Edge(g, cur, nx);
                var sh = shapeOf[k];
                // shapes run from A to B
                if (sh != null && e != null && cur != e.A) sh = Reverse(sh);
                cur = nx;
                if (e == null) continue;
                bool needed = rail ? e.Rail < level : (int)e.Road < level;
                if (!needed && sh == null) continue;
                int ei = g.RoadIndex[MapData.PairKey(e.A, e.B)];
                double km = e.Km * Detour(sh);
                qte.Edges.Add(ei);
                edgeShapes.Add(sh);
                qte.Km += km;
                double perKm = rail ? (level >= 2 && e.Rail >= 1 ? BuildCosts.DoubleTrackPerKm : BuildCosts.RailPerKm + (level >= 2 ? BuildCosts.DoubleTrackPerKm : 0))
                                    : BuildCosts.RoadPerKm[level];
                qte.Cost += km * perKm * e.Rough * F;
                longest = Math.Max(longest, km * e.Rough / kmPerMonth);
            }
            if (qte.Edges.Count == 0) { qte.Error = "This route is already built to that standard"; return qte; }
            qte.Months = (int)Math.Ceiling(Math.Max(1, longest));
            if (g.Nations[tag].Treasury < qte.Cost) qte.Error = "Needs " + Fmt.Money(qte.Cost);
            return qte;
        }

        static float[] Reverse(float[] sh)
        {
            var r = new float[sh.Length];
            for (int i = 0; i < sh.Length; i += 2) { r[i] = sh[sh.Length - 2 - i]; r[i + 1] = sh[sh.Length - 1 - i]; }
            return r;
        }

        public static bool BuildPath(GameState g, string tag, List<int> provs, int level, bool rail, List<float[]> shapes)
        {
            var q = QuotePath(g, tag, provs, level, rail, shapes, out var edgeShapes);
            if (q.Error != null) return false;
            var n = g.Nations[tag];
            n.Treasury -= q.Cost;
            for (int k = 0; k < q.Edges.Count; k++)
            {
                int ei = q.Edges[k];
                var e = g.Roads[ei];
                if (edgeShapes[k] != null) e.Shape = edgeShapes[k];
                n.RoadProjects.RemoveAll(p => p.Edge == ei && p.Rail == rail);
                n.RoadProjects.Add(new RoadProject { Edge = ei, Rail = rail, Level = level, KmTotal = e.Km * e.Rough * Detour(e.Shape) });
            }
            g.Flags["roadsDirty"] = 1;
            if (tag == g.Player)
                GameLog.Add(g, $"Surveyors mark out a new {(rail ? (level >= 2 ? "double-track railway" : "railway") : BuildCosts.RoadNames[level].ToLower())} across {provs.Distinct().Count()} provinces ({Fmt.Km(q.Km)}, {Fmt.Money(q.Cost)}).", LogKind.Econ, provs[0], tag);
            return true;
        }

        public static bool Build(GameState g, string tag, int from, int to, int level, bool rail)
        {
            var q = Quote(g, tag, from, to, level, rail);
            if (q.Error != null) return false;
            var n = g.Nations[tag];
            n.Treasury -= q.Cost;
            foreach (int ei in q.Edges)
            {
                n.RoadProjects.RemoveAll(p => p.Edge == ei && p.Rail == rail);
                n.RoadProjects.Add(new RoadProject { Edge = ei, Rail = rail, Level = level, KmTotal = g.Roads[ei].Km * g.Roads[ei].Rough });
            }
            if (tag == g.Player)
                GameLog.Add(g, $"Work begins on a {(rail ? (level >= 2 ? "double-track railway" : "railway") : BuildCosts.RoadNames[level].ToLower())} from {g.Provinces[from].Name} to {g.Provinces[to].Name} ({Fmt.Km(q.Km)}, {Fmt.Money(q.Cost)}).", LogKind.Econ, from, tag);
            return true;
        }

        public static void MonthlyProjects(GameState g, Nation n, Mods m)
        {
            if (n.RoadProjects.Count == 0) return;
            int crews = 3 + (int)(n.Last.Gdp / 2e9);
            int active = 0;
            var done = new List<RoadProject>();
            foreach (var p in n.RoadProjects)
            {
                if (active++ >= crews) break;
                var e = g.Roads[p.Edge];
                if (g.Provinces[e.A].Controller != n.Tag || g.Provinces[e.B].Controller != n.Tag) continue; // work stops under occupation
                double rate = (p.Rail ? BuildCosts.RailKmPerMonth : BuildCosts.RoadKmPerMonth[p.Level]) * (1 + m.Construction);
                p.KmDone += rate;
                if (p.KmDone >= p.KmTotal) done.Add(p);
            }
            foreach (var p in done)
            {
                var e = g.Roads[p.Edge];
                if (p.Rail) e.Rail = (byte)Math.Max(e.Rail, p.Level);
                else e.Road = (RoadLevel)Math.Max((int)e.Road, p.Level);
                n.RoadProjects.Remove(p);
                g.Flags["roadsDirty"] = 1;
            }
            if (done.Count > 0 && n.Tag == g.Player)
                GameLog.Add(g, $"{done.Count} section{(done.Count > 1 ? "s" : "")} of {(done[0].Rail ? "railway" : "road")} completed.", LogKind.Econ, g.Roads[done[0].Edge].A, n.Tag);
        }

        /// <summary>War damage: fighting in a province wrecks part of its roads and railways.</summary>
        public static void Damage(GameState g, int prov, double chance)
        {
            if (g.RoadsOf == null) return;
            foreach (int ei in g.RoadsOf[prov])
            {
                var e = g.Roads[ei];
                if (Rand.Next(g) < chance && e.Rail > 0) e.Rail--;
                else if (Rand.Next(g) < chance * 0.5 && e.Road > RoadLevel.Track) e.Road--;
            }
        }

        /// <summary>Every historical line opened before this date (a campaign that starts after 1900).</summary>
        public static void LayLinesUpTo(GameState g, GameDate date)
        {
            foreach (var line in RailwayData.Lines)
                if (line.Year > 0 && new GameDate(line.Year, Math.Max(1, line.Month)).Index <= date.Index) LayLine(g, line);
            g.Flags["roadsDirty"] = 1;
        }

        /// <summary>Historical railway openings.</summary>
        public static void CheckHistoricalLines(GameState g)
        {
            foreach (var line in RailwayData.Lines)
            {
                if (line.Year == 0 || g.Date.Y != line.Year || g.Date.M != line.Month) continue;
                if (LayLine(g, line))
                {
                    GameLog.Add(g, $"The {line.Name} opens to traffic.", LogKind.Econ);
                    g.Flags["roadsDirty"] = 1;
                }
            }
        }

        // ---- traffic statistics for the Roads view -----------------------------------------------------

        /// <summary>Routes each province's travellers and trade to its capital along the fastest network paths.</summary>
        public static void ComputeFlows(GameState g)
        {
            foreach (var e in g.Roads) { e.FlowPeople = 0; e.FlowTrade = 0; e.Wealth = 0; e.FlowMilitary = 0; }
            double F = Economy.Cpi(g);
            foreach (var n in Q.Alive(g))
            {
                if (n.Capital <= 0) continue;
                // Dijkstra from the capital over the nation's own network, by travel time
                var dist = new Dictionary<int, double> { [n.Capital] = 0 };
                var via = new Dictionary<int, int>(); // province -> edge index towards capital
                var pq = new SortedSet<(double, int)> { (0, n.Capital) };
                while (pq.Count > 0)
                {
                    var (d, id) = pq.Min;
                    pq.Remove(pq.Min);
                    if (d > dist[id]) continue;
                    foreach (int ei in g.RoadsOf[id])
                    {
                        var e = g.Roads[ei];
                        int nb = e.Other(id);
                        if (g.Provinces[nb].Owner != n.Tag) continue;
                        double speed = e.Rail > 0 ? 300 : e.Road == RoadLevel.Highway ? 60 : e.Road == RoadLevel.Road ? 30 : e.Road == RoadLevel.Track ? 18 : e.Ferry ? 200 : 6;
                        double nd = d + e.Km * e.Rough / speed;
                        if (dist.TryGetValue(nb, out double old) && old <= nd) continue;
                        if (dist.ContainsKey(nb)) pq.Remove((old, nb));
                        dist[nb] = nd;
                        via[nb] = ei;
                        pq.Add((nd, nb));
                    }
                }
                var trade = LawData.ById.TryGetValue(n.Law(LawCategory.Trade) ?? "export_focus", out var tl) ? tl.Openness : 0.2;
                foreach (var kv in via)
                {
                    var p = g.Provinces[kv.Key];
                    double people = p.Pop * 0.02 / 12; // travellers per month
                    double tradeVal = p.GdpReal * F * (0.15 + trade) / 12;
                    int cur = kv.Key;
                    int guard = 0;
                    while (cur != n.Capital && via.TryGetValue(cur, out int ei) && guard++ < 200)
                    {
                        var e = g.Roads[ei];
                        e.FlowPeople += people;
                        e.FlowTrade += tradeVal;
                        cur = e.Other(cur);
                    }
                }
            }
            foreach (var e in g.Roads)
            {
                var a = g.Provinces[e.A];
                var b = g.Provinces[e.B];
                e.Wealth = (a.Pop > 0 ? a.GdpReal / a.Pop : 0) / 2 + (b.Pop > 0 ? b.GdpReal / b.Pop : 0) / 2;
            }
            foreach (var u in g.Units.Values)
            {
                if (u.Path.Count == 0) continue;
                var e = Edge(g, u.Prov, u.Path[0]);
                if (e != null) e.FlowMilitary += UnitData.Land[u.Type].Men * u.Str / 100;
            }
        }
    }
}
