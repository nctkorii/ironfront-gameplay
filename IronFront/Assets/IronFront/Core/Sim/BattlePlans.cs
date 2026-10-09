using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>Where a battle plan stands. (Saved by name: only ever append.)</summary>
    public enum PlanStatus { Preparing, Executing, Paused, Completed, FallingBack }

    /// <summary>What a division assigned to a plan is doing today, and so what the panel tells the player. (Append only.)</summary>
    public enum PlanTask
    {
        Unassigned, ToPosition, InPosition, Advancing, Attacking, Fighting, Defending, Recovering, NoSupply, Blocked,
        NoTarget, Manual, Retreating, AtSea, Holding, Stalled, Waiting, Embarking, Landing, DugIn,
    }

    /// <summary>One division's part in a plan: the stretch of front it faces, where it attacks from, and why it does what it does.</summary>
    public sealed class PlanUnit
    {
        public int Unit;
        /// <summary>The enemy-held province of the front this division faces (0 = none left).</summary>
        public int Target;
        /// <summary>The province of ours it attacks from (its place in the line), or its place on the fallback line.</summary>
        public int Stage;
        public PlanTask Task;
        /// <summary>The reason shown to the player, written by the same code that decides what the division does.</summary>
        public string Reason;
        /// <summary>Given orders by hand: the plan leaves it alone until it is returned to the plan.</summary>
        public bool Manual;
        /// <summary>Its last attack was ordered against the engine's own estimate (the plan warns, then attacks anyway).</summary>
        public bool Risky;
        /// <summary>The engine's estimate (<see cref="Military.Preview"/> ratio) when the plan last ordered it to attack; 0 = none.</summary>
        public double Odds;
        /// <summary>Day its current place in the line was given (assignments are kept for a while: no shuffling).</summary>
        public int Since;
        /// <summary>A closed road is not tried again before this day.</summary>
        public int Retry;
        /// <summary>The province it last attacked, and how many attacks on its current target have failed.</summary>
        public int Fought, Fails;
        /// <summary>The battle it is attacking in, and what is known of it (kept to report the outcome once it is over).</summary>
        public int BattleId, BProv, BDays;
        public double BOdds, BProgress, BLossA, BLossD;
        public List<string> BNotes = new List<string>();
        /// <summary>The outcome of its last battle, and the day it ended (−1 = none yet).</summary>
        public string Last;
        public int LastDay = -1;
    }

    /// <summary>
    /// A battle plan (after Hearts of Iron IV): a front line along the border with an enemy (drawn, or the whole border with
    /// one nation, or a stretch of enemy coast to be taken from the sea), the divisions assigned to it, one or more
    /// objectives to attack towards in turn, and a fallback line to retire to. While it is prepared the divisions take up
    /// their places and readiness builds a planning bonus; on execution the plan gives each division ordinary orders through
    /// the order framework and keeps the front up to date as it moves. The plan is not clever: it warns about a risky
    /// attack and makes it anyway, but it never attacks out of supply or with exhausted divisions, and never into neutral
    /// ground. The computer uses the same plans in its wars against the player.
    /// </summary>
    public sealed class BattlePlan
    {
        public int Id;
        public string Owner;
        public string Name;
        public PlanStatus Status;
        /// <summary>The front: enemy-held provinces along the border, each next to land of ours (updated each day).</summary>
        public List<int> Front = new List<int>();
        /// <summary>How many provinces wide the front was drawn (it may grow by two as it advances).</summary>
        public int Width;
        /// <summary>The province to take now (0 = hold the front), and the ones after it, in order.</summary>
        public int Objective;
        public List<int> Next = new List<int>();
        /// <summary>The axis of attack: provinces from the front to the objective (for the arrow on the map).</summary>
        public List<int> Axis = new List<int>();
        public List<PlanUnit> Units = new List<PlanUnit>();
        /// <summary>0..1: how far preparation has gone (see <see cref="BattlePlans.Planning"/>); wears off as the plan advances.</summary>
        public double Readiness;
        public int Created, Started = -1, Ended = -1;
        /// <summary>The day readiness last changed (it builds or wears off once a day, however often the plan is looked at).</summary>
        public int ReadyDay = -1;
        /// <summary>Provinces taken while the plan ran.</summary>
        public List<int> Taken = new List<int>();
        /// <summary>The latest news of the plan as a whole (objective taken, front lost …).</summary>
        public string Note;
        /// <summary>The whole border with this nation is the front (it follows the border wherever it runs); null = drawn.</summary>
        public string Enemy;
        /// <summary>A landing: the front is enemy coast taken from the sea, the divisions embarking at this port of ours.</summary>
        public bool Landing;
        public int Port;
        /// <summary>The fallback line: provinces of ours to retire to and dig in on.</summary>
        public List<int> Fallback = new List<int>();
        /// <summary>Our provinces along the front at the last update (one lost to the enemy joins the front: the line was pushed back).</summary>
        public List<int> Behind = new List<int>();
        /// <summary>Danger: divisions cut off or in a salient (text for the panel, provinces for the map). Updated daily.</summary>
        public List<string> Warnings = new List<string>();
        public List<int> Danger = new List<int>();
        /// <summary>The supply (0..1) we could expect in each province of the axis, were it ours. Updated daily.</summary>
        public List<double> Forecast = new List<double>();
        /// <summary>The engine's estimate for the spearhead's next attack (0 = the province ahead is open), and that province.</summary>
        public double Odds;
        public int OddsAt;
        /// <summary>A plan the computer made (and runs).</summary>
        public bool Ai;
    }

    public static class BattlePlans
    {
        /// <summary>Days of preparation (with every division in place, at the normal planning speed) for full readiness.</summary>
        public const double PrepDays = 14;
        /// <summary>The planning bonus at full readiness with no doctrine (General Staff and others raise it; see <see cref="Planning"/>).</summary>
        public const double BaseBonus = 0.1;
        /// <summary>The plan sends a division into an attack only with this much organisation (the engine's floor is <see cref="Military.MinAttackOrg"/>).</summary>
        public const double ReadyOrg = 50;
        /// <summary>Below this estimate (attack against defence) the plan calls an attack risky.</summary>
        public const double RiskyOdds = 0.8;
        /// <summary>After this many failed attacks on the same province a division holds until the front changes or the plan is executed again.</summary>
        public const int MaxFails = 3;
        /// <summary>How far an objective may lie beyond the front, or beyond the objective before it (provinces).</summary>
        public const int MaxAxis = 30;

        // ---- geography --------------------------------------------------------------------------------------------------

        /// <summary>Held by a nation we are at war with (and no ceasefire).</summary>
        public static bool Hostile(GameState g, string tag, int prov)
        {
            if (prov <= 0 || prov >= g.Provinces.Length) return false;
            var p = g.Provinces[prov];
            return p != null && p.Controller != null && Q.AtWar(g, tag, p.Controller) && !Negotiation.Truce(g, tag, p.Controller);
        }

        static bool Ours(GameState g, string tag, int prov) => prov > 0 && prov < g.Provinces.Length && g.Provinces[prov] != null && Q.Friendly(g, tag, g.Provinces[prov].Controller);

        /// <summary>A link troops can attack along: a road or open country, not a strait (a hostile shore is taken from the sea).</summary>
        static bool LandLink(GameState g, int a, int b)
        {
            var e = Roads.Edge(g, a, b);
            return e != null && !e.Ferry;
        }

        /// <summary>The provinces of ours an enemy province can be attacked from.</summary>
        public static List<int> Stages(GameState g, string tag, int target) =>
            g.Provinces[target].Neighbors.Where(n => Ours(g, tag, n) && LandLink(g, n, target)).ToList();

        /// <summary>An enemy-held province on our border: a place a front line can run.</summary>
        public static bool OnBorder(GameState g, string tag, int prov) => Hostile(g, tag, prov) && Stages(g, tag, prov).Count > 0;

        /// <summary>An enemy-held province with a shore: a place an army can be landed.</summary>
        public static bool Shore(GameState g, string tag, int prov) => Hostile(g, tag, prov) && g.Provinces[prov].SeaCell >= 0;

        /// <summary>Every enemy province a front line could be drawn along (for the drawing mode).</summary>
        public static List<int> Candidates(GameState g, string tag)
        {
            var list = new List<int>();
            for (int i = 1; i < g.Provinces.Length; i++) if (g.Provinces[i] != null && OnBorder(g, tag, i)) list.Add(i);
            return list;
        }

        /// <summary>Every enemy coast a landing could be made on (that does not already border our land).</summary>
        public static List<int> Coasts(GameState g, string tag)
        {
            var list = new List<int>();
            for (int i = 1; i < g.Provinces.Length; i++) if (g.Provinces[i] != null && Shore(g, tag, i) && !OnBorder(g, tag, i)) list.Add(i);
            return list;
        }

        /// <summary>The whole border with one nation: every province of it next to land of ours.</summary>
        public static List<int> Border(GameState g, string tag, string enemy) =>
            Candidates(g, tag).Where(x => g.Provinces[x].Controller == enemy).ToList();

        /// <summary>Do the provinces form one stretch of border (neighbours, or facing the same or neighbouring provinces of ours)?</summary>
        static bool Contiguous(GameState g, string tag, List<int> front, bool landing) => front.Count <= 1 || Pieces(g, tag, front, landing).Count == 1;

        /// <summary>
        /// The separate stretches of a front (a whole border may run through several theatres — Shantung and the Yalu, say):
        /// provinces that are neighbours, or face the same or neighbouring provinces of ours, are one stretch.
        /// </summary>
        static List<List<int>> Pieces(GameState g, string tag, List<int> front, bool landing)
        {
            var pieces = new List<List<int>>();
            if (front.Count == 0) return pieces;
            var stages = front.Distinct().ToDictionary(f => f, f => Stages(g, tag, f));
            bool Linked(int a, int b)
            {
                if (g.Provinces[a].Neighbors.Contains(b)) return true;
                if (landing) return false;
                foreach (int sa in stages[a])
                    foreach (int sb in stages[b])
                        if (sa == sb || g.Provinces[sa].Neighbors.Contains(sb)) return true;
                return false;
            }
            var seen = new HashSet<int>();
            foreach (int start in stages.Keys)
            {
                if (!seen.Add(start)) continue;
                var piece = new List<int> { start };
                var q = new Queue<int>();
                q.Enqueue(start);
                while (q.Count > 0)
                {
                    int a = q.Dequeue();
                    foreach (int b in stages.Keys)
                        if (!seen.Contains(b) && Linked(a, b)) { seen.Add(b); piece.Add(b); q.Enqueue(b); }
                }
                pieces.Add(piece);
            }
            return pieces;
        }

        /// <summary>
        /// The shortest way over land from any of `from` to `obj`, through our own ground or the enemy's (never a
        /// neutral's, never across the sea). Null if there is none.
        /// </summary>
        static List<int> AxisPath(GameState g, string tag, IEnumerable<int> from, int obj)
        {
            var src = from.Where(x => x > 0).ToList();
            if (obj <= 0 || src.Count == 0) return new List<int>();
            var prev = new Dictionary<int, int>();
            var q = new Queue<int>();
            foreach (int f in src.OrderBy(f => f)) { if (prev.ContainsKey(f)) continue; prev[f] = -1; q.Enqueue(f); }
            while (q.Count > 0 && !prev.ContainsKey(obj))
            {
                int a = q.Dequeue();
                foreach (int b in g.Provinces[a].Neighbors.OrderBy(x => x))
                {
                    if (prev.ContainsKey(b) || !LandLink(g, a, b)) continue;
                    if (Q.CanEnter(g, tag, g.Provinces[b]) == '\0') continue;
                    prev[b] = a;
                    q.Enqueue(b);
                }
            }
            if (!prev.ContainsKey(obj)) return null;
            var path = new List<int>();
            for (int x = obj; x != -1; x = prev[x]) path.Add(x);
            path.Reverse();
            return path;
        }

        /// <summary>The axis from objective to objective after the first (for the chained arrows on the map).</summary>
        public static List<List<int>> Legs(GameState g, BattlePlan p)
        {
            var legs = new List<List<int>>();
            int at = p.Objective;
            foreach (int nx in p.Next)
            {
                var leg = at > 0 ? AxisPath(g, p.Owner, new[] { at }, nx) : null;
                legs.Add(leg ?? new List<int> { at, nx });
                at = nx;
            }
            return legs;
        }

        static double Dist(GameState g, int a, int b) => Q.WrapDist(g.Provinces[a], g.Provinces[b]);

        /// <summary>The port of ours a landing on these shores embarks at: the nearest with a sea route to them (0 = none).</summary>
        static int FindPort(GameState g, string tag, List<int> shores)
        {
            if (!SeaLanes.Ready || shores.Count == 0) return 0;
            var to = g.Provinces[shores[0]];
            int best = 0;
            double bestD = double.MaxValue;
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                if (p == null || p.Controller != tag || p.Port <= 0 || p.SeaCell < 0) continue;
                double d = Q.WrapDist(p, to);
                if (d >= bestD) continue;
                if (SeaLanes.Course(g, tag, p.SeaCell, to.SeaCell) == null) continue;
                best = i;
                bestD = d;
            }
            return best;
        }

        // ---- the plan's API (the player's commands; the computer uses the same calls) ------------------------------------

        public static BattlePlan Get(GameState g, int id) => g.Plans.FirstOrDefault(p => p.Id == id);

        static BattlePlan Of(GameState g, Unit u) => u.Plan == 0 ? null : Get(g, u.Plan);

        /// <summary>What a plan is to be: its front (or the whole border with `enemy`, or shores for a landing), objectives, fallback line.</summary>
        public sealed class Shape
        {
            public List<int> Front = new List<int>();
            public string Enemy;
            public bool Landing;
            public List<int> Objectives = new List<int>();
            public List<int> Fallback = new List<int>();
        }

        /// <summary>Check a plan's shape; null if it will do, else why not. On success: the front, the axis and the port to use.</summary>
        public static string Check(GameState g, string tag, Shape s, out List<int> front, out List<int> axis, out int port)
        {
            axis = new List<int>();
            port = 0;
            front = s.Enemy != null ? Border(g, tag, s.Enemy) : s.Front.Distinct().ToList();
            if (s.Enemy != null)
            {
                if (!Q.AtWar(g, tag, s.Enemy)) return $"We are not at war with {Names.Nation(g, s.Enemy)}";
                if (front.Count == 0) return $"{Names.Nation(g, s.Enemy)} holds no land next to ours";
            }
            if (front.Count == 0) return s.Landing ? "Choose the enemy coast to land on" : "Draw the front first: click enemy provinces along the border";
            foreach (int f in front)
            {
                if (f <= 0 || f >= g.Provinces.Length || g.Provinces[f] == null) return "No such province";
                var p = g.Provinces[f];
                if (Ours(g, tag, f)) return $"{p.Name} is held by our side: a front runs along enemy provinces";
                if (!Hostile(g, tag, f)) return Q.AtWar(g, tag, p.Controller) ? $"A ceasefire is in force with {Names.Nation(g, p.Controller)}" : $"{p.Name} is held by {Names.Nation(g, p.Controller)}, with whom we are not at war";
                if (s.Landing) { if (p.SeaCell < 0) return $"{p.Name} has no coast to land on"; }
                else if (Stages(g, tag, f).Count == 0) return $"{p.Name} does not border land we hold (a front runs along the border; a shore across the water is taken by a landing)";
            }
            if (s.Enemy == null && !Contiguous(g, tag, front, s.Landing)) return s.Landing ? "The landing must be made on one stretch of coast" : "The front must be one unbroken stretch of the border";
            if (s.Landing)
            {
                port = FindPort(g, tag, front);
                if (port == 0) return $"No harbour of ours has a sea route to {g.Provinces[front[0]].Name}";
            }
            var from = (IEnumerable<int>)front;
            for (int i = 0; i < s.Objectives.Count; i++)
            {
                int obj = s.Objectives[i];
                if (obj <= 0 || obj >= g.Provinces.Length || g.Provinces[obj] == null) return "No such province";
                var o = g.Provinces[obj];
                if (Ours(g, tag, obj)) return $"{o.Name} is already ours";
                if (!Hostile(g, tag, obj)) return $"{o.Name} is held by {Names.Nation(g, o.Controller)}, with whom we are not at war";
                var leg = AxisPath(g, tag, from, obj);
                if (leg == null) return $"No way over land from {(i == 0 ? "the front" : g.Provinces[s.Objectives[i - 1]].Name)} to {o.Name} that avoids neutral ground";
                if (leg.Count > MaxAxis) return $"{o.Name} is too far beyond {(i == 0 ? "the front" : g.Provinces[s.Objectives[i - 1]].Name)} ({leg.Count} provinces; a plan reaches {MaxAxis})";
                if (i == 0) axis = leg;
                from = new[] { obj };
            }
            foreach (int f in s.Fallback.Distinct())
            {
                if (f <= 0 || f >= g.Provinces.Length || g.Provinces[f] == null) return "No such province";
                if (!Ours(g, tag, f)) return $"{g.Provinces[f].Name} is not ours: a fallback line runs through our own ground";
            }
            return null;
        }

        /// <summary>Make a plan for these divisions (preparing; they move up at once).</summary>
        public static string Create(GameState g, string tag, List<Unit> units, Shape s, string name, out BattlePlan plan, bool ai = false)
        {
            plan = null;
            var own = units.Where(u => u.Owner == tag).Distinct().ToList();
            if (own.Count == 0 && !ai) return "Select the divisions for the plan first";
            string err = Check(g, tag, s, out var front, out var axis, out int port);
            if (err != null) return err;
            plan = new BattlePlan
            {
                Id = g.NextPlanId++, Owner = tag, Status = PlanStatus.Preparing, Front = front, Width = front.Count,
                Objective = s.Objectives.Count > 0 ? s.Objectives[0] : 0, Next = s.Objectives.Skip(1).ToList(), Axis = axis, Created = g.Day,
                Enemy = s.Enemy, Landing = s.Landing, Port = port, Fallback = s.Fallback.Distinct().ToList(), Ai = ai,
            };
            plan.Name = string.IsNullOrWhiteSpace(name) ? DefaultName(g, plan) : name.Trim();
            g.Plans.Add(plan);
            Assign(g, plan, own);
            Step(g, plan);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>The old call: a drawn front and one objective.</summary>
        public static string Create(GameState g, string tag, List<Unit> units, List<int> front, int objective, string name, out BattlePlan plan) =>
            Create(g, tag, units, new Shape { Front = front, Objectives = objective > 0 ? new List<int> { objective } : new List<int>() }, name, out plan);

        static string DefaultName(GameState g, BattlePlan p)
        {
            if (p.Landing && p.Objective <= 0) return $"Landing at {g.Provinces[p.Front[0]].Name}";
            if (p.Objective > 0) return p.Landing ? $"Landing and offensive on {g.Provinces[p.Objective].Name}" : $"Offensive on {g.Provinces[p.Objective].Name}";
            if (p.Enemy != null) return $"Front against {Names.Nation(g, p.Enemy)}";
            return $"Front at {g.Provinces[p.Front[0]].Name}";
        }

        /// <summary>Change a plan's shape: front, whole border, landing, objectives, fallback line (null parts are kept).</summary>
        public static string Edit(GameState g, BattlePlan p, Shape s)
        {
            var shape = new Shape
            {
                Front = s.Front != null && s.Front.Count > 0 ? s.Front : s.Enemy != null ? new List<int>() : p.Front,
                Enemy = s.Front != null && s.Front.Count > 0 ? s.Enemy : s.Enemy ?? p.Enemy,
                Landing = s.Front != null && s.Front.Count > 0 ? s.Landing : p.Landing,
                Objectives = s.Objectives ?? (p.Objective > 0 ? new[] { p.Objective }.Concat(p.Next).ToList() : new List<int>()),
                Fallback = s.Fallback ?? p.Fallback,
            };
            string err = Check(g, p.Owner, shape, out var front, out var axis, out int port);
            if (err != null) return err;
            bool renamed = p.Name == DefaultName(g, p);
            p.Front = front;
            p.Width = front.Count;
            p.Enemy = shape.Enemy;
            p.Landing = shape.Landing;
            p.Port = port;
            p.Objective = shape.Objectives.Count > 0 ? shape.Objectives[0] : 0;
            p.Next = shape.Objectives.Skip(1).ToList();
            p.Axis = axis;
            p.Fallback = shape.Fallback.Distinct().ToList();
            if (renamed) p.Name = DefaultName(g, p);
            // a new objective after the last one was reached: the plan is prepared again
            if (p.Status == PlanStatus.Completed) { p.Status = PlanStatus.Preparing; p.Ended = -1; p.Note = null; }
            foreach (var pu in p.Units) { pu.Fails = 0; pu.Retry = 0; }
            Step(g, p);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>The old call: front and objective (objective −1 = keep it, 0 = hold the front).</summary>
        public static string Edit(GameState g, BattlePlan p, List<int> front, int objective) =>
            Edit(g, p, new Shape { Front = front, Objectives = objective < 0 ? null : objective > 0 ? new List<int> { objective } : new List<int>(), Fallback = null });

        /// <summary>Put divisions into a plan (out of any other: a division serves one plan at a time).</summary>
        public static string Assign(GameState g, BattlePlan p, List<Unit> units)
        {
            var own = units.Where(u => u.Owner == p.Owner).ToList();
            if (own.Count == 0) return "Select divisions of ours";
            foreach (var u in own)
            {
                if (u.Plan == p.Id) { var pu0 = p.Units.FirstOrDefault(x => x.Unit == u.Id); if (pu0 != null) pu0.Manual = false; continue; }
                var old = Of(g, u);
                if (old != null) { old.Units.RemoveAll(x => x.Unit == u.Id); HandBack(g, u, old, "moved to another plan"); }
                // the plan takes over: whatever march it was given before ends here (a battle already joined is fought out)
                if (u.Order != null && u.Order.Live && u.Battle == 0 && u.Transit == null)
                {
                    u.Order.Status = OrderStatus.Cancelled;
                    u.Order.Reason = "assigned to a battle plan";
                    HaltInPlace(g, u);
                }
                u.Plan = p.Id;
                p.Units.Add(new PlanUnit { Unit = u.Id, Since = g.Day, Task = PlanTask.Unassigned });
            }
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>
        /// A division leaves its plan: a march or attack under way goes on as an ordinary order; an order the plan was
        /// waiting to retry (a closed road) ends, rather than being tried by other ways — through enemy ground or by sea.
        /// </summary>
        static void HandBack(GameState g, Unit u, BattlePlan p, string why)
        {
            var o = u.Order;
            if (o == null || o.Plan != p.Id) return;
            o.Plan = 0;
            if (o.Status == OrderStatus.Blocked) { o.Status = OrderStatus.Cancelled; o.Reason = why; HaltInPlace(g, u); }
        }

        /// <summary>Take divisions out of their plans (their current orders stand, as ordinary orders).</summary>
        public static void Release(GameState g, List<Unit> units)
        {
            foreach (var u in units)
            {
                var p = Of(g, u);
                if (p != null) { p.Units.RemoveAll(x => x.Unit == u.Id); HandBack(g, u, p, "taken out of the plan"); }
                u.Plan = 0;
            }
            Cache.TouchUnits(g);
        }

        /// <summary>Divisions given an order by hand: the plan stops ordering them (they stay assigned, and keep its bonus).</summary>
        public static void TakeOver(GameState g, List<Unit> units, string why)
        {
            if (g.Plans.Count == 0) return;
            foreach (var u in units)
            {
                if (u.Plan == 0) continue;
                var p = Of(g, u);
                // (the computer's own plans give way to its other orders without fuss)
                var pu = p?.Units.FirstOrDefault(x => x.Unit == u.Id);
                if (pu == null || pu.Manual) continue;
                pu.Manual = true;
                pu.Task = PlanTask.Manual;
                pu.Reason = $"Under manual orders ({why}) — the plan leaves it alone until it is returned to the plan";
            }
        }

        /// <summary>Hand divisions under manual orders back to their plan.</summary>
        public static string ReturnToPlan(GameState g, List<Unit> units)
        {
            int n = 0;
            foreach (var u in units)
            {
                var p = Of(g, u);
                var pu = p?.Units.FirstOrDefault(x => x.Unit == u.Id);
                if (pu == null) continue;
                pu.Manual = false;
                pu.Retry = 0;
                if (u.Order != null && u.Order.Live && u.Order.Plan != p.Id) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = "Returned to the plan"; }
                n++;
            }
            foreach (var p in units.Select(u => Of(g, u)).Where(x => x != null).Distinct().ToList()) Step(g, p);
            Cache.TouchUnits(g);
            return n == 0 ? "None of these divisions is in a plan" : null;
        }

        public static string Execute(GameState g, BattlePlan p)
        {
            if (p.Objective <= 0) return "Set an objective first: a front with no objective is held, not attacked";
            if (p.Status == PlanStatus.Completed) return "The objective is taken: set a new one";
            if (p.Units.Count == 0) return "Assign divisions to the plan first";
            p.Status = PlanStatus.Executing;
            if (p.Started < 0) p.Started = g.Day;
            p.Note = null;
            foreach (var pu in p.Units) { pu.Fails = 0; pu.Retry = 0; }
            Step(g, p);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>Halt the offensive: no new attacks; battles under way are fought out, marches under way are finished.</summary>
        public static string Pause(GameState g, BattlePlan p)
        {
            if (p.Status != PlanStatus.Executing) return "The plan is not being executed";
            p.Status = PlanStatus.Paused;
            Step(g, p);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>
        /// Fall back to the fallback line: attacks are called off (the divisions walk back from where they stood) and every
        /// division makes for its place on the line, to dig in there.
        /// </summary>
        public static string FallBack(GameState g, BattlePlan p)
        {
            if (p.Fallback.Count == 0) return "Draw a fallback line first: provinces of ours to retire to";
            p.Status = PlanStatus.FallingBack;
            p.Note = null;
            foreach (var pu in p.Units)
            {
                if (pu.Manual || !g.Units.TryGetValue(pu.Unit, out var u) || u.Transit != null) continue;
                if (u.Battle != 0) CallOff(g, u, "called back to the fallback line");
                else if (u.Order != null && u.Order.Live && u.Order.Plan == p.Id) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = "called back to the fallback line"; HaltInPlace(g, u); }
                pu.Stage = 0;
            }
            Step(g, p);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>Back from the fallback line to the front: the plan is prepared again.</summary>
        public static string ToFront(GameState g, BattlePlan p)
        {
            if (p.Status != PlanStatus.FallingBack) return "The plan is not falling back";
            p.Status = PlanStatus.Preparing;
            foreach (var pu in p.Units) pu.Stage = 0;
            Step(g, p);
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>Scrap the plan: its divisions keep whatever they are doing, as ordinary orders, and are free again.</summary>
        public static void Cancel(GameState g, BattlePlan p)
        {
            foreach (var pu in p.Units)
                if (g.Units.TryGetValue(pu.Unit, out var u)) { u.Plan = 0; HandBack(g, u, p, "the plan was cancelled"); }
            g.Plans.Remove(p);
            Cache.TouchUnits(g);
        }

        // ---- the planning bonus ------------------------------------------------------------------------------------------

        /// <summary>
        /// How a nation plans: the most a plan can give (the bonus at full readiness), how fast readiness builds (1 = full
        /// in <see cref="PrepDays"/>), whether it counts in full on defence, and what makes it so — doctrine (General Staff,
        /// Combined Arms, Mobile Warfare), the telephone and the radio, and the general in command of most of the plan's
        /// divisions (an organiser plans faster, an offensive general aims higher, a defensive one holds better).
        /// </summary>
        public static (double cap, double speed, bool fullDefence, List<string> parts) Planning(GameState g, BattlePlan p)
        {
            double cap = BaseBonus, speed = 1;
            bool fullDef = false;
            var parts = new List<string> { $"Base: +{BaseBonus * 100:0}% at full readiness, {PrepDays:0} days to prepare" };
            if (g.Nations.TryGetValue(p.Owner, out var n))
            {
                if (n.HasTech("general_staff")) { cap += 0.1; parts.Add("General Staff: +10%"); }
                if (n.HasTech("combined_arms")) { cap += 0.05; parts.Add("Combined Arms: +5%"); }
                if (n.HasTech("field_telephone")) { speed *= 1.15; parts.Add("Field Telephones: planning 15% faster"); }
                if (n.HasTech("tactical_radio")) { speed *= 1.25; parts.Add("Tactical Radio: planning 25% faster"); }
                if (n.HasTech("blitzkrieg")) { speed *= 1.5; cap *= 0.75; parts.Add("Mobile Warfare: planning 50% faster, bonus a quarter lower"); }
            }
            var lead = p.Units.Select(x => g.Units.TryGetValue(x.Unit, out var u) ? Formations.CommanderOf(g, u) : null).Where(x => x != null)
                .GroupBy(x => x).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Select(x => x.Key).FirstOrDefault();
            var d = lead != null ? Leaders.Get(lead) : null;
            if (d != null)
            {
                switch (d.Trait)
                {
                    case "organiser": speed *= 1.5; parts.Add($"{d.Name} (Organiser): planning 50% faster"); break;
                    case "offensive": cap += 0.05; parts.Add($"{d.Name} (Offensive Doctrine): +5%"); break;
                    case "mobile": speed *= 1.25; parts.Add($"{d.Name} (Mobile Warfare): planning 25% faster"); break;
                    case "defensive": fullDef = true; parts.Add($"{d.Name} (Defensive Doctrine): the bonus counts in full on defence"); break;
                }
            }
            return (cap, speed, fullDef, parts);
        }

        /// <summary>Attack bonus for a division in a plan (from the plan's readiness).</summary>
        public static double AttackBonus(GameState g, Unit u)
        {
            if (u.Plan == 0) return 0;
            var p = Of(g, u);
            return p == null || p.Readiness <= 0 ? 0 : Planning(g, p).cap * p.Readiness;
        }

        /// <summary>Defence bonus for a division in a plan: half the attack bonus (in full under a defensive general).</summary>
        public static double DefenceBonus(GameState g, Unit u)
        {
            if (u.Plan == 0) return 0;
            var p = Of(g, u);
            if (p == null || p.Readiness <= 0) return 0;
            var (cap, _, full, _) = Planning(g, p);
            return cap * p.Readiness * (full ? 1 : 0.5);
        }

        // ---- each day ------------------------------------------------------------------------------------------------------

        /// <summary>Every evening, after the day's marches, battles and supply: update each plan's front and give its divisions their orders (marched the next day).</summary>
        public static void Day(GameState g)
        {
            foreach (var p in g.Plans.ToList()) Step(g, p);
        }

        /// <summary>Repair the plans after loading (and each day): no dead divisions, one plan per division.</summary>
        public static void Validate(GameState g)
        {
            var seen = new HashSet<int>();
            foreach (var p in g.Plans.ToList())
            {
                if (!g.Nations.TryGetValue(p.Owner, out var n) || !n.Alive) { Cancel(g, p); continue; }
                p.Units.RemoveAll(pu => !g.Units.TryGetValue(pu.Unit, out var u) || u.Owner != p.Owner || !seen.Add(pu.Unit));
                p.Front.RemoveAll(f => f <= 0 || f >= g.Provinces.Length || g.Provinces[f] == null);
                p.Fallback.RemoveAll(f => f <= 0 || f >= g.Provinces.Length || g.Provinces[f] == null);
                p.Next.RemoveAll(f => f <= 0 || f >= g.Provinces.Length || g.Provinces[f] == null);
                if (p.Objective >= g.Provinces.Length) p.Objective = 0;
                foreach (var pu in p.Units) { g.Units[pu.Unit].Plan = p.Id; pu.BNotes ??= new List<string>(); }
                p.Warnings ??= new List<string>();
                p.Behind ??= new List<int>();
                p.Danger ??= new List<int>();
                p.Forecast ??= new List<double>();
            }
            foreach (var u in g.Units.Values) if (u.Plan != 0 && !seen.Contains(u.Id)) u.Plan = 0;
        }

        /// <summary>One day of a plan: the front, the objective, readiness, the divisions' places in the line, their orders.</summary>
        public static void Step(GameState g, BattlePlan p)
        {
            string tag = p.Owner;
            var live = new List<(PlanUnit pu, Unit u)>();
            foreach (var pu in p.Units.ToList())
            {
                if (!g.Units.TryGetValue(pu.Unit, out var u) || u.Owner != tag) { p.Units.Remove(pu); continue; }
                live.Add((pu, u));
            }
            int taken0 = p.Taken.Count;
            UpdateFront(g, p);
            // (a province taken costs readiness whenever it is noticed; the daily build-up or wear only once a day)
            if (p.Taken.Count > taken0 && p.Status == PlanStatus.Executing)
                p.Readiness = Math.Max(0, p.Readiness - 0.1 * (p.Taken.Count - taken0));
            // the objective, and the next one after it
            while (p.Objective > 0 && Ours(g, tag, p.Objective) && p.Status != PlanStatus.Completed && p.Status != PlanStatus.FallingBack)
            {
                string took = g.Provinces[p.Objective].Name;
                if (p.Next.Count > 0)
                {
                    p.Objective = p.Next[0];
                    p.Next.RemoveAt(0);
                    p.Note = $"{took} taken: on to {g.Provinces[p.Objective].Name}";
                    if (tag == g.Player) GameLog.Add(g, $"{p.Name}: {took} is taken; the offensive goes on to {g.Provinces[p.Objective].Name}.", LogKind.Good, p.Objective, tag);
                    UpdateFront(g, p);
                    continue;
                }
                p.Status = PlanStatus.Completed;
                p.Ended = g.Day;
                p.Note = $"Objective taken: {took}";
                if (tag == g.Player) GameLog.Add(g, $"{p.Name}: the objective, {took}, is taken.", LogKind.Good, p.Objective, tag);
            }
            if (p.Front.Count == 0 && p.Status != PlanStatus.Completed) p.Note = "No enemy left along this front";
            else if (p.Status != PlanStatus.Completed && p.Note != null && p.Note.StartsWith("No enemy")) p.Note = null;
            p.Axis = p.Objective > 0 && p.Status != PlanStatus.Completed ? AxisPath(g, tag, p.Front, p.Objective) ?? new List<int>() : new List<int>();
            p.Fallback.RemoveAll(f => !Ours(g, tag, f));

            if (p.Status == PlanStatus.FallingBack) DistributeFallback(g, p, live);
            else Distribute(g, p, live);
            var attacks = new Dictionary<(int stage, int target), List<(PlanUnit pu, Unit u)>>();
            foreach (var (pu, u) in live) Decide(g, p, pu, u, attacks);
            foreach (var t in attacks.Keys.Select(k => k.target).Distinct().ToList()) Coordinate(g, p, t, attacks.Where(kv => kv.Key.target == t).ToList(), live);
            Estimate(g, p, live);

            // dangers to the line and the supply to expect along the axis: whenever the plan is looked at (a division just
            // assigned is reported at once); the computer's plans once a day
            if (!p.Ai || p.ReadyDay != g.Day)
            {
                Dangers(g, p, live);
                // (the forecast is for the player's panel: the computer's plans skip the extra supply computation)
                var ahead = p.Ai ? new List<int>() : p.Axis.Where(x => !Ours(g, tag, x)).ToList();
                if (ahead.Count == 0) p.Forecast = new List<double>();
                else
                {
                    var lv = Supply.Forecast(g, tag, ahead);
                    p.Forecast = p.Axis.Select(x => Ours(g, tag, x) ? (double)Supply.Levels(g, tag)[x] : (double)lv[x]).ToList();
                }
            }
            // once a day: readiness (built while the divisions stand supplied in their places, worn away by the advance)
            if (p.ReadyDay == g.Day) return;
            p.ReadyDay = g.Day;
            if (p.Status == PlanStatus.Preparing || p.Status == PlanStatus.Paused)
            {
                var (_, speed, _, _) = Planning(g, p);
                int able = live.Count(x => !x.pu.Manual);
                int ready = live.Count(x => !x.pu.Manual && !x.u.Oos && (x.pu.Task == PlanTask.InPosition || x.pu.Task == PlanTask.Holding));
                if (able > 0) p.Readiness = Math.Min(1, p.Readiness + (double)ready / able / PrepDays * speed);
            }
            else if (p.Status == PlanStatus.Executing) p.Readiness = Math.Max(0, p.Readiness - 1.0 / 45);
        }

        /// <summary>
        /// The front moves with the fighting: a province taken gives way to the enemy provinces beyond it (towards the
        /// objective); a stretch the enemy has pushed back is redrawn along the new border; ground no longer held by an
        /// enemy drops out. A whole-border front follows the border wherever it runs. A drawn front never grows more than
        /// two provinces wider than it was drawn.
        /// </summary>
        static void UpdateFront(GameState g, BattlePlan p)
        {
            string tag = p.Owner;
            if (p.Enemy != null)
            {
                foreach (int f in p.Front) if (Ours(g, tag, f) && !p.Taken.Contains(f)) p.Taken.Add(f);
                p.Front = Q.AtWar(g, tag, p.Enemy) ? Border(g, tag, p.Enemy) : new List<int>();
                return;
            }
            var next = new List<int>();
            void Add(int x) { if (!next.Contains(x)) next.Add(x); }
            // ground of ours along the front taken by the enemy: the front now runs through it
            foreach (int b in p.Behind) if (OnBorder(g, tag, b)) Add(b);
            foreach (int f in p.Front)
            {
                var pf = g.Provinces[f];
                if (Ours(g, tag, f))
                {
                    if (!p.Taken.Contains(f)) p.Taken.Add(f);
                    foreach (int n in pf.Neighbors) if (OnBorder(g, tag, n) && Forward(g, p, f, n)) Add(n);
                }
                else if (OnBorder(g, tag, f)) Add(f);
                // (a shore still to be landed on stays on the front)
                else if (p.Landing && Shore(g, tag, f)) Add(f);
                else if (Hostile(g, tag, f))
                {
                    // the line here was pushed back: the border now runs a province or two further back
                    foreach (int n in pf.Neighbors)
                    {
                        if (OnBorder(g, tag, n)) Add(n);
                        else if (Hostile(g, tag, n)) foreach (int m in g.Provinces[n].Neighbors) if (OnBorder(g, tag, m) && Dist(g, m, f) < Dist(g, n, f) * 2.5) Add(m);
                    }
                }
            }
            // everything ahead was taken but the objective is not: pick the line up again where the border runs nearest it
            if (next.Count == 0 && p.Objective > 0 && Hostile(g, tag, p.Objective))
            {
                var near = new HashSet<int>(p.Front.Concat(p.Taken));
                for (int hop = 0; hop < 3; hop++) foreach (int x in near.ToList()) foreach (int n in g.Provinces[x].Neighbors) near.Add(n);
                foreach (int x in near.Where(x => OnBorder(g, tag, x)).OrderBy(x => Dist(g, x, p.Objective)).ThenBy(x => x).Take(Math.Max(1, p.Width))) Add(x);
            }
            int cap = Math.Max(p.Width + 2, 3);
            if (next.Count > cap)
            {
                int anchor = p.Objective > 0 ? p.Objective : p.Front.Count > 0 ? p.Front[0] : next[0];
                next = next.OrderBy(x => Dist(g, x, anchor)).ThenBy(x => x).Take(cap).ToList();
            }
            p.Front = next;
            p.Behind = p.Landing ? new List<int>() : next.SelectMany(f => Stages(g, tag, f)).Distinct().OrderBy(x => x).ToList();
        }

        /// <summary>Does the front, having taken `from`, move on to `n`? (Towards the objective; with none, along the border.)</summary>
        static bool Forward(GameState g, BattlePlan p, int from, int n)
        {
            if (p.Objective <= 0) return true;
            if (n == p.Objective) return true;
            return Dist(g, n, p.Objective) <= Dist(g, from, p.Objective) * 1.05;
        }

        /// <summary>
        /// Each division's place in the line. A division keeps its stretch of front while that stretch is there; divisions
        /// whose stretch is gone go to the stretch with the fewest; no stretch is left empty while another has two or more
        /// (taking a division that has held its place at least three days and is not fighting). With an objective, the
        /// stretch nearest it takes a double share (the spearhead). A front in several theatres (a whole border) keeps each
        /// division in the theatre nearest it: the line is balanced within a theatre, not across the sea.
        /// </summary>
        static void Distribute(GameState g, BattlePlan p, List<(PlanUnit pu, Unit u)> live)
        {
            var front = p.Front;
            if (front.Count == 0) { foreach (var (pu, _) in live) pu.Target = 0; return; }
            int spear = p.Objective > 0 ? front.OrderBy(f => Dist(g, f, p.Objective)).ThenBy(f => f).First() : 0;
            double Weight(int f) => f == spear ? 2 : 1;
            var pieces = Pieces(g, p.Owner, front, p.Landing);
            var pieceOf = new Dictionary<int, int>();
            for (int i = 0; i < pieces.Count; i++) foreach (int f in pieces[i]) pieceOf[f] = i;
            List<int> Theatre(Unit u) => pieces.Count <= 1 ? front
                : pieces.OrderBy(pc => pc.Min(f => Dist(g, u.Prov, f))).ThenBy(pc => pc.Min()).First();
            var load = front.ToDictionary(f => f, f => 0);
            foreach (var (pu, _) in live) if (load.ContainsKey(pu.Target)) load[pu.Target]++;
            foreach (var (pu, u) in live.Where(x => !load.ContainsKey(x.pu.Target)).OrderBy(x => x.u.Id))
            {
                int best = Theatre(u).OrderBy(f => (load[f] + 1) / Weight(f)).ThenBy(f => Dist(g, u.Prov, f)).ThenBy(f => f).First();
                if (pu.Target != best) { pu.Target = best; pu.Since = g.Day; pu.Fails = 0; pu.Fought = 0; }
                load[best]++;
            }
            // no stretch of the front left bare while another of the same theatre has divisions to spare
            foreach (int empty in front.ToList())
            {
                if (load[empty] > 0) continue;
                var donor = live.Where(x => !x.pu.Manual && load.TryGetValue(x.pu.Target, out int l) && l >= 2 && g.Day - x.pu.Since >= 3
                                            && pieceOf[x.pu.Target] == pieceOf[empty] && x.u.Battle == 0 && x.u.Defending == 0 && x.u.Transit == null)
                    .OrderBy(x => Dist(g, x.u.Prov, empty)).ThenBy(x => x.u.Id).FirstOrDefault();
                if (donor.pu == null) continue;
                load[donor.pu.Target]--;
                donor.pu.Target = empty;
                donor.pu.Since = g.Day;
                donor.pu.Fails = 0;
                donor.pu.Fought = 0;
                load[empty]++;
            }
        }

        /// <summary>Places on the fallback line: each province of it held, the nearest place for each division, kept once given.</summary>
        static void DistributeFallback(GameState g, BattlePlan p, List<(PlanUnit pu, Unit u)> live)
        {
            var line = p.Fallback;
            if (line.Count == 0) { foreach (var (pu, _) in live) pu.Stage = 0; return; }
            var load = line.ToDictionary(f => f, f => 0);
            foreach (var (pu, _) in live) { pu.Target = 0; if (load.ContainsKey(pu.Stage)) load[pu.Stage]++; }
            foreach (var (pu, u) in live.Where(x => !load.ContainsKey(x.pu.Stage)).OrderBy(x => x.u.Id))
            {
                int best = line.OrderBy(f => load[f]).ThenBy(f => Dist(g, u.Prov, f)).ThenBy(f => f).First();
                pu.Stage = best;
                pu.Since = g.Day;
                load[best]++;
            }
        }

        static string Name(GameState g, int prov) => g.Provinces[prov].Name;

        static void Set(PlanUnit pu, PlanTask t, string why) { pu.Task = t; pu.Reason = why; }

        static string Days(double d) { int n = (int)Math.Max(1, Math.Ceiling(d)); return n == 1 ? "1 day" : $"{n} days"; }

        /// <summary>The engine's reason for a failed attack, without repeating the province ("the attack on X ran out of steam" → "it ran out of steam").</summary>
        static string Why(string reason, string at)
        {
            string pre = $"the attack on {at} ";
            return reason.StartsWith(pre, StringComparison.OrdinalIgnoreCase) ? "it " + reason.Substring(pre.Length) : reason;
        }

        /// <summary>The modifiers that went against an attack (from the battle's last day), for the report of a failure.</summary>
        static string Against(List<string> notes)
        {
            // (the engine's notes: terrain, weather, rivers, forts, trenches, the enemy's air, our own supply and cohesion — not
            // what told for us, such as encircled defenders, our aircraft or the planning bonus)
            var bad = (notes ?? new List<string>()).Where(n => n.StartsWith("Enemy") || n.StartsWith("Our ") || n.StartsWith("Entrenched")
                || n.Contains("−") && !n.StartsWith("Defenders")).Take(4).ToList();
            return bad.Count == 0 ? "" : $"; against us: {string.Join(", ", bad)}";
        }

        /// <summary>What one division does today, and why.</summary>
        static void Decide(GameState g, BattlePlan p, PlanUnit pu, Unit u, Dictionary<(int, int), List<(PlanUnit, Unit)>> attacks)
        {
            string tag = p.Owner;
            pu.Risky = false;
            // the battle it was attacking in is over: what came of it
            // (the defence broke and the division is marching in: the outcome is known once it gets there)
            bool goingIn = pu.BattleId != 0 && u.Battle == 0 && !Ours(g, tag, pu.BProv) && u.Order != null && u.Order.Live && u.Order.Dest == pu.BProv && u.Path.Count > 0 && !u.Back;
            if (pu.BattleId != 0 && u.Battle != pu.BattleId && !goingIn)
            {
                string at = Name(g, pu.BProv);
                if (Ours(g, tag, pu.BProv)) pu.Last = $"Took {at} after {Days(pu.BDays)} of battle (casualties {Util.Fmt.People(pu.BLossA)} against {Util.Fmt.People(pu.BLossD)})";
                else if (u.Order != null && u.Order.Status == OrderStatus.Failed && u.Order.Reason != null)
                    pu.Last = $"The attack on {at} failed after {Days(pu.BDays)}: {Why(u.Order.Reason, at)} (the engine had rated it {pu.BOdds:0.00}×; casualties {Util.Fmt.People(pu.BLossA)} against {Util.Fmt.People(pu.BLossD)}){Against(pu.BNotes)}";
                else pu.Last = $"Left the battle for {at} after {Days(pu.BDays)} (the defence {Math.Round(pu.BProgress)}% broken)";
                pu.LastDay = g.Day;
                pu.BattleId = 0;
            }
            // the result of the last attack (an attack order that failed while the province is still the enemy's)
            if (pu.Fought != 0 && u.Battle == 0)
            {
                // (only attacks made against the odds count: an attack that should have won is tried again)
                if (pu.Fought == pu.Target && Hostile(g, tag, pu.Target) && u.Order != null && u.Order.Plan == p.Id && u.Order.Status == OrderStatus.Failed && pu.Odds < RiskyOdds) pu.Fails++;
                else if (!Hostile(g, tag, pu.Fought)) pu.Fails = 0;
                pu.Fought = 0;
            }
            if (u.Battle != 0) pu.Fought = pu.Target;
            if (pu.Manual)
            {
                string what = u.Order != null && u.Order.Live ? Orders.Describe(g, u) : null;
                Set(pu, PlanTask.Manual, what != null ? $"Under manual orders ({what}) — the plan leaves it alone until it is returned to the plan" : "Under manual orders — the plan leaves it alone until it is returned to the plan");
                return;
            }
            if (u.Transit != null)
            {
                var t = u.Transit;
                bool assault = t.To > 0 && Hostile(g, tag, t.To);
                if (u.Battle != 0 && assault) { Set(pu, PlanTask.Landing, $"Landing at {Name(g, t.To)}: fighting for the beaches"); TrackBattle(g, pu, u); return; }
                if (t.Wait > 0) { Set(pu, PlanTask.Embarking, t.To > 0 ? $"Embarking at {Name(g, t.From)} for {(assault ? "the landing at " : "")}{Name(g, t.To)}" : $"Embarking at {Name(g, t.From)}"); return; }
                Set(pu, PlanTask.AtSea, t.To > 0 ? $"At sea, bound for {(assault ? "a landing at " : "")}{Name(g, t.To)}" : "At sea: the plan takes it over once it is ashore");
                return;
            }
            if (u.RetreatDays > 0) { Set(pu, PlanTask.Retreating, $"Falling back after a lost battle ({u.RetreatDays} more day{(u.RetreatDays == 1 ? "" : "s")})"); return; }
            if (u.Battle != 0)
            {
                var b = g.Battles.FirstOrDefault(x => x.Id == u.Battle);
                if (b == null) { Set(pu, PlanTask.Fighting, "In battle"); return; }
                TrackBattle(g, pu, u);
                string line = b.FrontA.Contains(u.Id) ? "in the front line" : "in reserve, waiting for room in the line";
                Set(pu, PlanTask.Fighting, $"Attacking {Name(g, b.Prov)}: day {b.Days + 1} of the battle, {line}; the engine rates the attack at {b.Ratio:0.00}×, the defence {Math.Round(b.Progress)}% broken (casualties {Util.Fmt.People(b.AtkLoss)} against {Util.Fmt.People(b.DefLoss)})");
                return;
            }
            if (u.Defending != 0)
            {
                var b = g.Battles.FirstOrDefault(x => x.Id == u.Defending);
                Set(pu, PlanTask.Defending, b != null ? $"Defending {Name(g, b.Prov)} against an attack: day {b.Days} of the battle, the attackers have broken {Math.Round(b.Progress)}% of the defence" : "Defending against an attack");
                return;
            }
            if (u.Back && u.Path.Count > 0)
            {
                bool beaten = u.Order != null && u.Order.Type == OrderType.Attack && u.Order.Status == OrderStatus.Failed;
                Set(pu, PlanTask.Retreating, beaten ? $"Pulling back to {Name(g, u.Prov)} after the attack broke down" : $"Turning back to {Name(g, u.Prov)}");
                return;
            }

            // falling back: to its place on the fallback line, and dig in there
            if (p.Status == PlanStatus.FallingBack)
            {
                if (pu.Stage == 0) { Set(pu, PlanTask.NoTarget, "The fallback line is lost: no province of it is ours any more"); return; }
                if (u.Prov != pu.Stage) { MoveUp(g, p, pu, u, pu.Stage, $"Falling back to the fallback line at {Name(g, pu.Stage)}"); return; }
                if (u.Stance != Stance.Entrench && u.Prep <= 0) Military.SetStance(g, new List<Unit> { u }, Stance.Entrench);
                Set(pu, PlanTask.DugIn, u.Entrench > 0 ? $"Dug in on the fallback line at {Name(g, pu.Stage)} (trench level {u.Entrench})" : $"Digging in on the fallback line at {Name(g, pu.Stage)}");
                return;
            }
            if (pu.Target == 0) { if (p.Status == PlanStatus.Completed) Set(pu, PlanTask.Holding, $"Objective taken — holding at {Name(g, u.Prov)}"); else Set(pu, PlanTask.NoTarget, "No enemy province left along this front"); return; }

            // its place in the line: a province of ours next to the stretch of front it faces (or the port, for a landing)
            // (a landing's first shore is taken from the sea, from the port; once a beachhead is ours the offensive goes on overland)
            bool landing = p.Landing && p.Port > 0 && p.Taken.Count == 0 && Shore(g, tag, pu.Target);
            var stages = landing ? new List<int> { p.Port } : Stages(g, tag, pu.Target);
            if (stages.Count == 0) { Set(pu, PlanTask.NoTarget, $"{Name(g, pu.Target)} no longer borders our lines"); return; }
            int stage = stages.Contains(u.Prov) ? u.Prov : stages.Contains(pu.Stage) ? pu.Stage : stages.OrderBy(s => Dist(g, u.Prov, s)).ThenBy(s => s).First();
            pu.Stage = stage;
            var o = u.Order;
            bool planOrder = o != null && o.Live && o.Plan == p.Id;
            if (u.Prov != stage)
            {
                // marching into the province it attacked (or on to its place): leave it be
                if (planOrder && o.Status == OrderStatus.Active && (o.Dest == stage || o.Dest == pu.Target) && u.Path.Count > 0)
                {
                    Set(pu, o.Dest == stage ? PlanTask.ToPosition : PlanTask.Advancing, o.Dest == stage ? Moving(g, stage, pu.Target, landing) : $"Advancing into {Name(g, pu.Target)}");
                    return;
                }
                MoveUp(g, p, pu, u, stage, null, landing);
                return;
            }
            // in its place; an attack already ordered goes on until it is decided (pausing stops new attacks only)
            // a blocked attack (or landing) is tried again every three days
            if (planOrder && o.Dest == pu.Target && o.Status == OrderStatus.Blocked && g.Day >= pu.Retry)
            {
                o.Status = OrderStatus.Cancelled;
                o.Reason = "tried again";
                planOrder = false;
            }
            if (planOrder && o.Dest == pu.Target)
            {
                if (o.Status == OrderStatus.Blocked)
                {
                    Set(pu, PlanTask.Blocked, $"{(o.Type == OrderType.Embark ? "Landing at" : "Attack on")} {Name(g, pu.Target)} held up: {o.Reason} (tried again in {Math.Max(1, pu.Retry - g.Day)} day{(pu.Retry - g.Day <= 1 ? "" : "s")})");
                    return;
                }
                bool held = Q.HostileUnitsIn(g, tag, pu.Target).Any(Military.Able);
                // an attack that has not set off yet is called off while the division is out of supply or worn out
                // (the engine would let it go in at 30% organisation; the plan waits for a proper attack)
                if (held && u.EdgeKm <= 0.01 && !u.Back && (u.Oos || u.Org < ReadyOrg))
                {
                    u.Path.Clear();
                    u.EdgeKm = 0;
                    if (Military.Moving(u.Stance)) u.Stance = Stance.Idle;
                    o.Status = OrderStatus.Cancelled;
                    o.Reason = u.Oos ? "out of supply" : "organisation too low to attack";
                    Cache.TouchUnits(g);
                    planOrder = false;
                }
                else if (held && u.Waiting)
                {
                    // on the road already, the engine holds the attack until the division has its cohesion back
                    Set(pu, PlanTask.Recovering, $"Halted on the road to {Name(g, pu.Target)}: recovering organisation ({Math.Round(u.Org)}%) before it can attack (from {Military.MinAttackOrg}%)");
                    return;
                }
                else
                {
                    string paused = p.Status == PlanStatus.Paused ? " (plan paused: this attack goes on until it is decided)" : "";
                    Set(pu, held ? PlanTask.Attacking : PlanTask.Advancing, (held ? $"Attacking {Name(g, pu.Target)}" : $"Advancing into {Name(g, pu.Target)}") + paused);
                    return;
                }
            }
            string facing = landing ? $"In harbour at {Name(g, stage)}, ready to embark for the landing at {Name(g, pu.Target)}" : $"In position at {Name(g, stage)}, facing {Name(g, pu.Target)}";
            if (p.Status == PlanStatus.Preparing) { Set(pu, PlanTask.InPosition, facing); return; }
            if (p.Status == PlanStatus.Paused) { Set(pu, PlanTask.Holding, $"Plan paused — holding at {Name(g, stage)}, facing {Name(g, pu.Target)}"); return; }
            if (p.Status == PlanStatus.Completed) { Set(pu, PlanTask.Holding, $"Objective taken — holding at {Name(g, stage)}"); return; }
            // executing
            if (u.Oos) { Set(pu, PlanTask.NoSupply, $"Out of supply ({Math.Round(u.Supply * 100)}%): no attack until supply is back above 30%"); return; }
            if (u.Org < ReadyOrg) { Set(pu, PlanTask.Recovering, $"Recovering organisation ({Math.Round(u.Org)}%): the plan attacks from {ReadyOrg}%"); return; }
            if (pu.Fails >= MaxFails) { Set(pu, PlanTask.Stalled, $"{pu.Fails} attacks on {Name(g, pu.Target)} have failed: holding until the front changes or the plan is executed again"); return; }
            if (g.Day < pu.Retry && pu.Task == PlanTask.Blocked) return;
            if (!attacks.TryGetValue((stage, pu.Target), out var l)) attacks[(stage, pu.Target)] = l = new List<(PlanUnit, Unit)>();
            l.Add((pu, u));
        }

        static string Moving(GameState g, int stage, int target, bool landing) =>
            landing ? $"Moving to the harbour at {Name(g, stage)} to embark for the landing at {Name(g, target)}" : $"Moving up to its place in the line at {Name(g, stage)}, facing {Name(g, target)}";

        /// <summary>Send a division to a place of ours (its place in the line, the port, the fallback line), or say why it cannot go.</summary>
        static void MoveUp(GameState g, BattlePlan p, PlanUnit pu, Unit u, int stage, string what, bool landing = false)
        {
            var o = u.Order;
            bool planOrder = o != null && o.Live && o.Plan == p.Id;
            if (planOrder && o.Status == OrderStatus.Active && o.Dest == stage && u.Path.Count > 0)
            {
                Set(pu, p.Status == PlanStatus.FallingBack ? PlanTask.Retreating : PlanTask.ToPosition, what ?? Moving(g, stage, pu.Target, landing));
                return;
            }
            // a closed road is tried again every three days (the reason stays as it was meanwhile)
            if (g.Day < pu.Retry) { if (planOrder && o.Status == OrderStatus.Blocked) Set(pu, PlanTask.Blocked, $"Cannot reach {Name(g, stage)}: {o.Reason} (tried again in {pu.Retry - g.Day} day{(pu.Retry - g.Day == 1 ? "" : "s")})"); return; }
            var grp = new List<Unit> { u };
            bool reuse = planOrder && o.Dest == stage;
            if (!reuse) Orders.Issue(g, grp, OrderType.Move, new[] { new Waypoint { Prov = stage } }, 0, p.Id);
            var res = Military.MoveUnits(g, grp, stage, keepOrder: true);
            // a landing's divisions left in port when the beachhead was taken follow it by sea
            if (!res.Moved && p.Landing && g.Provinces[u.Prov].SeaCell >= 0 && g.Provinces[stage].SeaCell >= 0 && Naval.Sail(g, grp, stage, -1) == null)
            {
                Set(pu, PlanTask.Embarking, $"Embarking at {Name(g, u.Prov)} to join the beachhead at {Name(g, stage)}");
                return;
            }
            if (!res.Moved)
            {
                // moving up keeps to our own ground: if the only way is through the enemy's, the division is cut off
                string why = res.Reason ?? "no route";
                if (Roads.FindPath(g, grp, u.Prov, stage, out _, true, true) != null) why = "cut off — every road there runs through enemy-held ground";
                pu.Retry = g.Day + 3;
                HaltInPlace(g, u);
                // reported once (the order keeps its reason while it waits)
                if (!(reuse && o.Status == OrderStatus.Blocked && o.Reason == why)) Orders.Halt(g, grp, OrderStatus.Blocked, why);
                Set(pu, PlanTask.Blocked, $"Cannot reach {Name(g, stage)}: {why} (tried again in 3 days)");
                return;
            }
            u.Order.Status = OrderStatus.Active;
            u.Order.Reason = null;
            u.Order.Planned = g.Day;
            Set(pu, p.Status == PlanStatus.FallingBack ? PlanTask.Retreating : PlanTask.ToPosition, $"{what ?? Moving(g, stage, pu.Target, landing)} ({Days(res.Days)})");
        }

        /// <summary>Keep what is known of the battle a division attacks in (to report how it ended).</summary>
        static void TrackBattle(GameState g, PlanUnit pu, Unit u)
        {
            var b = g.Battles.FirstOrDefault(x => x.Id == u.Battle);
            if (b == null) return;
            pu.BattleId = b.Id;
            pu.BProv = b.Prov;
            pu.BDays = b.Days;
            pu.BOdds = b.Ratio;
            pu.BProgress = b.Progress;
            pu.BLossA = b.AtkLoss;
            pu.BLossD = b.DefLoss;
            pu.BNotes = new List<string>(b.Notes);
        }

        /// <summary>
        /// A plan's order could not be carried out: whatever march the division was on (an older order's) ends — on the
        /// spot if it had not set off, or back along the road to the province it left (no jump back).
        /// </summary>
        static void HaltInPlace(GameState g, Unit u)
        {
            if (u.Path.Count == 0 || u.Battle != 0) return;
            if (u.EdgeKm > 0.01) { u.Path.RemoveRange(1, u.Path.Count - 1); u.Back = true; }
            else { u.Path.Clear(); u.EdgeKm = 0; if (Military.Moving(u.Stance)) u.Stance = Stance.Idle; }
            Cache.TouchUnits(g);
        }

        /// <summary>An attack called off: the division leaves the battle and walks back from where it stood (no jump back).</summary>
        static void CallOff(GameState g, Unit u, string why)
        {
            if (u.Order != null && u.Order.Live) { u.Order.Status = OrderStatus.Cancelled; u.Order.Reason = why; }
            u.Battle = 0;
            if (u.HoldKm > 0.01 && u.Path.Count > 0) { u.Path.RemoveRange(1, u.Path.Count - 1); u.EdgeKm = u.HoldKm; u.Back = true; }
            else { u.Path.Clear(); u.EdgeKm = 0; }
            u.HoldKm = 0;
            if (Military.Moving(u.Stance)) u.Stance = Stance.Idle;
            Cache.TouchUnits(g);
        }

        /// <summary>
        /// The line attacks together: divisions ready to attack a province wait for those facing it that are only
        /// recovering, as long as the attack they could make alone is a poor one; then all go in at once, from every side
        /// (an attack from several directions is wider and breaks forts). An undefended province is simply walked into.
        /// </summary>
        static void Coordinate(GameState g, BattlePlan p, int target, List<KeyValuePair<(int stage, int target), List<(PlanUnit pu, Unit u)>>> groups, List<(PlanUnit pu, Unit u)> live)
        {
            var ready = groups.SelectMany(kv => kv.Value).ToList();
            bool held = Q.HostileUnitsIn(g, p.Owner, target).Any(Military.Able);
            if (held)
            {
                // divisions that gave up after failed attacks rejoin once the whole line together has the better of it
                var stalled = live.Where(x => x.pu.Target == target && !x.pu.Manual && x.pu.Task == PlanTask.Stalled && x.u.Prov == x.pu.Stage).ToList();
                if (stalled.Count > 0 && Military.Preview(g, ready.Concat(stalled).Select(x => x.u).ToList(), target).Ratio >= 1)
                {
                    foreach (var x in stalled)
                    {
                        x.pu.Fails = 0;
                        if (!groups.Any(kv => kv.Key.stage == x.pu.Stage)) groups.Add(new KeyValuePair<(int, int), List<(PlanUnit, Unit)>>((x.pu.Stage, target), new List<(PlanUnit, Unit)>()));
                        groups.First(kv => kv.Key.stage == x.pu.Stage).Value.Add(x);
                        ready.Add(x);
                    }
                }
                // still on the way to the line, or recovering their cohesion: worth waiting for
                // (a division ready today still carries yesterday's task until it is given one below: it is not counted twice)
                var coming = live.Where(x => x.pu.Target == target && !x.pu.Manual && (x.pu.Task == PlanTask.Recovering || x.pu.Task == PlanTask.ToPosition) && !ready.Any(r => r.pu == x.pu)).ToList();
                double alone = Military.Preview(g, ready.Select(x => x.u).ToList(), target).Ratio;
                if (coming.Count > 0 && ready.Count < (ready.Count + coming.Count) * 0.75 && alone < 1)
                {
                    foreach (var (pu, _) in ready)
                    {
                        pu.Odds = alone;
                        Set(pu, PlanTask.Waiting, $"Ready to attack {Name(g, target)}, waiting for the rest of the line ({ready.Count} of {ready.Count + coming.Count} divisions ready; alone the engine rates the attack at {alone:0.00}×)");
                    }
                    return;
                }
                // the computer does not throw divisions away: a risky attack is not made (the player's plans warn and attack)
                if (p.Ai && alone < RiskyOdds && ready.Count > 0)
                {
                    foreach (var (pu, _) in ready)
                    {
                        pu.Odds = alone;
                        Set(pu, PlanTask.Holding, $"Holding before {Name(g, target)}: the engine rates the attack at {alone:0.00}×, too risky");
                    }
                    return;
                }
            }
            foreach (var kv in groups) Attack(g, p, kv.Key.stage, target, kv.Value, ready.Select(x => x.u).ToList());
        }

        /// <summary>The divisions ready in one place attack the province in front of them together (with the rest of the line: `all`) — overland, or from the sea.</summary>
        static void Attack(GameState g, BattlePlan p, int stage, int target, List<(PlanUnit pu, Unit u)> who, List<Unit> all)
        {
            var grp = who.Select(x => x.u).ToList();
            var defenders = Q.HostileUnitsIn(g, p.Owner, target).Where(Military.Able).ToList();
            double odds = 0;
            if (defenders.Count > 0) odds = Military.Preview(g, all, target).Ratio;
            bool bySea = p.Landing && stage == p.Port && !g.Provinces[target].Neighbors.Contains(stage);
            string err = null;
            if (bySea)
            {
                Orders.Issue(g, grp, OrderType.Embark, new[] { new Waypoint { Prov = target } }, 0, p.Id);
                err = Naval.Sail(g, grp, target, -1);
            }
            else
            {
                Orders.Issue(g, grp, OrderType.Attack, new[] { new Waypoint { Prov = target } }, 0, p.Id);
                var res = Military.MoveUnits(g, grp, target, through: true, keepOrder: true);
                if (!res.Moved) err = res.Reason ?? "no way through";
            }
            foreach (var (pu, u) in who)
            {
                pu.Odds = odds;
                if (err != null)
                {
                    pu.Retry = g.Day + 3;
                    HaltInPlace(g, u);
                    Set(pu, PlanTask.Blocked, bySea ? $"Cannot sail for the landing at {Name(g, target)}: {err}" : $"Cannot attack {Name(g, target)}: {err}");
                    continue;
                }
                if (bySea) { Set(pu, PlanTask.Embarking, $"Embarking at {Name(g, stage)} for the landing at {Name(g, target)}"); continue; }
                if (defenders.Count == 0) { Set(pu, PlanTask.Advancing, $"Advancing into {Name(g, target)}"); continue; }
                pu.Risky = odds < RiskyOdds;
                Set(pu, PlanTask.Attacking, pu.Risky
                    ? $"Attacking {Name(g, target)} — risky: the engine rates our attack at {odds:0.00}× the defence (attacks anyway, as ordered)"
                    : $"Attacking {Name(g, target)} (the engine rates our attack at {odds:0.00}× the defence)");
            }
            if (err != null) Orders.Halt(g, grp, OrderStatus.Blocked, err);
            else if (!bySea) foreach (var u in grp) { u.Order.Planned = g.Day; u.Order.Status = OrderStatus.Active; }
        }

        /// <summary>The engine's estimate for the spearhead's next attack: the divisions facing the province nearest the objective.</summary>
        static void Estimate(GameState g, BattlePlan p, List<(PlanUnit pu, Unit u)> live)
        {
            p.Odds = 0;
            p.OddsAt = 0;
            if (p.Objective <= 0 || p.Front.Count == 0 || p.Status == PlanStatus.Completed || p.Status == PlanStatus.FallingBack) return;
            int spear = p.Front.OrderBy(f => Dist(g, f, p.Objective)).ThenBy(f => f).First();
            p.OddsAt = spear;
            var who = live.Where(x => x.pu.Target == spear && !x.pu.Manual && x.u.Transit == null).Select(x => x.u).ToList();
            // (no division facing it: no estimate, and no province shown; facing an undefended one: open, odds 0)
            if (who.Count == 0) { p.OddsAt = 0; return; }
            if (!Q.HostileUnitsIn(g, p.Owner, spear).Any(Military.Able)) return;
            p.Odds = Military.Preview(g, who, spear).Ratio;
        }

        /// <summary>
        /// Dangers to the line, from the supply network: provinces of ours where the plan's divisions stand (or that it has
        /// taken) that no supply line reaches (cut off), and salients — held on three sides by the enemy, one road back.
        /// </summary>
        static void Dangers(GameState g, BattlePlan p, List<(PlanUnit pu, Unit u)> live)
        {
            string tag = p.Owner;
            p.Warnings = new List<string>();
            p.Danger = new List<int>();
            var lv = Supply.Levels(g, tag);
            var places = live.Where(x => x.u.Transit == null).GroupBy(x => x.u.Prov).ToDictionary(x => x.Key, x => x.Count());
            foreach (int t in p.Taken) if (!places.ContainsKey(t)) places[t] = 0;
            foreach (var kv in places.OrderBy(x => x.Key))
            {
                int prov = kv.Key;
                if (!Ours(g, tag, prov)) continue;
                var pr = g.Provinces[prov];
                string here = kv.Value == 0 ? "" : kv.Value == 1 ? " (1 division of the plan)" : $" ({kv.Value} divisions of the plan)";
                if (lv[prov] <= 0.0001)
                {
                    p.Warnings.Add($"{pr.Name} is cut off: no supply line reaches it{here}");
                    p.Danger.Add(prov);
                    continue;
                }
                var land = pr.Neighbors.Where(n => LandLink(g, prov, n)).ToList();
                int hostile = land.Count(n => Hostile(g, tag, n));
                var friends = land.Where(n => Ours(g, tag, n)).ToList();
                if (hostile >= 3 && friends.Count == 1 && kv.Value > 0)
                {
                    p.Warnings.Add($"{pr.Name} is a salient: the enemy on {hostile} sides, one road back through {Name(g, friends[0])}{here}");
                    p.Danger.Add(prov);
                }
            }
        }

        // ---- the computer's plans ---------------------------------------------------------------------------------------

        /// <summary>
        /// The computer at war with the player plans as the player does: one plan for each stretch of its border with the
        /// player (Shantung, the Yalu …), the divisions near that stretch assigned to it, an objective (the most valuable
        /// province within reach of it), prepared until ready and the odds are good, then executed; paused if the attack goes
        /// badly. Where the nation's war aims hold it back (the historical "hold" and "sitzkrieg" flags) it makes no plans: its
        /// ordinary generals hold the line. It never makes a risky attack (see <see cref="Coordinate"/>). Wars between
        /// computer nations keep the ordinary AI.
        /// </summary>
        public static void AiReview(GameState g, Nation n)
        {
            string tag = n.Tag, foe = g.Player;
            var mine = g.Plans.Where(x => x.Owner == tag && x.Ai).ToList();
            if (foe == null || !Q.AtWar(g, tag, foe) || !g.Nations.TryGetValue(foe, out var fn) || !fn.Alive)
            {
                foreach (var x in mine) Cancel(g, x);
                return;
            }
            // held back by its war aims: no offensive plans (its ordinary generals hold and dig in, as before)
            if (n.GetFlag("hold:" + foe) > g.Now || n.GetFlag("sitzkrieg") > g.Now)
            {
                foreach (var x in mine) Cancel(g, x);
                return;
            }
            var border = Border(g, tag, foe);
            var pieces = Pieces(g, tag, border, false).OrderByDescending(pc => pc.Count).ThenBy(pc => pc.Min()).Take(4).ToList();
            // each stretch keeps the plan whose front lies on it; a plan whose stretch is gone is given up
            var plans = new List<(BattlePlan plan, List<int> piece)>();
            foreach (var x in mine.OrderBy(x => x.Id))
            {
                var pc = pieces.FirstOrDefault(c => x.Front.Any(c.Contains) && !plans.Any(pp => pp.piece == c));
                if (pc == null) { Cancel(g, x); continue; }
                plans.Add((x, pc));
            }
            foreach (var pc in pieces.Where(c => !plans.Any(pp => pp.piece == c)).ToList())
                if (Create(g, tag, new List<Unit>(), new Shape { Front = pc }, null, out var np, ai: true) == null && np != null) plans.Add((np, pc));
            if (plans.Count == 0) return;
            // divisions near the border (two links), free of other plans, to the plan of the stretch nearest them; a garrison stays in the capital
            var near = new HashSet<int>(border.SelectMany(b => Stages(g, tag, b)));
            foreach (int x in near.ToList()) foreach (int nb in g.Provinces[x].Neighbors) if (Ours(g, tag, nb)) near.Add(nb);
            var take = Q.UnitsOf(g, tag).Where(u => u.Plan == 0 && u.Transit == null && !u.InCity && near.Contains(u.Prov)).ToList();
            if (n.Capital > 0) { var cap = take.Where(u => u.Prov == n.Capital).OrderBy(u => u.Str).FirstOrDefault(); if (cap != null) take.Remove(cap); }
            foreach (var grp in take.GroupBy(u => plans.OrderBy(pp => pp.piece.Min(f => Dist(g, u.Prov, f))).ThenBy(pp => pp.plan.Id).First().plan))
                Assign(g, grp.Key, grp.ToList());
            double threshold = 1.05 + (1 - n.Aggression) * 0.35;
            foreach (var (plan, piece) in plans)
            {
                // the front follows the stretch of border; the objective is the best prize within reach of it
                bool moved = !new HashSet<int>(plan.Front).SetEquals(piece);
                bool aim = plan.Objective <= 0 || plan.Status == PlanStatus.Completed || !Hostile(g, tag, plan.Objective);
                if (moved || aim)
                {
                    int obj = aim ? AiObjective(g, tag, piece) : plan.Objective;
                    Edit(g, plan, new Shape { Front = piece, Objectives = obj > 0 ? new List<int> { obj } : new List<int>() });
                }
                bool open = plan.OddsAt > 0 && !Q.HostileUnitsIn(g, tag, plan.OddsAt).Any(Military.Able);
                if ((plan.Status == PlanStatus.Preparing || plan.Status == PlanStatus.Paused) && plan.Objective > 0 && plan.Units.Count > 0 && plan.Readiness >= 0.5 && (open || plan.Odds >= threshold))
                    Execute(g, plan);
                else if (plan.Status == PlanStatus.Executing && plan.Odds > 0 && plan.Odds < threshold * 0.6)
                    Pause(g, plan);
            }
        }

        static int AiObjective(GameState g, string tag, List<int> border)
        {
            var seen = new HashSet<int>(border);
            var q = new Queue<(int prov, int hop)>(border.Select(b => (b, 0)));
            int best = 0;
            double bestScore = double.MinValue;
            while (q.Count > 0)
            {
                var (x, hop) = q.Dequeue();
                var px = g.Provinces[x];
                double score = px.Vp * 2 + px.Dev - hop * 1.5 + (g.Nations.TryGetValue(px.Controller, out var en) && en.Capital == x ? 10 : 0);
                if (score > bestScore || score == bestScore && x < best) { bestScore = score; best = x; }
                if (hop >= 4) continue;
                foreach (int nb in px.Neighbors)
                    if (!seen.Contains(nb) && Hostile(g, tag, nb) && LandLink(g, x, nb)) { seen.Add(nb); q.Enqueue((nb, hop + 1)); }
            }
            return best;
        }
    }
}
