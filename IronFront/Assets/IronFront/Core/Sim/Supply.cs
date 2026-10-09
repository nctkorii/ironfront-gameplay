using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Logistics. Supply flows from the capital, the great railway junctions and the ports along the roads and railways
    /// of friendly territory; the further (in days of hauling) and the busier the line, the less arrives. Every division
    /// draws on the province it stands in: well-supplied troops recover their cohesion and strength, fight at full power
    /// and march at full speed; starved ones wither. Encircled armies live off the land — briefly.
    /// Organisation (cohesion) falls in battle, on forced marches and without supply, and recovers at rest.
    /// </summary>
    public static class Supply
    {
        /// <summary>Days of hauling at which supply begins to thin out, and the reach beyond which none arrives.</summary>
        public const double FullDays = 2.5, ReachDays = 11;

        sealed class Net
        {
            public float[] Level;
            public int Day = -999;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameState, Dictionary<string, Net>> Nets =
            new System.Runtime.CompilerServices.ConditionalWeakTable<GameState, Dictionary<string, Net>>();

        /// <summary>Supply level (0..1) in every province for a nation (refreshed every three days).</summary>
        public static float[] Levels(GameState g, string tag, bool force = false)
        {
            var d = Nets.GetValue(g, _ => new Dictionary<string, Net>());
            if (!d.TryGetValue(tag, out var net)) d[tag] = net = new Net();
            int every = 4, phase = (tag[0] + tag[tag.Length - 1]) % every;
            if (force || net.Level == null || (g.Day - net.Day >= every && g.Day % every == phase) || g.Day - net.Day >= every * 2 || g.Day < net.Day)
            {
                var sw = Turns.Profile != null ? System.Diagnostics.Stopwatch.StartNew() : null;
                net.Level = Compute(g, tag);
                net.Day = g.Day;
                if (sw != null) { Turns.Profile.TryGetValue("upkeep.net", out var t); Turns.Profile["upkeep.net"] = t + sw.Elapsed.TotalMilliseconds; }
            }
            return net.Level;
        }

        public static void Invalidate(GameState g) { if (Nets.TryGetValue(g, out var d)) d.Clear(); }

        /// <summary>Days for a supply column to cross a link.</summary>
        static double HaulDays(GameState g, RoadEdge e, Province to, HashSet<int> extra = null)
        {
            double km = e.Km;
            double days;
            // (railways still being repaired or converted, or in ground not yet taken, carry nothing)
            bool rail = e.Rail > 0 && g.Provinces[e.A].RailReady <= g.Day && g.Provinces[e.B].RailReady <= g.Day && (extra == null || !extra.Contains(e.A) && !extra.Contains(e.B));
            if (rail) days = km / 650 + 0.15;
            else if (e.Road == RoadLevel.Highway) days = km / 260;
            else if (e.Road == RoadLevel.Road) days = km / 190;
            else if (e.Road == RoadLevel.Track) days = km / 120 * Math.Max(1, e.Rough * 0.8);
            else if (e.Ferry) days = 0.8 + km / 300;
            else days = km / 60 * Math.Max(1, e.Rough);
            bool paved = rail || e.Road >= RoadLevel.Road;
            days /= Weather.Move((Wx)to.Wx, paved);
            // partisans ambush the columns in restless occupied country
            if (to.Resistance > 0) days *= 1 + to.Resistance / 80;
            return days;
        }

        static double Capacity(GameState g, Province p)
        {
            int best = 0;
            bool rail = false;
            foreach (int ei in g.RoadsOf[p.Id]) { var e = g.Roads[ei]; best = Math.Max(best, (int)e.Road); rail |= e.Rail > 0; }
            return 3 + best * 1.5 + (rail ? 5 : 0) + p.Port * 1.5 + p.Dev * 0.4 + Structures.CapacityBonus(g, p);
        }

        static int _railMonth = -1;
        static bool[] _railhead;

        /// <summary>
        /// The supply level we could expect in every province were these (enemy) provinces ours too — the supply forecast
        /// along a battle plan's axis. Their railways are counted as not yet converted.
        /// </summary>
        public static float[] Forecast(GameState g, string tag, IEnumerable<int> provinces) => Compute(g, tag, new HashSet<int>(provinces));

        static float[] Compute(GameState g, string tag, HashSet<int> extra = null)
        {
            int N = g.Provinces.Length;
            var level = new float[N];
            if (!g.Nations.TryGetValue(tag, out var n) || !n.Alive) return level;
            var m = ModsCalc.Get(g, tag);
            double reach = ReachDays * (1 + m.Supply);
            // railheads change only as lines are built: once a month
            if (_railMonth != g.Now || _railhead == null || _railhead.Length != N)
            {
                _railhead = new bool[N];
                for (int i = 1; i < N; i++) _railhead[i] = Railhead(g, g.Provinces[i]) || Structures.IsRailhead(g, g.Provinces[i]);
                _railMonth = g.Now;
            }
            // which provinces the supply columns may use (one lookup per province, not per road)
            var friendly = new bool[N];
            var allies = Q.WarAllies(g, tag);
            for (int i = 1; i < N; i++) friendly[i] = Q.Friendly(g, tag, g.Provinces[i].Controller) || extra != null && extra.Contains(i);
            var cost = new double[N];
            for (int i = 0; i < N; i++) cost[i] = double.MaxValue;
            var heap = new Heap(256);
            void Source(int prov, double strength)
            {
                // a weaker source is a longer haul: it gives out sooner
                double c = (1 - strength) * reach;
                if (c < cost[prov]) { cost[prov] = c; heap.Push(prov, c); }
            }
            bool blockaded = Q.IsBlockaded(g, tag);
            for (int i = 1; i < N; i++)
            {
                if (!friendly[i]) continue;
                var p = g.Provinces[i];
                bool mine = p.Controller == tag;
                if (!mine && !allies.Contains(p.Controller) && !(p.Controller != null && Q.SameFaction(g, tag, p.Controller))) continue;
                double s = 0;
                if (mine && i == n.Capital) s = 1;
                else if (p.Owner == p.Controller && p.Dev >= 5 && _railhead[i] && p.Cores.Contains(p.Controller)) s = mine ? 0.95 : 0.8;
                else if (p.Owner == p.Controller && p.Dev >= 7 && p.Cores.Contains(p.Controller)) s = mine ? 0.85 : 0.7;
                // a supply depot is a source of its own
                if (mine && Structures.IsDepot(g, p)) s = Math.Max(s, 0.9);
                // ports land supply shipped from home (unless the sea lanes are cut)
                if (p.Port > 0 && p.SeaCell >= 0)
                {
                    double ps = (0.5 + 0.12 * p.Port) * (blockaded ? 0.35 : 1);
                    if (ps > s && Naval.PortBlockaded(g, tag, i)) ps *= 0.3;
                    s = Math.Max(s, ps);
                }
                if (s > 0) Source(i, s);
            }
            // air bridges
            foreach (var w in g.Wings.Values)
                if (w.Owner == tag && w.Mission == AirMission.Airlift && w.Target > 0 && w.Planes > 0 && Air.InRange(g, w, w.Target))
                    Source(w.Target, Math.Min(0.6, 0.25 + w.Planes * 0.006));
            while (heap.Count > 0)
            {
                int id = heap.Pop(out double c);
                if (c > cost[id] || c > reach) continue;
                foreach (int ei in g.RoadsOf[id])
                {
                    var e = g.Roads[ei];
                    int nb = e.Other(id);
                    if (!friendly[nb]) continue;
                    double nc = c + HaulDays(g, e, g.Provinces[nb], extra);
                    if (nc >= cost[nb]) continue;
                    cost[nb] = nc;
                    heap.Push(nb, nc);
                }
            }
            // demand against the capacity of each province's roads, railways and quays
            var demand = new Dictionary<int, double>();
            foreach (var u in g.Units.Values)
                if (u.Owner == tag && u.Transit == null) { demand.TryGetValue(u.Prov, out var dd); demand[u.Prov] = dd + (UnitData.Land[u.Type].Motor ? 1.6 : u.Type == UnitType.Cav ? 1.2 : 1); }
            for (int i = 1; i < N; i++)
            {
                double c = cost[i];
                double l = c == double.MaxValue ? 0 : c <= FullDays ? 1 : Math.Max(0, 1 - (c - FullDays) / (reach - FullDays));
                if (l > 0 && demand.TryGetValue(i, out var dem))
                {
                    double cap = Capacity(g, g.Provinces[i]);
                    if (dem > cap) l *= cap / dem;
                }
                level[i] = (float)l;
            }
            return level;
        }

        /// <summary>A binary min-heap of (province, cost) with lazy deletion.</summary>
        sealed class Heap
        {
            int[] _items;
            double[] _keys;
            public int Count;
            public Heap(int cap) { _items = new int[cap]; _keys = new double[cap]; }
            public void Push(int item, double key)
            {
                if (Count == _items.Length) { Array.Resize(ref _items, Count * 2); Array.Resize(ref _keys, Count * 2); }
                int i = Count++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_keys[p] <= key) break;
                    _items[i] = _items[p]; _keys[i] = _keys[p];
                    i = p;
                }
                _items[i] = item; _keys[i] = key;
            }
            public int Pop(out double key)
            {
                int top = _items[0];
                key = _keys[0];
                int last = _items[--Count];
                double lk = _keys[Count];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1;
                    if (l >= Count) break;
                    int r = l + 1;
                    int mm = r < Count && _keys[r] < _keys[l] ? r : l;
                    if (_keys[mm] >= lk) break;
                    _items[i] = _items[mm]; _keys[i] = _keys[mm];
                    i = mm;
                }
                _items[i] = last; _keys[i] = lk;
                return top;
            }
        }

        static bool Railhead(GameState g, Province p)
        {
            foreach (int ei in g.RoadsOf[p.Id]) if (g.Roads[ei].Rail > 0) return true;
            return false;
        }

        /// <summary>What troops cut off from every depot can scrape from the land.</summary>
        public static double Forage(Province p) => p.Terrain switch
        {
            'P' => 0.25, 'F' => 0.2, 'H' => 0.18, 'S' => 0.12, 'J' => 0.12, 'M' => 0.08, 'T' => 0.06, 'D' => 0.04, _ => 0.15,
        } * (0.6 + Math.Min(1, p.Pop / 2e6) * 0.6);

        public static double LevelOf(GameState g, Unit u) => LevelOf(g, u, Q.IsAtWar(g, u.Owner));

        static double LevelOf(GameState g, Unit u, bool war)
        {
            if (u.Transit != null) return u.Transit.DaysAtSea <= 12 ? 0.9 : Math.Max(0.2, 0.9 - (u.Transit.DaysAtSea - 12) * 0.04);
            var p = g.Provinces[u.Prov];
            // at peace, troops at home or on friendly soil are fed from the national depots
            if (!war && (p.Controller == u.Owner || Q.Friendly(g, u.Owner, p.Controller))) return 1;
            double l = Levels(g, u.Owner)[u.Prov];
            return Math.Max(l, Forage(p));
        }

        /// <summary>
        /// A day of logistics for every division: supply, organisation, reinforcement from the depots, and attrition from
        /// hunger, cold and over-crowding.
        /// </summary>
        public static void Day(GameState g)
        {
            var count = new Dictionary<int, int>();
            foreach (var u in g.Units.Values) if (u.Transit == null) { count.TryGetValue(u.Prov, out int c); count[u.Prov] = c + 1; }
            var cpi = Economy.Cpi(g);
            // per-day caches: who is at war, each corps' staff bonus, each crowded province's limit
            var war = new Dictionary<string, bool>();
            var staff = new Dictionary<int, (double, double)>();
            var limits = new Dictionary<int, int>();
            foreach (var u in g.Units.Values.ToList())
            {
                if (!g.Nations.TryGetValue(u.Owner, out var n)) continue;
                if (!war.TryGetValue(u.Owner, out bool atWar)) war[u.Owner] = atWar = Q.IsAtWar(g, u.Owner);
                double s = LevelOf(g, u, atWar);
                if (!staff.TryGetValue(u.Formation, out var sb)) staff[u.Formation] = sb = u.Formation > 0 ? Formations.StaffBonus(g, u) : (0, 0);
                var (orgBonus, supBonus) = sb;
                s = Math.Min(1, s * (1 + supBonus));
                u.Supply = s;
                u.Oos = s < 0.3;
                var m = ModsCalc.Get(g, u.Owner);
                Province p = u.Transit == null ? g.Provinces[u.Prov] : null;
                var wx = p != null ? (Wx)p.Wx : Wx.Clear;
                // organisation (as in HOI4: none comes back in battle, attacking or defending; a few days' rest restores it)
                double org = u.Org;
                bool fighting = u.Battle != 0 || u.Defending != 0;
                // (a division waiting to set off — an attack held back until its cohesion returns — rests, it does not march)
                bool moving = u.Path.Count > 0 && !fighting && !u.Waiting && (u.EdgeKm > 0 || u.Rail);
                if (fighting) { }
                else if (u.Transit != null) org += u.Transit.Wait > 0 ? 6 : 0;
                else if (moving) org += u.Rail ? 6 : u.Back ? 0 : -1;
                else if (u.RetreatDays > 0) org += 12 * s;
                else if (u.Stance == Stance.Encamp) org += 35 * s;
                else if (u.Stance == Stance.Entrench) org += 20 * s;
                else org += 25 * s;
                if (s < 0.3) org -= 4 * (0.3 - s) / 0.3;
                if (org > u.Org) org = u.Org + (org - u.Org) * (1 + m.Org + orgBonus);
                u.Org = Math.Max(0, Math.Min(100, org));
                if (p == null) continue;
                // attrition: hunger, the cold and over-crowded billets
                if (s < 0.25) u.Str -= 0.35 * (0.25 - s) / 0.25 + 0.05;
                if (wx == Wx.Blizzard && u.Stance != Stance.Encamp && !u.InCity) u.Str -= 0.2;
                if (count.TryGetValue(u.Prov, out int here) && here > 6)
                {
                    if (!limits.TryGetValue(u.Prov, out int lim)) limits[u.Prov] = lim = Military.StackLimit(g, p);
                    if (here > lim) u.Str -= Math.Min(0.5, 0.13 * ((double)here / lim - 1) * 10 / 3);
                }
                // replacements from the depots (men and equipment): faster in camp, slower to divisions in the line, only where
                // the supply lines reach
                if (u.Str < 100 && s > 0.45 && Q.Friendly(g, u.Owner, p.Controller) && u.RetreatDays <= 0)
                {
                    double rate = (fighting ? 1.2 : u.Stance == Stance.Encamp ? 6 : 3.5) * s * (Structures.HasCamp(g, p) ? 1.5 : 1);
                    double need = Math.Min(100 - u.Str, rate);
                    var d = UnitData.Land[u.Type];
                    double men = need / 100 * d.Men;
                    if (n.Manpower >= men)
                    {
                        n.Manpower -= men;
                        u.Str += need;
                        n.Treasury -= need / 100 * d.Cost * 0.3 * cpi;
                    }
                }
                if (u.Str <= 0)
                {
                    int f = u.Formation;
                    g.Units.Remove(u.Id);
                    Formations.Prune(g, f);
                    Cache.TouchUnits(g);
                    if (u.Owner == g.Player) GameLog.Add(g, $"{u.Name ?? "A division"} disintegrated in {p.Name} ({(s < 0.3 ? "out of supply" : "attrition")}).", LogKind.Bad, u.Prov, u.Owner);
                }
            }
        }

        /// <summary>Supply in a province for a nation, with where it comes from (for the province panel).</summary>
        public static double At(GameState g, string tag, int prov) => Levels(g, tag)[prov];
    }
}
