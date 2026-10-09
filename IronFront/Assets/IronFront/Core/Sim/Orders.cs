using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Data;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// What a division is doing, as one value. It is derived from the division's record (route, battle, voyage,
    /// garrison, posture) rather than stored beside it, so it can never disagree with what the division really does.
    /// </summary>
    public enum ArmyState { Idle, Moving, Embarking, Embarked, Disembarking, Garrisoned, Entrenched, Encamped, InCombat, Retreating, Reorganizing }

    /// <summary>The kinds of standing order a force can be given.</summary>
    public enum OrderType { Move, Attack, Garrison, Embark, Follow, Support, Reinforce, Redeploy, Hunt }

    public enum OrderStatus { Queued, Active, Paused, Blocked, Completed, Cancelled, Failed }

    /// <summary>A point a force is sent to: a province, and optionally a spot in it (map px) or its town.</summary>
    public sealed class Waypoint
    {
        public int Prov;
        public float X = -1, Y = -1;
        public bool City;
    }

    /// <summary>
    /// A standing order: kept on each division it was given to (divisions ordered together share its id), carried on
    /// day after day until it is done, cancelled, or something stops it — in which case the reason is kept and the
    /// player told. The route the division is marching is only the means; the order is the intent.
    /// </summary>
    public sealed class Order
    {
        public int Id;
        public OrderType Type;
        public OrderStatus Status = OrderStatus.Active;
        /// <summary>The places still to reach, in order (the first is the one marched to now).</summary>
        public List<Waypoint> Route = new List<Waypoint>();
        /// <summary>For follow and support: the formation (corps) followed; for hunt: the enemy division pursued.</summary>
        public int Target;
        /// <summary>Day issued, and day of the last route planned for it.</summary>
        public int Issued, Planned = -1;
        public string Reason;
        /// <summary>The battle plan that gave this order (0 = given by hand, or by the computer).</summary>
        public int Plan;
        public Waypoint Next => Route.Count > 0 ? Route[0] : null;
        public int Dest => Route.Count > 0 ? Route[Route.Count - 1].Prov : 0;
        public bool Live => Status == OrderStatus.Active || Status == OrderStatus.Blocked || Status == OrderStatus.Queued;
    }

    /// <summary>
    /// The order framework: one way of giving and carrying out orders for the player and the computer alike. Orders are
    /// given through <see cref="Military.MoveUnits"/> (and the calls built on it); each day <see cref="Day"/> carries
    /// them on — planning the next leg once a leg is done or cut short (by taking a province, a blocked road or a
    /// battle won), moving on to the next waypoint, following or supporting a formation — and reports any halt.
    /// </summary>
    public static class Orders
    {
        /// <summary>How far (days of marching) a force in reserve or supporting another moves up to join a battle.</summary>
        public const double ReinforceDays = 4;

        // ---- state ---------------------------------------------------------------------------------------------------

        public static ArmyState StateOf(Unit u)
        {
            if (u.Battle != 0 || u.Defending != 0) return ArmyState.InCombat;
            var t = u.Transit;
            if (t != null) return t.Wait > 0 ? ArmyState.Embarking : t.Unload > 0 ? ArmyState.Disembarking : ArmyState.Embarked;
            if (u.RetreatDays > 0) return ArmyState.Retreating;
            if (u.InCity) return ArmyState.Garrisoned;
            if (u.Path.Count > 0 || (u.GoalProv > 0 && u.GoalProv == u.Prov)) return u.Prep > 0 ? ArmyState.Reorganizing : ArmyState.Moving;
            if (u.Stance == Stance.Entrench) return ArmyState.Entrenched;
            if (u.Stance == Stance.Encamp) return ArmyState.Encamped;
            if (u.Prep > 0) return ArmyState.Reorganizing;
            return ArmyState.Idle;
        }

        /// <summary>Can the division be given a new order now (and if not, why)?</summary>
        public static string CanOrder(Unit u)
        {
            if (u.RetreatDays > 0) return "Falling back after a lost battle";
            return null;
        }

        // ---- giving orders --------------------------------------------------------------------------------------------

        /// <summary>Give a group the same new order (replacing whatever they were doing).</summary>
        public static void Issue(GameState g, IEnumerable<Unit> units, OrderType type, IEnumerable<Waypoint> route, int target = 0, int plan = 0)
        {
            int id = g.NextOrderId++;
            var r = route?.ToList() ?? new List<Waypoint>();
            var list = units.ToList();
            // an order given outside a battle plan takes the division out of the plan's hands (a manual override)
            if (plan == 0) BattlePlans.TakeOver(g, list, "given another order");
            foreach (var u in list)
            {
                var prev = u.Order;
                u.Order = new Order
                {
                    Id = id, Type = type, Target = target, Issued = g.Day, Planned = g.Day, Plan = plan,
                    Route = r.Select(w => new Waypoint { Prov = w.Prov, X = w.X, Y = w.Y, City = w.City }).ToList(),
                };
                if (prev != null && prev.Live && ArmyLog.Enabled) ArmyLog.Note(g, u, $"order {prev.Id} {prev.Type} replaced by {id} {type}");
            }
        }

        /// <summary>Add a waypoint to the end of a group's orders (or start an order with it).</summary>
        public static string Append(GameState g, List<Unit> units, Waypoint wp)
        {
            var with = units.Where(u => u.Order != null && u.Order.Live && (u.Order.Type == OrderType.Move || u.Order.Type == OrderType.Attack)).ToList();
            if (with.Count == 0) return "No march under way to add to";
            foreach (var u in with)
            {
                u.Order.Route.Add(new Waypoint { Prov = wp.Prov, X = wp.X, Y = wp.Y, City = wp.City });
                if (u.Order.Status == OrderStatus.Blocked) u.Order.Status = OrderStatus.Active;
            }
            return null;
        }

        /// <summary>Take out one waypoint (by its place in the route, 0 = the next).</summary>
        public static string RemoveWaypoint(GameState g, List<Unit> units, int index)
        {
            bool any = false;
            foreach (var u in units)
            {
                var o = u.Order;
                if (o == null || index < 0 || index >= o.Route.Count) continue;
                o.Route.RemoveAt(index);
                any = true;
                if (index == 0)
                {
                    // the leg being marched is dropped: stop, and plan for the next one tomorrow (or end the order)
                    u.Path.Clear();
                    u.EdgeKm = 0;
                    u.GoalProv = 0;
                    o.Planned = -1;
                }
                if (o.Route.Count == 0) Finish(g, u, OrderStatus.Cancelled, "Route cleared");
            }
            Cache.TouchUnits(g);
            return any ? null : "No such waypoint";
        }

        /// <summary>
        /// Stop at once: the march ends where the division stands (it falls back to the last province reached). A stop
        /// given by hand takes the division out of its battle plan's hands; a plan halting its own divisions does not.
        /// </summary>
        public static void Stop(GameState g, List<Unit> units, bool manual = true)
        {
            if (manual) BattlePlans.TakeOver(g, units, "stopped");
            foreach (var u in units)
            {
                if (u.Transit != null) continue;
                u.Path.Clear();
                u.EdgeKm = 0;
                u.GoalProv = 0;
                u.After = null;
                u.Join = 0;
                u.JoinMode = 0;
                if (u.Battle != 0) u.Battle = 0;
                if (u.Stance == Stance.March || u.Stance == Stance.ForcedMarch || u.Stance == Stance.Redeploy) u.Stance = Stance.Idle;
                if (u.Order != null && u.Order.Live) Finish(g, u, OrderStatus.Cancelled, "Stopped");
            }
            Cache.TouchUnits(g);
        }

        static void Finish(GameState g, Unit u, OrderStatus status, string reason)
        {
            var o = u.Order;
            if (o == null) return;
            o.Status = status;
            o.Reason = reason;
            if (ArmyLog.Enabled) ArmyLog.Note(g, u, $"order {o.Id} {o.Type} → {status}{(reason != null ? " (" + reason + ")" : "")}");
        }

        /// <summary>
        /// Halt a force's order and tell the player why (one message per formation and reason a day). Blocked orders are
        /// tried again each day; failed ones are given up.
        /// </summary>
        public static void Halt(GameState g, IEnumerable<Unit> units, OrderStatus status, string reason)
        {
            var list = units.Where(u => u.Order != null && u.Order.Live).ToList();
            if (list.Count == 0) return;
            bool news = list.Any(u => u.Order.Status != status || u.Order.Reason != reason);
            foreach (var u in list) Finish(g, u, status, reason);
            var lead = list[0];
            if (!news || lead.Owner != g.Player) return;
            var c = Cache.Of(g);
            if (c.NoticeDay != g.Day) { c.Notices.Clear(); c.NoticeDay = g.Day; }
            var f = Formations.Get(g, lead.Formation);
            bool whole = f != null && list.All(u => u.Formation == f.Id);
            string who = whole ? f.Name : list.Count == 1 ? lead.Name : $"{list.Count} divisions";
            if (!c.Notices.Add(who + "|" + reason)) return;
            string verb = status == OrderStatus.Blocked ? "movement halted" : "order abandoned";
            GameLog.Add(g, $"{who}: {verb} — {reason}.", LogKind.Bad, lead.Prov, lead.Owner);
        }

        // ---- carrying orders on ------------------------------------------------------------------------------------------

        /// <summary>
        /// Each morning, before the day's march: carry every standing order on. Divisions given the same order and standing
        /// together are handled as one group.
        /// </summary>
        public static void Day(GameState g)
        {
            foreach (var u in g.Units.Values) if (u.RetreatDays > 0) { u.RetreatDays--; }
            // (a battle plan's blocked orders are retried by the plan itself, every few days)
            var groups = g.Units.Values.Where(u => u.Order != null && u.Order.Live && u.Transit == null && u.Battle == 0 && u.RetreatDays <= 0
                    && !(u.Order.Plan != 0 && u.Order.Status == OrderStatus.Blocked))
                .GroupBy(u => (u.Order.Id, u.Prov)).Select(x => x.ToList()).ToList();
            foreach (var grp in groups)
            {
                var o = grp[0].Order;
                switch (o.Type)
                {
                    case OrderType.Follow:
                    case OrderType.Support:
                        Accompany(g, grp, o);
                        break;
                    case OrderType.Hunt:
                        Pursue(g, grp, o);
                        break;
                    default:
                        Carry(g, grp, o);
                        break;
                }
            }
            ReserveDay(g);
            // orders that are finished are dropped (kept one day so the panel can show the outcome)
            foreach (var u in g.Units.Values)
                if (u.Order != null && !u.Order.Live && g.Day - Math.Max(u.Order.Planned, u.Order.Issued) > 1) u.Order = null;
        }

        /// <summary>
        /// A group has just finished a leg (the road march or the cross-country walk): tick off the waypoint reached and
        /// finish the order if it was the last, the same day rather than the next morning.
        /// </summary>
        public static void Arrived(GameState g, IEnumerable<Unit> group)
        {
            foreach (var u in group)
            {
                var o = u.Order;
                if (o == null || !o.Live || o.Type == OrderType.Follow || o.Type == OrderType.Support || o.Type == OrderType.Hunt) continue;
                var wp = o.Next;
                if (wp == null || wp.Prov != u.Prov || u.Path.Count > 0) continue;
                if (wp.X >= 0 && u.GoalProv == u.Prov) continue; // still walking to the spot
                if (wp.City && !u.InCity) continue; // the town is entered by the morning's orders
                o.Route.RemoveAt(0);
                o.Planned = -1;
                if (o.Route.Count == 0) Finish(g, u, OrderStatus.Completed, null);
            }
        }

        /// <summary>Carry a group's new order out at once (rather than waiting for the next morning).</summary>
        public static void Kick(GameState g, List<Unit> grp)
        {
            var live = grp.Where(u => u.Order != null && u.Order.Live && u.Transit == null && u.Battle == 0).GroupBy(u => (u.Order.Id, u.Prov)).Select(x => x.ToList());
            foreach (var l in live)
            {
                var o = l[0].Order;
                o.Planned = -1;
                if (o.Type == OrderType.Follow || o.Type == OrderType.Support) Accompany(g, l, o);
                else if (o.Type == OrderType.Hunt) Pursue(g, l, o);
                else Carry(g, l, o);
            }
        }

        /// <summary>A move, attack, garrison or redeployment: march on to the next waypoint.</summary>
        static void Carry(GameState g, List<Unit> grp, Order o)
        {
            var lead = grp[0];
            var wp = o.Next;
            if (wp == null) { foreach (var u in grp) Finish(g, u, OrderStatus.Completed, null); return; }
            // still on the road (or getting under way): nothing to decide
            if (grp.Any(u => u.Path.Count > 0)) return;
            // arrived somewhere further down the route already (a voyage straight on from the port): skip to it
            int k = o.Route.FindIndex(w => w.Prov == lead.Prov);
            if (k > 0) { foreach (var u in grp) u.Order.Route.RemoveRange(0, k); wp = o.Next; }
            if (lead.Prov == wp.Prov)
            {
                // the cross-country leg to the spot runs in FieldDay; the town is entered on arrival
                if (wp.X >= 0 && grp.Any(u => u.GoalProv == u.Prov)) return;
                if (wp.City && grp.Any(u => !u.InCity))
                {
                    string err = Military.CanGarrison(g, grp, wp.Prov);
                    if (err != null) { Halt(g, grp, OrderStatus.Failed, err); return; }
                    foreach (var u in grp) { u.InCity = true; u.SpotProv = 0; }
                }
                foreach (var u in grp) { u.Order.Route.RemoveAt(0); u.Order.Planned = -1; }
                if (o.Route.Count == 0)
                {
                    foreach (var u in grp) Finish(g, u, OrderStatus.Completed, null);
                    Cache.TouchUnits(g);
                    return;
                }
                wp = o.Next;
            }
            if (o.Planned == g.Day && o.Status == OrderStatus.Active) return;
            // plan the next leg (through enemy ground if that is the way; the march stops after each province taken)
            // (a battle plan moves its divisions up through our own ground only; its attacks go into the enemy's)
            var res = Military.MoveUnits(g, grp, wp.Prov, intoCity: wp.City, through: o.Plan == 0 || o.Type != OrderType.Move, keepOrder: true);
            if (!res.Moved)
            {
                // the road is closed: overseas by sea if both ends lie on a coast and the ships are there
                var from = g.Provinces[lead.Prov];
                var to = g.Provinces[wp.Prov];
                if (o.Plan == 0 && from.SeaCell >= 0 && to.SeaCell >= 0 && Naval.Sail(g, grp, wp.Prov, -1) == null)
                {
                    foreach (var u in grp) { u.Order.Planned = g.Day; u.Order.Status = OrderStatus.Active; }
                    return;
                }
                bool waiting = o.Status == OrderStatus.Blocked && g.Day - o.Issued < 30;
                Halt(g, grp, waiting ? OrderStatus.Blocked : OrderStatus.Failed, res.Reason ?? $"no route to {to.Name}");
                return;
            }
            if (wp.X >= 0) Military.SetFieldGoal(g, grp, wp.Prov, wp.X, wp.Y);
            foreach (var u in grp) { u.Order.Planned = g.Day; u.Order.Status = OrderStatus.Active; u.Order.Reason = null; }
        }

        /// <summary>Follow a formation wherever it goes; support one by staying close and joining its battles.</summary>
        static void Accompany(GameState g, List<Unit> grp, Order o)
        {
            var target = Formations.Divisions(g, o.Target).Where(u => u.Transit == null).ToList();
            if (target.Count == 0) { Halt(g, grp, OrderStatus.Failed, "the formation followed is gone (or at sea)"); return; }
            var lead = grp[0];
            var t = target[0];
            int goal = t.Prov;
            if (o.Type == OrderType.Support)
            {
                // in battle: march to it (as attackers into the province fought over, or to stand with the defenders)
                var b = g.Battles.FirstOrDefault(x => x.Id == t.Battle) ?? g.Battles.FirstOrDefault(x => x.Prov == t.Prov);
                if (b != null) goal = b.Prov;
                else if (g.Provinces[lead.Prov].Neighbors.Contains(t.Prov) || lead.Prov == t.Prov) return; // close enough
            }
            if (lead.Prov == goal) return;
            if (grp.Any(u => u.Path.Count > 0) && grp[0].Path[grp[0].Path.Count - 1] == goal) return;
            if (o.Planned == g.Day) return;
            var res = Military.MoveUnits(g, grp, goal, through: o.Type == OrderType.Support, keepOrder: true);
            foreach (var u in grp) u.Order.Planned = g.Day;
            if (!res.Moved) Halt(g, grp, OrderStatus.Blocked, res.Reason ?? "cannot reach the formation");
            else foreach (var u in grp) u.Order.Status = OrderStatus.Active;
        }

        /// <summary>
        /// Attack an enemy division: march on the province it stands in and attack it there, and if it falls back, go
        /// after it, until it is destroyed, out of reach, or at sea.
        /// </summary>
        static void Pursue(GameState g, List<Unit> grp, Order o)
        {
            var lead = grp[0];
            if (!g.Units.TryGetValue(o.Target, out var t) || !Q.AtWar(g, lead.Owner, t.Owner))
            {
                foreach (var u in grp) Finish(g, u, OrderStatus.Completed, g.Units.ContainsKey(o.Target) ? "no longer at war with it" : "the enemy division is destroyed");
                foreach (var u in grp) if (u.Path.Count > 0 && u.Battle == 0) { u.Path.Clear(); u.EdgeKm = 0; if (Military.Moving(u.Stance)) u.Stance = Stance.Idle; }
                Cache.TouchUnits(g);
                return;
            }
            if (t.Transit != null) { Halt(g, grp, OrderStatus.Blocked, $"{t.Name} is at sea"); return; }
            int goal = t.Prov;
            o.Route.Clear();
            o.Route.Add(new Waypoint { Prov = goal });
            if (lead.Prov == goal) return;
            // already marching on it
            if (grp.Any(u => u.Path.Count > 0) && grp[0].Path[grp[0].Path.Count - 1] == goal) return;
            if (o.Planned == g.Day && grp.Any(u => u.Path.Count > 0)) return;
            var res = Military.MoveUnits(g, grp, goal, through: true, keepOrder: true);
            if (!res.Moved)
            {
                // no road leads through: fight forward instead — attack the enemy province next door nearest the quarry
                var here = g.Provinces[lead.Prov];
                var tp = g.Provinces[goal];
                foreach (int nb in here.Neighbors.OrderBy(x => Q.WrapDist(g.Provinces[x], tp)))
                {
                    var q = g.Provinces[nb];
                    if (Q.WrapDist(q, tp) >= Q.WrapDist(here, tp)) break;
                    if (!Q.AtWar(g, lead.Owner, q.Controller) && Q.HostileUnitsIn(g, lead.Owner, nb).Count == 0) continue;
                    res = Military.MoveUnits(g, grp, nb, through: true, keepOrder: true);
                    if (res.Moved) break;
                }
            }
            foreach (var u in grp) u.Order.Planned = g.Day;
            if (!res.Moved) Halt(g, grp, g.Day - o.Issued < 30 ? OrderStatus.Blocked : OrderStatus.Failed, res.Reason ?? $"cannot reach {t.Name}");
            else foreach (var u in grp) { u.Order.Status = OrderStatus.Active; u.Order.Reason = null; }
        }

        /// <summary>Order a group to attack an enemy division wherever it goes.</summary>
        public static string Hunt(GameState g, List<Unit> units, int target)
        {
            if (!g.Units.TryGetValue(target, out var t)) return "No such division";
            var own = units.Where(u => u.Transit == null && u.RetreatDays <= 0).ToList();
            if (own.Count == 0) return "Select troops of ours first";
            if (!Q.AtWar(g, own[0].Owner, t.Owner)) return $"We are not at war with {Names.Nation(g, t.Owner)}";
            foreach (var grp in own.GroupBy(u => u.Prov).Select(x => x.ToList()))
            {
                Issue(g, grp, OrderType.Hunt, new[] { new Waypoint { Prov = t.Prov } }, target);
                foreach (var u in grp) u.Order.Planned = -1;
                Kick(g, grp);
            }
            Cache.TouchUnits(g);
            return null;
        }

        /// <summary>Forces held in reserve move up to battles their side is fighting within a few days' march.</summary>
        static void ReserveDay(GameState g)
        {
            if (g.Battles.Count == 0) return;
            var reserves = g.Units.Values.Where(u => u.Stance == Stance.Reserve && u.Battle == 0 && u.Transit == null && u.Path.Count == 0 && u.RetreatDays <= 0
                && (u.Order == null || !u.Order.Live)).GroupBy(u => (u.Owner, u.Prov, u.Formation)).Select(x => x.ToList()).ToList();
            foreach (var grp in reserves)
            {
                string tag = grp[0].Owner;
                Battle best = null;
                double bestDays = ReinforceDays;
                foreach (var b in g.Battles)
                {
                    bool attacking = b.AttackerTags.Contains(tag) || b.AttackerTags.Any(a => Q.WarAllies(g, tag).Contains(a));
                    bool defending = b.DefenderTags.Contains(tag) || b.DefenderTags.Any(d => Q.WarAllies(g, tag).Contains(d));
                    if (!attacking && !defending) continue;
                    if (Q.WrapDist(g.Provinces[grp[0].Prov], g.Provinces[b.Prov]) > 600) continue;
                    var path = Roads.FindPath(g, grp, grp[0].Prov, b.Prov, out double days, through: false);
                    if (path == null || days > bestDays) continue;
                    best = b;
                    bestDays = days;
                }
                if (best == null) continue;
                var res = Military.MoveUnits(g, grp, best.Prov);
                if (!res.Moved) continue;
                foreach (var u in grp) u.Order.Type = OrderType.Reinforce;
                if (tag == g.Player)
                    GameLog.Add(g, $"{Formations.Get(g, grp[0].Formation)?.Name ?? grp[0].Name} moves up from reserve to the battle of {g.Provinces[best.Prov].Name} ({Math.Max(1, Math.Ceiling(bestDays))} days).", LogKind.War, best.Prov, tag);
            }
        }

        // ---- keeping the record straight ---------------------------------------------------------------------------------

        /// <summary>
        /// Repair contradictions in the divisions' records (from old saves, peace treaties, deaths of the formations they
        /// referred to …). Run after loading and every day.
        /// </summary>
        public static void Validate(GameState g)
        {
            var battles = new HashSet<int>(g.Battles.Select(b => b.Id));
            foreach (var u in g.Units.Values.ToList())
            {
                if (u.Prov <= 0 || u.Prov >= g.Provinces.Length || g.Provinces[u.Prov] == null)
                {
                    var n = g.Nations.TryGetValue(u.Owner, out var nn) ? nn : null;
                    int home = n != null && n.Capital > 0 ? n.Capital : 0;
                    if (home == 0) { g.Units.Remove(u.Id); Repair(g, u, "no valid province: removed"); continue; }
                    u.Prov = home;
                    Repair(g, u, "no valid province: sent home");
                }
                if (u.Battle != 0 && !battles.Contains(u.Battle)) { u.Battle = 0; Repair(g, u, "battle gone"); }
                if (u.Transit != null)
                {
                    if (u.InCity || u.Path.Count > 0 || u.SpotProv != 0 || u.GoalProv != 0)
                    {
                        u.InCity = false; u.Path.Clear(); u.EdgeKm = 0; u.SpotProv = 0; u.GoalProv = 0;
                        Repair(g, u, "at sea and ashore at once");
                    }
                    continue;
                }
                if (u.InCity && u.Path.Count > 0) { u.InCity = false; Repair(g, u, "garrisoned while marching"); }
                if (u.Path.Count == 0 && u.EdgeKm > 0) { u.EdgeKm = 0; Repair(g, u, "on a road with no route"); }
                if (u.Path.Count > 0)
                {
                    // a route must run along links (it can break when roads are destroyed or provinces change hands)
                    int cur = u.Prov;
                    foreach (int nx in u.Path)
                    {
                        if (nx <= 0 || nx >= g.Provinces.Length || Roads.Edge(g, cur, nx) == null) { u.Path.Clear(); u.EdgeKm = 0; if (u.Order != null) u.Order.Planned = -1; Repair(g, u, "broken route"); break; }
                        cur = nx;
                    }
                }
                if (u.GoalProv != 0 && u.GoalProv != u.Prov && u.Path.Count == 0) u.GoalProv = 0;
                var o = u.Order;
                if (o != null)
                {
                    if (o.Live && (o.Type == OrderType.Follow || o.Type == OrderType.Support) && !g.Formations.ContainsKey(o.Target)) { o.Status = OrderStatus.Cancelled; o.Reason = "formation gone"; }
                    if (o.Live && o.Route.Count == 0 && o.Type != OrderType.Follow && o.Type != OrderType.Support && o.Type != OrderType.Hunt) { o.Status = OrderStatus.Completed; }
                    o.Route.RemoveAll(w => w.Prov <= 0 || w.Prov >= g.Provinces.Length);
                }
                if (u.Formation > 0 && g.Formations.TryGetValue(u.Formation, out var f) && f.Owner != u.Owner) { u.Formation = 0; Repair(g, u, "in another nation's formation"); }
            }
        }

        static void Repair(GameState g, Unit u, string what)
        {
            Cache.TouchUnits(g);
            if (ArmyLog.Enabled) ArmyLog.Note(g, u, "repair: " + what);
        }

        /// <summary>Record changes of state for the development log.</summary>
        public static void Track(GameState g)
        {
            if (!ArmyLog.Enabled) return;
            var seen = Cache.Of(g).ArmyStates;
            foreach (var u in g.Units.Values)
            {
                var s = StateOf(u);
                if (seen.TryGetValue(u.Id, out var prev) && prev == s) continue;
                if (seen.ContainsKey(u.Id) || s != ArmyState.Idle)
                    ArmyLog.Note(g, u, $"{(seen.ContainsKey(u.Id) ? prev.ToString() : "new")} → {s}{(u.Order != null ? $" (order {u.Order.Id} {u.Order.Type} {u.Order.Status}{(u.Order.Reason != null ? ": " + u.Order.Reason : "")}, to {u.Order.Dest})" : "")}");
                seen[u.Id] = s;
            }
            foreach (var id in seen.Keys.Where(id => !g.Units.ContainsKey(id)).ToList())
            {
                ArmyLog.Recent.Add($"day {g.Day} · unit {id} · {seen[id]} → destroyed/disbanded");
                seen.Remove(id);
            }
            ArmyLog.Trim();
        }

        /// <summary>A one-line account of a division's standing order for the interface.</summary>
        public static string Describe(GameState g, Unit u)
        {
            var o = u.Order;
            if (o == null) return null;
            string Place(Waypoint w) => w == null ? "" : (w.City ? "the town of " : "") + g.Provinces[w.Prov].Name;
            switch (o.Type)
            {
                case OrderType.Follow: return $"Following {Formations.Get(g, o.Target)?.Name ?? "a formation"}";
                case OrderType.Support: return $"Supporting {Formations.Get(g, o.Target)?.Name ?? "a formation"}";
                case OrderType.Reinforce: return $"Reinforcing at {Place(o.Next)}";
                case OrderType.Hunt: return g.Units.TryGetValue(o.Target, out var hunted) ? $"Attacking {hunted.Name} at {g.Provinces[hunted.Prov].Name}" : "Attacking an enemy division";
                case OrderType.Attack: return $"Attacking towards {Place(o.Route.LastOrDefault())}";
                case OrderType.Garrison: return $"Into {Place(o.Next)}";
                case OrderType.Embark: return $"By sea to {Place(o.Route.LastOrDefault())}";
                case OrderType.Redeploy: return $"Redeploying to {Place(o.Route.LastOrDefault())}";
                default: return o.Route.Count > 1 ? $"Marching to {Place(o.Next)}, then {o.Route.Count - 1} more" : $"Marching to {Place(o.Next)}";
            }
        }
    }

    /// <summary>
    /// Development log of army state changes (off by default; the browser build switches it on in development and reads
    /// it with the <c>armyLog</c> call).
    /// </summary>
    public static class ArmyLog
    {
        public static bool Enabled;
        public static readonly List<string> Recent = new List<string>();

        public static void Note(GameState g, Unit u, string what)
        {
            Recent.Add($"day {g.Day} · unit {u.Id} {u.Owner} '{u.Name}' in {g.Provinces[Math.Max(0, Math.Min(g.Provinces.Length - 1, u.Prov))]?.Name} · {what}");
            Trim();
        }

        public static void Trim()
        {
            if (Recent.Count > 600) Recent.RemoveRange(0, Recent.Count - 500);
        }
    }
}
