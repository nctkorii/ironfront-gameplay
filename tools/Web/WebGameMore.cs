using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using IronFront.Core.Data;
using IronFront.Core.Map;
using IronFront.Core.Sim;
using IronFront.Core.Util;

namespace IronFront.Web
{
    /// <summary>
    /// The browser API for the chain of command, navies and air forces, negotiation, espionage, councils, occupation and
    /// the intelligence picture.
    /// </summary>
    public static partial class WebGame
    {
        static List<int> IntList(Dictionary<string, object> a, string k) => Ints(a, k);
        static List<string> Strs(Dictionary<string, object> a, string k) => Arg(a, k) is List<object> l ? l.Select(o => o as string).Where(x => x != null).ToList() : new List<string>();
        static double Num(Dictionary<string, object> a, string k, double def = 0) => Arg(a, k) is object o ? Json.Num(o) : def;

        // ---- catalog ------------------------------------------------------------------------------------------------

        static void CatalogMore(D d)
        {
            d["shipDefs"] = L(UnitData.Ships.Values, s => new D { ["id"] = s.Id, ["type"] = s.Type.ToString(), ["name"] = s.Name, ["speed"] = s.Speed, ["yard"] = s.Yard, ["power"] = s.Power, ["raid"] = s.Raid, ["desc"] = s.Desc, ["tech"] = s.Tech });
            d["airDefs"] = L(UnitData.Air.Values, s => new D { ["id"] = s.Id, ["type"] = s.Type.ToString(), ["name"] = s.Name, ["range"] = s.Range, ["planes"] = s.Aircraft, ["desc"] = s.Desc, ["tech"] = s.Tech });
            d["policies"] = L(CouncilData.Policies, p => new D { ["id"] = p.Id, ["name"] = p.Name, ["cat"] = p.Category, ["desc"] = p.Desc, ["pp"] = p.Pp, ["fx"] = ModsText(p.Effects), ["support"] = p.Support.Cast<object>().ToList(), ["war"] = p.WarOnly, ["peace"] = p.PeaceOnly, ["tech"] = p.Tech });
            d["councilTraits"] = CouncilData.CouncillorTraits.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            d["spyTraits"] = Espionage.TraitNames.ToDictionary(kv => kv.Key, kv => (object)new D { ["name"] = kv.Value, ["desc"] = Espionage.TraitDesc[kv.Key] });
            d["spyMissions"] = Espionage.Missions.ToDictionary(kv => kv.Key.ToString(), kv => (object)new D { ["name"] = kv.Value.name, ["days"] = kv.Value.days, ["desc"] = kv.Value.desc });
            d["dealKinds"] = Negotiation.KindNames.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value);
            d["subjectNames"] = Negotiation.SubjectNames.Cast<object>().ToList();
            d["weather"] = Weather.Names.Cast<object>().ToList();
            d["armNames"] = Formations.ArmNames.ToDictionary(kv => kv.Key, kv => (object)kv.Value);
            d["levels"] = Formations.LevelNames.Cast<object>().ToList();
            d["eras"] = L(TechData.Eras, e => new D { ["from"] = e.from, ["name"] = e.name });
            d["structureDefs"] = L(Structures.All, s => new D
            {
                ["id"] = s.Id, ["name"] = s.Name, ["cat"] = s.Category, ["desc"] = s.Desc, ["months"] = s.Months, ["city"] = s.City, ["coast"] = s.Coast,
                ["flat"] = s.Flat, ["tech"] = s.Tech, ["year"] = s.Year, ["needs"] = s.Needs?.Select(r => (object)r.ToString()).ToList(),
            });
            d["occPolicies"] = Occupation.Policies.ToDictionary(kv => kv.Key.ToString(), kv => (object)new D { ["name"] = kv.Value.name, ["desc"] = kv.Value.desc, ["extract"] = kv.Value.extract, ["resist"] = kv.Value.resist });
            d["passages"] = SeaLanes.Grid == null ? new List<object>() : L(SeaLanes.Grid.Passages, p => new D { ["name"] = p.Name, ["year"] = p.Year, ["month"] = p.Month, ["prov"] = p.Prov, ["cells"] = p.Cells.Cast<object>().ToList() });
            d["seaStep"] = SeaLanes.Grid?.Step ?? 8;
            d["seaW"] = SeaLanes.Grid?.W ?? 0;
        }

        // ---- the view: what the daily update adds ---------------------------------------------------------------

        static object TransitRow(Unit u)
        {
            var t = u.Transit;
            var (x, y) = Naval.Position(t);
            return new D
            {
                ["from"] = t.From, ["to"] = t.To, ["km"] = R(t.Km, 0), ["done"] = R(t.Done, 0), ["wait"] = R(t.Wait, 1), ["x"] = R(x, 1), ["y"] = R(y, 1),
                ["days"] = t.DaysAtSea, ["unload"] = R(t.Unload, 1), ["assault"] = t.Assault, ["cell"] = t.DestCell,
                ["route"] = t.Route == null ? null : t.Route.Select(v => (object)Math.Round(v, 1)).ToList(),
            };
        }

        static object FleetRow(Fleet f, bool own)
        {
            return new D
            {
                ["id"] = f.Id, ["owner"] = f.Owner, ["name"] = f.Name, ["ships"] = f.Ships.Take(4).Cast<object>().ToList(), ["str"] = R(f.Str, 0), ["org"] = R(f.Org, 0),
                ["base"] = f.Base, ["x"] = R(f.X, 1), ["y"] = R(f.Y, 1), ["mission"] = f.Mission.ToString(), ["tx"] = R(f.TX, 1), ["ty"] = R(f.TY, 1), ["target"] = f.Target,
                ["returning"] = f.Returning, ["radius"] = R(f.Radius, 0), ["power"] = R(Naval.Power(_g, f), 1), ["admiral"] = own ? f.Admiral : null,
                ["route"] = own && f.Route != null && f.Done < f.Km ? f.Route.Select(v => (object)Math.Round(v, 1)).ToList() : null,
                ["done"] = R(f.Done, 0), ["km"] = R(f.Km, 0), ["days"] = f.DaysAtSea,
            };
        }

        static object WingRow(AirWing w, bool own)
        {
            var g = _g;
            var (ax, ay) = Air.Area(g, w);
            return new D
            {
                ["id"] = w.Id, ["owner"] = w.Owner, ["name"] = w.Name, ["type"] = w.Type.ToString(), ["planes"] = w.Planes, ["max"] = w.MaxPlanes, ["org"] = R(w.Org, 0),
                ["base"] = w.Base, ["mission"] = w.Mission.ToString(), ["target"] = w.Target, ["ax"] = R(ax, 1), ["ay"] = R(ay, 1), ["sorties"] = w.Sorties,
                ["range"] = own ? R(Air.Range(g, w), 0) : 0, ["kills"] = own ? w.Kills : 0, ["losses"] = own ? w.Losses : 0,
            };
        }

        static object FormationRow(Formation f, bool own)
        {
            var g = _g;
            return new D
            {
                ["id"] = f.Id, ["owner"] = f.Owner, ["name"] = f.Name, ["level"] = (int)f.Level, ["parent"] = own ? f.Parent : 0,
                ["cmd"] = f.Commanders.Count > 0 ? f.Commanders[0] : null, ["staff"] = own ? f.Commanders.Cast<object>().ToList() : null,
                ["divs"] = own ? (f.Level == FormationLevel.Corps ? g.Units.Values.Count(u => u.Formation == f.Id) : Formations.AllDivisions(g, f.Id).Count) : 0,
            };
        }

        static object LeaderMini(string id)
        {
            var d = Leaders.Get(id);
            if (d == null) return null;
            return new D
            {
                ["id"] = d.Id, ["name"] = d.Name, ["trait"] = d.Trait, ["traitName"] = LeaderData.TraitNames.TryGetValue(d.Trait, out var tn) ? tn : d.Trait,
                ["skill"] = Math.Max(1, d.Skill), ["tag"] = d.Tag, ["from"] = d.From, ["fx"] = ModsText(Leaders.TraitMods(d.Trait)),
            };
        }

        /// <summary>One character per province: the player's intelligence level (0 unknown … 3 confirmed) and what they know of its city.</summary>
        static (string intel, string city) IntelStrings()
        {
            var g = _g;
            string me = g.Player;
            var a = new StringBuilder(g.Provinces.Length);
            var c = new StringBuilder(g.Provinces.Length);
            a.Append('3'); c.Append('3');
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                if (me == null) { a.Append('3'); c.Append('3'); continue; }
                a.Append((char)('0' + (int)Intel.LevelAt(g, me, i)));
                c.Append((char)('0' + Intel.CityVis(g, me, i)));
            }
            return (a.ToString(), c.ToString());
        }

        /// <summary>
        /// Troops the player cannot see now: estimated stacks (from agents) and last-known positions of those that left
        /// the picture: [province, owner, count, arm, age in days, source, estimated].
        /// </summary>
        static List<object> Ghosts()
        {
            var g = _g;
            string me = g.Player;
            var o = new List<object>();
            if (me == null) return o;
            var vis = Intel.Visible(g, me);
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                if (vis.Contains(i)) continue;
                var lvl = Intel.LevelAt(g, me, i);
                var p = g.Provinces[i];
                double net = Math.Max(Intel.Network(g, me, p.Controller), Intel.Network(g, me, p.Owner));
                if (net >= Intel.EstimateThreshold)
                {
                    foreach (var grp in Q.UnitsIn(g, i).Where(u => u.Owner != me && !Intel.SharesWith(g, u.Owner, me)).GroupBy(u => u.Owner))
                    {
                        var dom = grp.GroupBy(u => u.Type).OrderByDescending(x => x.Count()).First().Key;
                        o.Add(new List<object> { i, grp.Key, Intel.Estimate(g, me, i, grp.Count()), UnitData.Land[dom].Id, 0, "spy", true });
                    }
                    continue;
                }
                if (!g.Intel.TryGetValue(i, out var rec) || rec.Seen < 0 || rec.Troops.Count == 0) continue;
                int age = g.Day - rec.Seen;
                if (age > 120) continue;
                foreach (var t in rec.Troops) o.Add(new List<object> { i, t.Owner, t.Count, t.Type, age, rec.Source, lvl == IntelLevel.Estimated });
            }
            return o;
        }

        static void ViewMore(D d, bool full)
        {
            var g = _g;
            string me = g.Player;
            d["fleets"] = L(g.Fleets.Values.Where(f => me == null || Intel.CanSeeFleet(g, me, f)), f => FleetRow(f, f.Owner == me));
            d["wings"] = L(g.Wings.Values.Where(w => me == null || Intel.CanSeeWing(g, me, w)), w => WingRow(w, w.Owner == me));
            d["clashes"] = L(g.Clashes, c => new List<object> { c.x, c.y, c.kind });
            // buildings on the map: ours, and others' only where we see the town in full
            d["structures"] = L(g.Structures.Where(s => me == null || s.Owner == me || Intel.CityVis(g, me, s.Prov) >= 3), s => new D
            {
                ["id"] = s.Id, ["kind"] = s.Kind, ["owner"] = s.Owner, ["prov"] = s.Prov, ["x"] = R(s.X, 2), ["y"] = R(s.Y, 2), ["rot"] = R(s.Rot, 0),
                ["months"] = R(s.Months, 1), ["total"] = R(s.Total, 1),
            });
            // disasters of the last months, for the map's effects: [kind, day struck, provinces…]
            d["fx"] = L(g.Disasters.Where(x => g.Now - x.Month <= 7 && g.Day - x.Day <= 200), x => (object)new List<object> { x.Kind.ToString(), x.Day }.Concat(x.Provs.Cast<object>()).ToList());
            var (intel, city) = IntelStrings();
            d["intel"] = intel;
            d["city"] = city;
            d["ghosts"] = Ghosts();
            var wx = new StringBuilder(g.Provinces.Length);
            for (int i = 0; i < g.Provinces.Length; i++) wx.Append((char)('0' + (i == 0 ? 0 : g.Provinces[i].Wx)));
            d["wx"] = wx.ToString();
            // formations: our own in full, others only as seen on the map
            var seenForms = new HashSet<int>();
            if (d.TryGetValue("units", out var uo) && uo is List<object> ul)
                foreach (var row in ul) if (row is D ud && ud["f"] is int fid && fid > 0) seenForms.Add(fid);
            d["formations"] = L(g.Formations.Values.Where(f => f.Owner == me || seenForms.Contains(f.Id)), f => FormationRow(f, f.Owner == me));
            var leaderIds = g.Formations.Values.Where(f => f.Owner == me || seenForms.Contains(f.Id)).SelectMany(f => f.Owner == me ? f.Commanders : f.Commanders.Take(1)).Distinct().ToList();
            if (me != null && g.Nations.TryGetValue(me, out var mn)) leaderIds.AddRange(mn.Generals.Where(x => !leaderIds.Contains(x)));
            // our admirals, for the fleets' portraits
            if (me != null) leaderIds.AddRange(g.Fleets.Values.Where(f => f.Owner == me && f.Admiral != null && !leaderIds.Contains(f.Admiral)).Select(f => f.Admiral).Distinct().ToList());
            d["leaders"] = leaderIds.ToDictionary(x => x, x => LeaderMini(x));
            d["transferReady"] = L(g.TransferReady, t => t.Cast<object>().ToList());
            g.TransferReady.Clear();
            d["proposals"] = me == null ? new List<object>() : L(g.Proposals.Where(p => p.Status == ProposalStatus.Pending && (p.To == me || p.From == me)), ProposalRow);
            d["plans"] = me == null ? new List<object>() : L(g.Plans.Where(p => p.Owner == me), PlanRow);
            if (full)
            {
                d["migrated"] = g.Migrated;
                g.Migrated = false;
                d["occupied"] = me == null ? 0 : g.Provinces.Count(p => p != null && p.Id > 0 && p.Controller == me && p.Owner != me);
            }
        }

        // ---- dispatch -------------------------------------------------------------------------------------------------

        static string Dispatch2(string method, Dictionary<string, object> a)
        {
            var g = _g;
            string me = g?.Player;
            switch (method)
            {
                // the chain of command
                case "formation": return Ok(FormationDetail(I(a, "id")));
                case "merge":
                {
                    var units = MyUnits(a);
                    if (units.Count == 0) return Fail("No divisions");
                    var f = Formations.Merge(g, units, I(a, "into"));
                    return Ok(new D { ["formation"] = f?.Id ?? 0, ["view"] = Lite(false) });
                }
                case "detach":
                {
                    var units = MyUnits(a);
                    if (units.Count == 0) return Fail("Choose divisions to detach");
                    var f = Formations.Detach(g, units);
                    return Ok(new D { ["formation"] = f.Id, ["view"] = Lite(false) });
                }
                case "attachFormation": { var err = Formations.Attach(g, I(a, "id"), I(a, "parent")); return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err); }
                case "raise":
                {
                    var f = Formations.Raise(g, me, IntList(a, "ids"));
                    return f == null ? Fail("Choose corps (or armies) of ours") : Ok(new D { ["formation"] = f.Id, ["view"] = Lite(false) });
                }
                case "renameFormation": Formations.Rename(g, I(a, "id"), S(a, "name")); return Ok(new D { ["view"] = Lite(false) });
                case "addCommander":
                {
                    var err = Formations.AddCommander(g, me, I(a, "id"), S(a, "general"));
                    if (err == null && B(a, "lead")) Formations.Appoint(g, I(a, "id"), S(a, "general"));
                    return err == null ? Ok(new D { ["formation"] = FormationDetail(I(a, "id")), ["view"] = Lite(false) }) : Fail(err);
                }
                case "removeCommander": Formations.RemoveCommander(g, I(a, "id"), S(a, "general")); return Ok(new D { ["formation"] = FormationDetail(I(a, "id")), ["view"] = Lite(false) });
                case "appointCommander":
                {
                    var err = Formations.Appoint(g, I(a, "id"), S(a, "general"));
                    return err == null ? Ok(new D { ["formation"] = FormationDetail(I(a, "id")), ["view"] = Lite(false) }) : Fail(err);
                }
                case "recall":
                {
                    var err = Formations.Recall(g, me, MyUnits(a), out double refund);
                    return err == null ? Ok(new D { ["refund"] = R(refund, 0), ["view"] = View() }) : Fail(err);
                }
                case "transfer":
                {
                    // move divisions between two corps standing together
                    var into = Formations.Get(g, I(a, "into"));
                    if (into == null || into.Owner != me) return Fail("No such corps");
                    var units = MyUnits(a);
                    if (units.Count == 0) return Fail("No divisions");
                    int total = g.Units.Values.Count(u => u.Formation == into.Id) + units.Count(u => u.Formation != into.Id);
                    if (total > Formations.MaxDivisionsPerCorps) return Fail($"A corps holds at most {Formations.MaxDivisionsPerCorps} divisions");
                    Formations.Merge(g, units, into.Id);
                    return Ok(new D { ["view"] = Lite(false) });
                }
                case "moveEx":
                {
                    var r = Move(Ints(a, "units"), I(a, "target"), I(a, "join"), (byte)I(a, "mode"), B(a, "city"),
                        Arg(a, "x") != null ? (float)Num(a, "x") : -1, Arg(a, "y") != null ? (float)Num(a, "y") : -1);
                    return Ok(r);
                }
                // ---- standing orders -------------------------------------------------------------------------------
                case "orderStop":
                {
                    var units = MyUnits(a);
                    if (units.Count == 0) return Fail("No divisions of ours selected");
                    Orders.Stop(g, units);
                    return Ok(new D { ["msg"] = units.Count == 1 ? $"{units[0].Name} halts." : "The troops halt.", ["view"] = Lite(false) });
                }
                case "orderAppend":
                {
                    var units = MyUnits(a);
                    int prov = I(a, "target");
                    if (units.Count == 0 || prov <= 0) return Fail("Nothing to add a waypoint to");
                    var wp = new Waypoint { Prov = prov, X = Arg(a, "x") != null ? (float)Num(a, "x") : -1, Y = Arg(a, "y") != null ? (float)Num(a, "y") : -1, City = B(a, "city") };
                    var err = Orders.Append(g, units, wp);
                    if (err != null)
                    {
                        // nothing under way: the waypoint simply becomes the order
                        var r = Move(units.Select(u => u.Id).ToList(), prov, 0, 0, wp.City, wp.X, wp.Y);
                        return Ok(r);
                    }
                    int n = units.First(u => u.Order != null).Order.Route.Count;
                    return Ok(new D { ["msg"] = $"Waypoint {n}: {g.Provinces[prov].Name}.", ["view"] = Lite(false) });
                }
                case "orderRemoveWaypoint":
                {
                    var err = Orders.RemoveWaypoint(g, MyUnits(a), I(a, "index"));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "orderFollow":
                {
                    var units = MyUnits(a).Where(u => u.Transit == null).ToList();
                    var target = Formations.Get(g, I(a, "target"));
                    if (units.Count == 0) return Fail("No divisions of ours selected");
                    if (target == null || target.Owner != me) return Fail("No such formation of ours");
                    if (units.Any(u => u.Formation == target.Id)) return Fail("A formation cannot follow itself");
                    bool support = B(a, "support");
                    Orders.Issue(g, units, support ? OrderType.Support : OrderType.Follow, null, target.Id);
                    Orders.Kick(g, units);
                    return Ok(new D { ["msg"] = support ? $"Supporting the {target.Name}: we stay close and join its battles." : $"Following the {target.Name}.", ["view"] = Lite(false) });
                }
                case "orderHunt":
                {
                    // attack an enemy division: go after it wherever it goes, until it is destroyed
                    var units = MyUnits(a).Where(u => u.Transit == null).ToList();
                    if (units.Count == 0) return Fail("No divisions of ours selected");
                    int tid = I(a, "target");
                    string err = Orders.Hunt(g, units, tid);
                    if (err != null) return Fail(err);
                    var t = g.Units[tid];
                    return Ok(new D { ["msg"] = $"Attacking {t.Name} at {g.Provinces[t.Prov].Name}: our troops go after it wherever it goes.", ["view"] = Lite(false) });
                }
                case "moveGroup": return Ok(MoveGroup(a));
                // ---- battle plans ---------------------------------------------------------------------------------
                // development only: a fixed scenario for the tests (see WebFixtures.cs)
                case "fixture": { var v = Fixture(a); return v == null ? Fail("No such fixture") : Ok(v); }
                case "planCandidates":
                {
                    // the enemy border (a front), the enemy coast beyond it (a landing), and the nations along the border (whole fronts)
                    var border = BattlePlans.Candidates(g, me);
                    var enemies = border.Select(x => g.Provinces[x].Controller).Distinct().Where(t => t != null).ToList();
                    return Ok(new D
                    {
                        ["provs"] = border.Cast<object>().ToList(), ["coasts"] = BattlePlans.Coasts(g, me).Cast<object>().ToList(),
                        ["enemies"] = L(enemies, t => new D { ["tag"] = t, ["name"] = Names.Nation(g, t), ["count"] = border.Count(x => g.Provinces[x].Controller == t) }),
                    });
                }
                case "planCheck":
                {
                    var shape = PlanShape(a);
                    string err = BattlePlans.Check(g, me, shape, out var front, out var axis, out int port);
                    // (the chained arrows: the way from each objective to the next)
                    var legs = err == null && shape.Objectives.Count > 1
                        ? BattlePlans.Legs(g, new BattlePlan { Owner = me, Objective = shape.Objectives[0], Next = shape.Objectives.Skip(1).ToList() }) : new List<List<int>>();
                    return Ok(new D { ["error"] = err, ["axis"] = axis.Cast<object>().ToList(), ["front"] = front.Cast<object>().ToList(), ["port"] = port, ["legs"] = L(legs, l => l.Cast<object>().ToList()) });
                }
                case "planCreate":
                {
                    string err = BattlePlans.Create(g, me, MyUnits(a), PlanShape(a), S(a, "name"), out var plan);
                    if (err != null) return Fail(err);
                    string what = plan.Landing ? $"to embark at {g.Provinces[plan.Port].Name} for a landing" : $"up to a {plan.Front.Count}-province front";
                    return Ok(new D { ["plan"] = plan.Id, ["msg"] = plan.Units.Count == 1 ? $"{plan.Name}: 1 division moves {what}." : $"{plan.Name}: {plan.Units.Count} divisions move {what}.", ["view"] = Lite(false) });
                }
                case "planEdit":
                {
                    var plan = BattlePlans.Get(g, I(a, "id"));
                    if (plan == null || plan.Owner != me) return Fail("No such plan");
                    string err = null;
                    if (Arg(a, "front") != null || Arg(a, "objective") != null || Arg(a, "objectives") != null || Arg(a, "fallback") != null || Arg(a, "enemy") != null)
                        err = BattlePlans.Edit(g, plan, PlanShape(a, edit: true));
                    if (err != null) return Fail(err);
                    var add = Ints(a, "add").Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == me).ToList();
                    if (add.Count > 0) BattlePlans.Assign(g, plan, add);
                    var remove = Ints(a, "remove").Where(g.Units.ContainsKey).Select(i => g.Units[i]).Where(u => u.Owner == me && u.Plan == plan.Id).ToList();
                    if (remove.Count > 0) BattlePlans.Release(g, remove);
                    if (add.Count > 0 || remove.Count > 0) BattlePlans.Step(g, plan);
                    return Ok(new D { ["plan"] = plan.Id, ["view"] = Lite(false) });
                }
                case "planCmd":
                {
                    var plan = BattlePlans.Get(g, I(a, "id"));
                    if (plan == null || plan.Owner != me) return Fail("No such plan");
                    string cmd = S(a, "cmd"), err = null, msg = null;
                    switch (cmd)
                    {
                        case "execute":
                        case "resume":
                            err = BattlePlans.Execute(g, plan);
                            msg = $"{plan.Name}: executing — readiness {Math.Round(plan.Readiness * 100)}% (attack +{Math.Round(BattlePlans.Planning(g, plan).cap * plan.Readiness * 100)}%).";
                            break;
                        case "pause": err = BattlePlans.Pause(g, plan); msg = $"{plan.Name}: paused — no new attacks; battles under way are fought out."; break;
                        case "fallback": err = BattlePlans.FallBack(g, plan); msg = $"{plan.Name}: falling back to the fallback line, to dig in there."; break;
                        case "front": err = BattlePlans.ToFront(g, plan); msg = $"{plan.Name}: back to the front."; break;
                        case "cancel": BattlePlans.Cancel(g, plan); msg = $"{plan.Name} cancelled: its divisions are under your orders again."; break;
                        default: err = "Unknown command"; break;
                    }
                    return err != null ? Fail(err) : Ok(new D { ["msg"] = msg, ["view"] = Lite(false) });
                }
                case "planReturn":
                {
                    string err = BattlePlans.ReturnToPlan(g, MyUnits(a));
                    return err != null ? Fail(err) : Ok(new D { ["msg"] = "Back under the plan's orders.", ["view"] = Lite(false) });
                }
                // the supply map mode: our supply level in every province ('0'–'9', '-' where we have none to give)
                case "supplyMap":
                {
                    if (me == null) return Ok(new D { ["levels"] = "" });
                    var lv = Supply.Levels(g, me);
                    var sb = new StringBuilder(g.Provinces.Length);
                    for (int i = 0; i < g.Provinces.Length; i++)
                    {
                        var p = g.Provinces[i];
                        if (i == 0 || p == null || !Q.Friendly(g, me, p.Controller)) { sb.Append('-'); continue; }
                        sb.Append((char)('0' + (int)Math.Round(Math.Max(0, Math.Min(1, lv[i])) * 9)));
                    }
                    return Ok(new D { ["levels"] = sb.ToString() });
                }
                case "leaveCity":
                {
                    var units = MyUnits(a).Where(u => u.InCity).ToList();
                    if (units.Count == 0) return Fail("None of these divisions is in a town");
                    foreach (var u in units) { u.InCity = false; u.Order = null; }
                    Cache.TouchUnits(g);
                    return Ok(new D { ["msg"] = "The garrison marches out of the town and deploys in the province.", ["view"] = Lite(false) });
                }
                case "routePreview": return Ok(RoutePreview(a));
                case "armyLog":
                {
                    if (Arg(a, "enable") != null) ArmyLog.Enabled = B(a, "enable");
                    return Ok(new D { ["enabled"] = ArmyLog.Enabled, ["log"] = ArmyLog.Recent.Skip(Math.Max(0, ArmyLog.Recent.Count - 300)).Cast<object>().ToList() });
                }
                case "armyState":
                {
                    // (development and tests: the engine's own record of divisions)
                    var ids = Ints(a, "units");
                    var list = (ids.Count > 0 ? ids.Where(g.Units.ContainsKey).Select(i => g.Units[i]) : g.Units.Values.Where(u => u.Owner == me)).ToList();
                    return Ok(L(list, u => new D
                    {
                        ["id"] = u.Id, ["prov"] = u.Prov, ["state"] = Orders.StateOf(u).ToString(), ["stance"] = u.Stance.ToString(), ["path"] = u.Path.Cast<object>().ToList(),
                        ["edgeKm"] = R(u.EdgeKm, 1), ["battle"] = u.Battle, ["city"] = u.InCity, ["transit"] = u.Transit != null, ["formation"] = u.Formation,
                        ["order"] = OrderRow(u), ["org"] = R(u.Org, 1), ["str"] = R(u.Str, 1), ["retreat"] = u.RetreatDays, ["spot"] = u.SpotProv, ["goal"] = u.GoalProv,
                    }));
                }
                case "seaMove": return Ok(SeaMove(a));
                case "seaQuote": return Ok(SeaQuote(a));

                // navies and air forces
                case "testDisaster":
                {
                    // (developer aid: preview a disaster's effects on the map)
                    Disasters.Trigger(g, (DisasterKind)Enum.Parse(typeof(DisasterKind), S(a, "kind")), I(a, "prov"));
                    return Ok(new D { ["view"] = Lite(false) });
                }
                case "buildOptions":
                {
                    int prov = I(a, "prov");
                    if (prov <= 0 || prov >= g.Provinces.Length) return Fail("No province");
                    return Ok(new D
                    {
                        ["prov"] = prov, ["slots"] = Economy.ConstructionSlots(g, me),
                        ["busy"] = g.Nations[me].Constructions.Count + g.Structures.Count(s => s.Owner == me && s.Months > 0),
                        ["options"] = L(Structures.All, s => new D { ["id"] = s.Id, ["cost"] = R(Structures.Cost(g, me, prov, s), 0), ["err"] = Structures.CanBuild(g, me, prov, s.Id) }),
                    });
                }
                case "place":
                {
                    var err = Structures.Place(g, me, I(a, "prov"), S(a, "kind"), (float)Num(a, "x"), (float)Num(a, "y"), (float)Num(a, "rot"));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "demolishStructure":
                {
                    var err = Structures.Demolish(g, me, I(a, "id"));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "fleetMission":
                {
                    var m = (FleetMission)Enum.Parse(typeof(FleetMission), S(a, "mission"));
                    var err = Naval.SetMission(g, me, I(a, "id"), m, (float)Num(a, "x"), (float)Num(a, "y"), I(a, "prov"));
                    if (err == null && Arg(a, "radius") != null && g.Fleets.TryGetValue(I(a, "id"), out var fl)) fl.Radius = Math.Max(150, Math.Min(1500, Num(a, "radius")));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "fleetRebase": { var err = Naval.Rebase(g, me, I(a, "id"), I(a, "prov")); return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err); }
                case "fleetSplit": { var err = Naval.Split(g, me, I(a, "id"), Ints(a, "ships").ToArray()); return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err); }
                case "fleetMerge": { var err = Naval.MergeFleets(g, me, I(a, "id"), I(a, "other")); return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err); }
                case "fleetAdmiral":
                {
                    var err = Leaders.AssignAdmiral(g, me, I(a, "id"), S(a, "leader"));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "admirals":
                {
                    // the flag officers we may give a fleet, and which fleet each commands now
                    return Ok(new D
                    {
                        ["list"] = L(Leaders.Admirals(g, me), d => new D
                        {
                            ["row"] = LeaderRow(d),
                            ["fleet"] = g.Fleets.Values.FirstOrDefault(f => f.Owner == me && f.Admiral == d.Id)?.Id ?? 0,
                        }),
                    });
                }
                case "wingMission":
                {
                    var m = (AirMission)Enum.Parse(typeof(AirMission), S(a, "mission"));
                    var err = Air.SetMission(g, me, I(a, "id"), m, I(a, "prov"), (float)Num(a, "x"), (float)Num(a, "y"));
                    return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err);
                }
                case "wingRebase": { var err = Air.Rebase(g, me, I(a, "id"), I(a, "prov")); return err == null ? Ok(new D { ["view"] = Lite(false) }) : Fail(err); }

                // negotiation
                case "dealOptions": return Ok(DealOptions(S(a, "partner")));
                case "dealEvaluate": return Ok(DealEvaluate(a));
                case "propose":
                {
                    var p = DraftFrom(a);
                    var res = Negotiation.Send(g, p, out var err);
                    if (res == null) return Fail(err);
                    var counter = g.Proposals.LastOrDefault(x => x.CounterOf == res.Id);
                    return Ok(new D { ["status"] = res.Status.ToString(), ["counter"] = counter == null ? null : ProposalRow(counter), ["view"] = View() });
                }
                case "proposalAnswer":
                {
                    var p = Negotiation.Find(g, I(a, "id"));
                    if (p == null || p.To != me) return Fail("No such proposal");
                    string ans = S(a, "answer");
                    if (ans == "accept") { var err = Negotiation.Accept(g, p); if (err != null) return Fail(err); }
                    else if (ans == "reject") Negotiation.Reject(g, p, me);
                    else if (ans == "counter")
                    {
                        var draft = DraftFrom(a);
                        var c = Negotiation.Counter(g, p, draft.Items, out var err);
                        if (c == null) return Fail(err);
                        var counter = g.Proposals.LastOrDefault(x => x.CounterOf == c.Id);
                        return Ok(new D { ["status"] = c.Status.ToString(), ["counter"] = counter == null ? null : ProposalRow(counter), ["view"] = View() });
                    }
                    return Ok(new D { ["status"] = p.Status.ToString(), ["view"] = View() });
                }
                case "proposal": { var p = Negotiation.Find(g, I(a, "id")); return p == null ? Fail("No such proposal") : Ok(ProposalRow(p)); }
                case "treaties": return Ok(Treaties(S(a, "partner")));
                case "diplomacy": return Ok(DiplomacyOverview());
                case "unilateral":
                {
                    var r = Diplomacy.Do(g, me, S(a, "target"), (DiploAction)Enum.Parse(typeof(DiploAction), S(a, "action")));
                    return Ok(new D { ["ok"] = r.Ok, ["msg"] = r.Msg, ["view"] = View() });
                }

                // espionage
                case "spies": return Ok(SpiesView());
                case "recruitSpy": { var err = Espionage.Recruit(g, me, I(a, "index")); return err == null ? Ok(SpiesView()) : Fail(err); }
                case "deploySpy": { var err = Espionage.Deploy(g, me, I(a, "id"), S(a, "target")); return err == null ? Ok(SpiesView()) : Fail(err); }
                case "spyMission":
                {
                    var m = (SpyMission)Enum.Parse(typeof(SpyMission), S(a, "mission"));
                    var err = Espionage.SetMission(g, me, I(a, "id"), m, I(a, "prov"), S(a, "arg"));
                    return err == null ? Ok(SpiesView()) : Fail(err);
                }
                case "recallSpy": { var err = Espionage.Recall(g, me, I(a, "id")); return err == null ? Ok(SpiesView()) : Fail(err); }
                case "dismissSpy": Espionage.Dismiss(g, me, I(a, "id")); return Ok(SpiesView());
                case "counterIntel": g.Nations[me].CounterIntel = Math.Max(0, Math.Min(3, I(a, "level"))); return Ok(SpiesView());

                // councils
                case "council": return Ok(CouncilView(Strs(a, "enact"), Strs(a, "repeal")));
                case "lobby": { var err = Council.Lobby(g, me, S(a, "policy"), I(a, "body")); return err == null ? Ok(CouncilView(Strs(a, "enact"), Strs(a, "repeal"))) : Fail(err); }
                case "convene":
                {
                    var enact = Strs(a, "enact");
                    var repeal = Strs(a, "repeal");
                    var err = Council.CheckAgenda(g, me, enact, repeal);
                    if (err != null) return Fail(err);
                    var res = Council.Convene(g, me, enact, repeal);
                    g.Pending.RemoveAll(p => p.Kind == PendingKind.Council);
                    return Ok(new D
                    {
                        ["results"] = L(res, r => new D { ["policy"] = r.policy, ["repeal"] = r.repeal, ["passed"] = r.passed, ["why"] = r.why }),
                        ["council"] = CouncilView(new List<string>(), new List<string>()), ["view"] = View(),
                    });
                }

                // occupation
                case "occupation": return Ok(OccupationView());
                case "occPolicy":
                    Occupation.SetPolicy(g, me, S(a, "owner"), (OccupationPolicy)Enum.Parse(typeof(OccupationPolicy), S(a, "policy")));
                    return Ok(OccupationView());

                // intelligence and weather at a point
                case "seaPoint":
                {
                    if (!SeaLanes.Ready) return Ok(new D { ["water"] = false });
                    double x = Num(a, "x"), y = Num(a, "y");
                    int c = SeaLanes.Grid.CellAt(x, y);
                    bool water = SeaLanes.Grid.Water[c] != 0;
                    return Ok(new D { ["water"] = water, ["cell"] = water ? c : SeaLanes.Grid.NearestWater(x, y, 2), ["weather"] = Weather.Names[(int)Weather.AtSea(g, (float)x, (float)y)] });
                }

                // stress tests
                case "bench": return Ok(Bench(a));
            }
            return null;
        }

        /// <summary>The shape of a plan from a call: front (or the whole border with `enemy`, or shores with `landing`), objectives, fallback line.</summary>
        static BattlePlans.Shape PlanShape(Dictionary<string, object> a, bool edit = false)
        {
            var objectives = Arg(a, "objectives") != null ? Ints(a, "objectives") : Arg(a, "objective") != null ? (I(a, "objective") > 0 ? new List<int> { I(a, "objective") } : new List<int>()) : edit ? null : new List<int>();
            return new BattlePlans.Shape
            {
                Front = Ints(a, "front"), Enemy = S(a, "enemy"), Landing = B(a, "landing"), Objectives = objectives,
                Fallback = Arg(a, "fallback") != null ? Ints(a, "fallback") : edit ? null : new List<int>(),
            };
        }

        /// <summary>
        /// A battle plan for the interface: its shape (front, objectives and their axes, fallback line, landing port),
        /// readiness and the planning bonus with what makes it, the dangers and the supply forecast along the axis, the
        /// engine's estimate for the spearhead, and each division's task, reason and the outcome of its last battle.
        /// </summary>
        static object PlanRow(BattlePlan p)
        {
            var g = _g;
            var (cap, speed, fullDef, parts) = BattlePlans.Planning(g, p);
            return new D
            {
                ["id"] = p.Id, ["name"] = p.Name, ["status"] = p.Status.ToString(), ["front"] = p.Front.Cast<object>().ToList(), ["objective"] = p.Objective,
                ["next"] = p.Next.Cast<object>().ToList(), ["axis"] = p.Axis.Cast<object>().ToList(), ["legs"] = L(BattlePlans.Legs(g, p), l => l.Cast<object>().ToList()),
                ["enemy"] = p.Enemy, ["landing"] = p.Landing, ["port"] = p.Port, ["fallback"] = p.Fallback.Cast<object>().ToList(),
                ["readiness"] = R(p.Readiness, 3), ["bonus"] = R(cap * p.Readiness, 3), ["cap"] = R(cap, 3), ["speed"] = R(speed, 2), ["fullDefence"] = fullDef, ["planning"] = parts.Cast<object>().ToList(),
                ["warnings"] = p.Warnings.Cast<object>().ToList(), ["danger"] = p.Danger.Cast<object>().ToList(), ["forecast"] = L(p.Forecast, x => (object)R(x, 2)),
                ["odds"] = R(p.Odds, 2), ["oddsAt"] = p.OddsAt,
                ["taken"] = p.Taken.Count, ["note"] = p.Note, ["created"] = p.Created, ["started"] = p.Started,
                ["units"] = L(p.Units, pu => new D
                {
                    ["id"] = pu.Unit, ["target"] = pu.Target, ["stage"] = pu.Stage, ["task"] = pu.Task.ToString(), ["reason"] = pu.Reason,
                    ["manual"] = pu.Manual, ["risky"] = pu.Risky, ["odds"] = R(pu.Odds, 2), ["fails"] = pu.Fails, ["last"] = pu.Last, ["lastDay"] = pu.LastDay,
                }),
            };
        }

        static List<Unit> MyUnits(Dictionary<string, object> a) =>
            Ints(a, "units").Where(_g.Units.ContainsKey).Select(i => _g.Units[i]).Where(u => u.Owner == _g.Player).ToList();

        // ---- formations ------------------------------------------------------------------------------------------------

        static object UnitCard(Unit u)
        {
            var d = UnitData.Land[u.Type];
            return new D
            {
                ["id"] = u.Id, ["name"] = u.Name, ["type"] = d.Id, ["str"] = R(u.Str, 0), ["org"] = R(u.Org, 0), ["sup"] = R(u.Supply, 2), ["exp"] = R(u.Exp, 2),
                ["ent"] = u.Entrench, ["stance"] = u.Stance.ToString(), ["prov"] = u.Prov, ["men"] = R(d.Men * u.Str / 100, 0), ["battle"] = u.Battle, ["city"] = u.InCity,
                ["moving"] = u.Path.Count > 0 || u.Transit != null,
                ["brigades"] = u.Brigades.Select((b, i) => (object)new D
                {
                    ["arm"] = b, ["name"] = BrigadeName(u, b, i), ["str"] = R(Formations.SubStrength(u, i), 0), ["battalions"] = Formations.Battalions(u.Id, i),
                    ["companies"] = Enumerable.Range(0, Formations.Battalions(u.Id, i)).Select(k => (object)Formations.Companies(u.Id, i, k)).ToList(),
                    ["batStr"] = Enumerable.Range(0, Formations.Battalions(u.Id, i)).Select(k => (object)R(Formations.SubStrength(u, i, k), 0)).ToList(),
                }).ToList(),
            };
        }

        static string BrigadeName(Unit u, string arm, int i)
        {
            int serial = (u.Id * 7 + i * 3) % 90 + 1;
            string kind = arm switch
            {
                "inf" => "Infantry Regiment", "art" => "Field Artillery Regiment", "hart" => "Horse Artillery Battalion", "cav" => "Cavalry Regiment",
                "tank" => "Tank Regiment", _ => "Motorised Infantry Regiment",
            };
            int o = serial % 100;
            string suf = o >= 11 && o <= 13 ? "th" : (serial % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
            return $"{serial}{suf} {kind}";
        }

        static object FormationDetail(int id)
        {
            var g = _g;
            var f = Formations.Get(g, id);
            if (f == null) return null;
            bool own = f.Owner == g.Player;
            var parent = Formations.Get(g, f.Parent);
            return new D
            {
                ["id"] = f.Id, ["name"] = f.Name, ["owner"] = f.Owner, ["level"] = (int)f.Level, ["levelName"] = Formations.LevelNames[(int)f.Level],
                ["parent"] = parent == null ? null : new D { ["id"] = parent.Id, ["name"] = parent.Name, ["level"] = (int)parent.Level },
                ["staff"] = own ? f.Commanders.Select(LeaderMini).ToList() : f.Commanders.Take(1).Select(LeaderMini).ToList(),
                ["children"] = f.Level == FormationLevel.Corps ? null : L(Formations.Children(g, f.Id), c => FormationRow(c, own)),
                ["divisions"] = f.Level == FormationLevel.Corps ? L(g.Units.Values.Where(u => u.Formation == f.Id && (own || Intel.CanSee(g, g.Player, u))), UnitCard) : null,
                ["free"] = own ? L(g.Nations[f.Owner].Generals.Where(x => !f.Commanders.Contains(x)), x => new D { ["leader"] = LeaderMini(x), ["on"] = Formations.StaffOf(g, x)?.Name }) : null,
                ["parents"] = own && f.Level < FormationLevel.ArmyGroup ? L(g.Formations.Values.Where(p => p.Owner == f.Owner && (int)p.Level == (int)f.Level + 1), p => new D { ["id"] = p.Id, ["name"] = p.Name }) : null,
                ["bonus"] = own ? R(Formations.Divisions(g, f.Id).Select(u => Formations.CommandBonus(g, u, true)).DefaultIfEmpty(0).Max() * 100, 0) : 0,
            };
        }

        // ---- armies at sea --------------------------------------------------------------------------------------------------

        /// <summary>A voyage for troops on land (embarking where they stand, or marching to a harbour first) or a new course at sea.</summary>
        static object SeaMove(Dictionary<string, object> a)
        {
            var g = _g;
            var units = MyUnits(a);
            if (units.Count == 0) return new D { ["msg"] = "No divisions selected", ["view"] = Lite(false) };
            int prov = I(a, "prov");
            int cell = -1;
            if (prov <= 0)
            {
                double x = Num(a, "x"), y = Num(a, "y");
                cell = SeaLanes.Grid.NearestWater(x, y, 3);
                if (cell < 0) return new D { ["msg"] = "That is not open sea", ["view"] = Lite(false) };
            }
            string msg;
            var atSea = units.Where(u => u.Transit != null).ToList();
            if (atSea.Count > 0)
            {
                msg = Naval.Redirect(g, atSea, prov, cell) ?? (prov > 0 ? $"The convoy changes course for {g.Provinces[prov].Name}." : "The convoy changes course.");
                return new D { ["msg"] = msg, ["view"] = Lite(false) };
            }
            msg = null;
            foreach (var grp in units.GroupBy(u => u.Prov).ToList())
            {
                var list = grp.ToList();
                var here = g.Provinces[grp.Key];
                if (here.SeaCell >= 0)
                {
                    var err = Naval.Sail(g, list, prov, cell);
                    if (err == null) Orders.Issue(g, list, OrderType.Embark, prov > 0 ? new[] { new Waypoint { Prov = prov } } : null);
                    msg = err ?? $"The troops embark at {here.Name}{(here.Port > 0 ? "" : " over the open beach (slow)")}.";
                    continue;
                }
                // march to the nearest friendly harbour first
                var port = NearestPort(g, list, grp.Key);
                if (port <= 0) { msg = "No friendly harbour within reach to embark"; continue; }
                var err2 = Naval.CanSail(g, g.Player, port, prov, cell, list.Count, out _, out _);
                if (err2 != null) { msg = err2; continue; }
                var res = Military.MoveUnits(g, list, port);
                if (!res.Moved) { msg = res.Reason ?? "No route to a harbour"; continue; }
                foreach (var u in list) u.After = new SeaOrder { Port = port, DestProv = prov, DestCell = cell };
                msg = $"Marching to {g.Provinces[port].Name} ({Math.Ceiling(res.Days)} days) to embark.";
            }
            Cache.TouchUnits(g);
            return new D { ["msg"] = msg, ["view"] = Lite(false) };
        }

        /// <summary>
        /// Several formations sent to one place: as a group (each to its own spot around the point), spread out (each to
        /// its own province, the clicked one and its neighbours) or concentrated (all to the same spot). They stay
        /// separate formations whatever the mode.
        /// </summary>
        static object MoveGroup(Dictionary<string, object> a)
        {
            var g = _g;
            var units = MyUnits(a);
            int target = I(a, "target");
            string mode = S(a, "mode") ?? "group";
            float x = Arg(a, "x") != null ? (float)Num(a, "x") : -1, y = Arg(a, "y") != null ? (float)Num(a, "y") : -1;
            if (units.Count == 0 || target <= 0) return new D { ["msg"] = "No divisions of ours selected", ["error"] = true, ["view"] = Lite(false) };
            var forces = units.GroupBy(u => u.Formation > 0 ? u.Formation : -u.Id).Select(f => f.Select(u => u.Id).ToList()).ToList();
            if (mode == "concentrate" || forces.Count == 1) return Move(units.Select(u => u.Id).ToList(), target, 0, 0, false, x, y);
            var dest = g.Provinces[target];
            var places = new List<(int prov, float x, float y)>();
            if (mode == "spread")
            {
                places.Add((target, x, y));
                char kind = Q.CanEnter(g, g.Player, dest);
                foreach (int nb in dest.Neighbors.OrderBy(nb => (g.Provinces[nb].X - (x >= 0 ? x : dest.X)) * (g.Provinces[nb].X - (x >= 0 ? x : dest.X)) + (g.Provinces[nb].Y - (y >= 0 ? y : dest.Y)) * (g.Provinces[nb].Y - (y >= 0 ? y : dest.Y))))
                {
                    var q = g.Provinces[nb];
                    char k = Q.CanEnter(g, g.Player, q);
                    if (k == '\0' || (kind == 'm' && k != 'm')) continue;
                    places.Add((nb, -1, -1));
                }
            }
            else
            {
                // around the point: a ring of spots a few kilometres apart, so the formations do not stand on each other
                float cx = x >= 0 ? x : dest.X, cy = y >= 0 ? y : dest.Y;
                for (int i = 0; i < forces.Count; i++)
                {
                    double ang = i * 2.39996, r = i == 0 ? 0 : 1.6 + 0.6 * Math.Sqrt(i);
                    places.Add((target, (float)(cx + Math.Cos(ang) * r), (float)(cy + Math.Sin(ang) * r)));
                }
            }
            string msg = null;
            bool failed = false;
            for (int i = 0; i < forces.Count; i++)
            {
                var p = places[i % places.Count];
                var r = (D)Move(forces[i], p.prov, 0, 0, false, p.x, p.y);
                if (r.TryGetValue("error", out var e) && e is bool eb && eb) { failed = true; msg = (string)r["msg"]; }
                else if (!failed) msg = (string)r["msg"];
            }
            if (!failed) msg = mode == "spread" ? $"{forces.Count} formations deploy across {Math.Min(forces.Count, places.Count)} provinces around {dest.Name}." : $"{forces.Count} formations move to {dest.Name} together.";
            return new D { ["msg"] = msg, ["error"] = failed, ["view"] = Lite(false) };
        }

        /// <summary>
        /// What a right-click would do with the selected troops at a place, before it is done: the kind of order, the
        /// route, the days, and anything to know (access, supply there, the terrain, enemy zones of control on the way) —
        /// or why it cannot be done.
        /// </summary>
        static object RoutePreview(Dictionary<string, object> a)
        {
            var g = _g;
            string me = g.Player;
            var units = MyUnits(a);
            int target = I(a, "target");
            bool city = B(a, "city");
            if (units.Count == 0 || target <= 0 || target >= g.Provinces.Length) return new D { ["kind"] = "none" };
            var dest = g.Provinces[target];
            char ce = Q.CanEnter(g, me, dest);
            var o = new D { ["prov"] = target, ["terrain"] = ProvinceData.TerrainNames.TryGetValue(dest.Terrain, out var tn) ? tn : "", ["supply"] = R(Supply.At(g, me, target), 2) };
            string Invalid(string why) { o["kind"] = "invalid"; o["reason"] = why; return null; }
            var why0 = units.Select(Orders.CanOrder).FirstOrDefault(x => x != null);
            if (why0 != null) { Invalid($"Cannot move: {why0.ToLower()}"); return o; }
            var atSea = units.Where(u => u.Transit != null).ToList();
            if (atSea.Count > 0)
            {
                if (dest.SeaCell < 0) { Invalid("Ships can only land troops on a coast"); return o; }
                if (ce == '\0') { Invalid($"Cannot land: we have no access to {dest.Name}"); return o; }
                o["kind"] = ce == 'a' ? "amphibious" : "disembark";
                o["defended"] = Q.HostileUnitsIn(g, me, target).Count > 0;
                return o;
            }
            var grp = units.Where(u => u.Prov == units[0].Prov).ToList();
            if (city)
            {
                if (ce == 'a') o["kind"] = "attackCity";
                else if (ce == 'm')
                {
                    var err = Military.CanGarrison(g, grp, target);
                    if (err != null) { Invalid(err); return o; }
                    o["kind"] = "enter";
                }
                else { Invalid($"Cannot enter: {dest.Name} belongs to another nation (military access required)"); return o; }
            }
            else if (ce == '\0') { Invalid($"Military access required to enter {dest.Name}"); return o; }
            else o["kind"] = ce == 'a' && Q.HostileUnitsIn(g, me, target).Count > 0 ? "attack" : "move";
            if (grp[0].Prov == target) { o["path"] = new List<object>(); o["days"] = 0; return o; }
            var path = Roads.FindPath(g, grp, grp[0].Prov, target, out double days, through: true, assault: ce == 'a');
            if (path == null)
            {
                // overseas?
                if (dest.SeaCell >= 0 && ce != '\0')
                {
                    var here = g.Provinces[grp[0].Prov];
                    int port = here.SeaCell >= 0 ? here.Id : NearestPort(g, grp, grp[0].Prov);
                    if (port > 0)
                    {
                        var err = Naval.CanSail(g, me, port, target, -1, grp.Count, out _, out double sea);
                        if (err == null)
                        {
                            o["kind"] = ce == 'a' ? "amphibious" : "embark";
                            o["port"] = port;
                            o["days"] = R(sea, 1);
                            return o;
                        }
                        Invalid("Cannot embark: " + err.ToLower());
                        return o;
                    }
                }
                Invalid(Roads.InZoc(g, me, grp[0].Prov) ? $"No way to {dest.Name}: enemy troops bar every route" : $"No route to {dest.Name} by road or rail");
                return o;
            }
            double prep = grp.Max(u => Math.Max(u.Prep, Military.Moving(u.Stance) ? 0 : Military.PrepDays(u.Stance)));
            o["path"] = path.Cast<object>().ToList();
            o["days"] = R(days + prep, 1);
            var zoc = Roads.Zoc(g, me);
            o["zoc"] = path.Any(zoc.Contains);
            o["hostile"] = path.Take(path.Count - 1).Count(p => Q.CanEnter(g, me, g.Provinces[p]) == 'a');
            o["battles"] = path.Count(p => Q.HostileUnitsIn(g, me, p).Count > 0);
            var e0 = Roads.Edge(g, grp[0].Prov, path[0]);
            o["mode"] = e0 == null ? "" : Roads.Mode(g, me, e0, grp[0].Prov, path[0]).ToString();
            o["access"] = dest.Controller == me ? "own" : Q.Friendly(g, me, dest.Controller) ? "friendly" : ce == 'a' ? "enemy" : "none";
            return o;
        }

        static int NearestPort(GameState g, List<Unit> units, int from)
        {
            int best = 0;
            double bestDays = double.MaxValue;
            foreach (var p in g.Provinces)
            {
                if (p == null || p.Id == 0 || p.SeaCell < 0 || p.Port <= 0 || !Q.Friendly(g, g.Player, p.Controller)) continue;
                if (Q.WrapDist(p, g.Provinces[from]) > 900) continue;
                var path = Roads.FindPath(g, units, from, p.Id, out double days);
                if (path == null) continue;
                if (days < bestDays) { bestDays = days; best = p.Id; }
            }
            return best;
        }

        /// <summary>The course, days and risks of a voyage before it is ordered.</summary>
        static object SeaQuote(Dictionary<string, object> a)
        {
            var g = _g;
            var units = MyUnits(a);
            if (units.Count == 0) return new D { ["error"] = "No divisions" };
            int prov = I(a, "prov");
            int cell = prov > 0 ? -1 : SeaLanes.Grid.NearestWater(Num(a, "x"), Num(a, "y"), 3);
            int from = units[0].Prov;
            float[] route;
            double days;
            string err;
            if (units[0].Transit != null)
            {
                var (x, y) = Naval.Position(units[0].Transit);
                int cur = SeaLanes.Grid.NearestWater(x, y, 12, true);
                int to = prov > 0 ? g.Provinces[prov].SeaCell : cell;
                var c = SeaLanes.Course(g, g.Player, cur, to);
                route = c;
                err = c == null ? "No sea route there" : null;
                days = c == null ? 0 : SeaLanes.Length(c) / Naval.ConvoyKmPerDay;
            }
            else
            {
                int port = g.Provinces[from].SeaCell >= 0 ? from : NearestPort(g, units, from);
                if (port <= 0) return new D { ["error"] = "No friendly harbour within reach to embark" };
                err = Naval.CanSail(g, g.Player, port, prov, cell, units.Count, out route, out days);
                if (port != from && err == null) { Roads.FindPath(g, units, from, port, out double md); days += md; }
            }
            // danger on the way: enemy warships whose areas the course passes through
            var enemies = Q.EnemiesOf(g, g.Player);
            var threats = new List<object>();
            if (route != null)
                foreach (var f in g.Fleets.Values.Where(f => enemies.Contains(f.Owner) && Intel.CanSeeFleet(g, g.Player, f)))
                    for (int i = 0; i + 1 < route.Length; i += 2)
                        if (SeaLanes.Dist(SeaLanes.Wrap(route[i]), route[i + 1], f.X, f.Y) < Math.Max(250, f.Radius)) { threats.Add(new D { ["fleet"] = f.Name, ["owner"] = f.Owner, ["power"] = R(Naval.Power(g, f), 0) }); break; }
            return new D
            {
                ["error"] = err, ["days"] = R(days, 1), ["route"] = route?.Select(v => (object)Math.Round(v, 1)).ToList(), ["free"] = Naval.FreeTransports(g, g.Player),
                ["threats"] = threats, ["hostile"] = prov > 0 && Q.CanEnter(g, g.Player, g.Provinces[prov]) == 'a', ["defended"] = prov > 0 && Q.HostileUnitsIn(g, g.Player, prov).Count > 0,
                ["port"] = prov > 0 ? g.Provinces[prov].Port : 0,
            };
        }

        // ---- negotiation ---------------------------------------------------------------------------------------------------

        static Proposal DraftFrom(Dictionary<string, object> a)
        {
            var g = _g;
            string me = g.Player, partner = S(a, "partner");
            var p = new Proposal { From = me, To = partner, Type = Enum.TryParse<ProposalType>(S(a, "type") ?? "Treaty", out var t) ? t : ProposalType.Treaty };
            if (Arg(a, "items") is List<object> items)
                foreach (var io in items)
                {
                    var d = (Dictionary<string, object>)io;
                    var it = new DealItem
                    {
                        Kind = (DealKind)Enum.Parse(typeof(DealKind), (string)d["kind"]),
                        Giver = S(d, "giver") == "me" ? me : S(d, "giver") == "them" ? partner : S(d, "giver"),
                        Receiver = S(d, "receiver") == "me" ? me : S(d, "receiver") == "them" ? partner : S(d, "receiver"),
                        Prov = I(d, "prov"), Tag = S(d, "tag"), Value = Num(d, "value"), Months = I(d, "months"), Provs = Ints(d, "provs"),
                    };
                    if (it.Giver == null) it.Giver = me;
                    if (it.Receiver == null) it.Receiver = it.Giver == me ? partner : me;
                    p.Items.Add(it);
                }
            return p;
        }

        static object ItemRow(DealItem it) => new D
        {
            ["kind"] = it.Kind.ToString(), ["giver"] = it.Giver, ["receiver"] = it.Receiver, ["prov"] = it.Prov, ["tag"] = it.Tag, ["value"] = it.Value, ["months"] = it.Months,
            ["provs"] = it.Provs.Cast<object>().ToList(), ["text"] = Negotiation.Line(_g, it), ["mutual"] = Negotiation.Mutual(it.Kind),
        };

        static object ProposalRow(Proposal p) => new D
        {
            ["id"] = p.Id, ["from"] = p.From, ["to"] = p.To, ["type"] = p.Type.ToString(), ["war"] = p.WarId, ["status"] = p.Status.ToString(),
            ["items"] = L(p.Items, ItemRow), ["created"] = p.Created, ["expires"] = p.Expires, ["counterOf"] = p.CounterOf, ["note"] = p.Note,
            ["title"] = Negotiation.Title(_g, p),
            ["assessment"] = p.To == _g.Player ? AssessRow(Negotiation.Evaluate(_g, p, p.To), true) : null,
        };

        /// <summary>
        /// A government's assessment as the player may see it: factors resting on its private knowledge are hidden unless
        /// our agents have reported on its intentions (political intelligence, or a well-placed network).
        /// </summary>
        static object AssessRow(Assessment a, bool ours, string of = null)
        {
            var g = _g;
            bool reveal = ours || of == null || g.Nations[g.Player].GetFlag("polintel:" + of) > g.Day || Intel.Network(g, g.Player, of) >= Intel.ExactThreshold;
            double known = a.Factors.Where(f => reveal || !f.Private).Sum(f => f.Value);
            int hidden = a.Factors.Count(f => !reveal && f.Private);
            string verdict = reveal || hidden == 0 ? (a.Score >= 15 ? "Will accept" : a.Score >= 0 ? "Likely to accept" : a.Score > -15 ? "Undecided — leaning no" : "Will refuse")
                : known >= 25 ? "Likely to accept" : known >= 0 ? "Uncertain" : known > -25 ? "Doubtful" : "Unlikely";
            return new D
            {
                ["score"] = reveal ? R(a.Score, 0) : (object)null, ["known"] = R(known, 0), ["hidden"] = hidden, ["verdict"] = verdict, ["accept"] = reveal ? a.Accept : (bool?)null,
                ["factors"] = L(a.Factors, f => new D { ["label"] = f.Label, ["value"] = reveal || !f.Private ? R(f.Value, 0) : (object)null, ["private"] = f.Private }),
            };
        }

        static object DealEvaluate(Dictionary<string, object> a)
        {
            var g = _g;
            var p = DraftFrom(a);
            string err = Negotiation.Validate(g, p);
            var itemsErr = p.Items.Select(it => (object)Negotiation.CheckItem(g, p, it)).ToList();
            var ev = Negotiation.Evaluate(g, p, p.To);
            return new D { ["error"] = err, ["itemErrors"] = itemsErr, ["assessment"] = AssessRow(ev, false, p.To), ["lines"] = L(p.Items, it => Negotiation.Line(g, it)) };
        }

        /// <summary>What can be put on the table with a partner: every clause, who could give it, and why not.</summary>
        static object DealOptions(string partner)
        {
            var g = _g;
            string me = g.Player;
            if (partner == null || !g.Nations.ContainsKey(partner)) return null;
            var war = Negotiation.WarBetween(g, me, partner);
            var probe = new Proposal { From = me, To = partner, Type = war != null ? ProposalType.Peace : ProposalType.Treaty };
            object Opt(DealKind k, string giver, string receiver, int prov = 0, string tag = null, double value = 0, int months = 0, List<int> provs = null)
            {
                var it = new DealItem { Kind = k, Giver = giver, Receiver = receiver, Prov = prov, Tag = tag, Value = value, Months = months, Provs = provs ?? new List<int>() };
                return new D
                {
                    ["kind"] = k.ToString(), ["giver"] = giver == me ? "me" : "them", ["prov"] = prov, ["tag"] = tag, ["value"] = value, ["months"] = months, ["provs"] = it.Provs.Cast<object>().ToList(),
                    ["err"] = Negotiation.CheckItem(g, probe, it), ["text"] = Negotiation.Line(g, it), ["mutual"] = Negotiation.Mutual(k),
                };
            }
            var o = new List<object>();
            string them = partner;
            // relations and treaties
            o.Add(Opt(DealKind.Goodwill, me, them));
            o.Add(Opt(DealKind.NonAggression, me, them));
            o.Add(Opt(DealKind.Alliance, me, them));
            foreach (var (gv, rv) in new[] { (me, them), (them, me) })
            {
                o.Add(Opt(DealKind.MilitaryAccess, gv, rv));
                o.Add(Opt(DealKind.IntelSharing, gv, rv));
                o.Add(Opt(DealKind.Guarantee, gv, rv));
                o.Add(Opt(DealKind.Payment, gv, rv, value: Math.Round(Math.Max(1e6, g.Nations[gv].Last.Revenue * 0.5) / 1e5) * 1e5));
                o.Add(Opt(DealKind.Tribute, gv, rv, value: 0.05, months: 60));
                o.Add(Opt(DealKind.Sphere, gv, rv));
            }
            foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Infamy >= 35 && n.Tag != me && n.Tag != them)) o.Add(Opt(DealKind.JoinCoalition, them, me, tag: n.Tag));
            // war and peace
            if (war != null)
            {
                o.Add(Opt(DealKind.Ceasefire, me, them, value: 30));
                o.Add(Opt(DealKind.Armistice, me, them));
                o.Add(Opt(DealKind.WhitePeace, me, them));
                foreach (var (gv, rv) in new[] { (them, me), (me, them) })
                {
                    o.Add(Opt(DealKind.Surrender, gv, rv));
                    foreach (var p in Q.Owned(g, gv).OrderByDescending(p => (Q.Friendly(g, rv, p.Controller) ? 100 : 0) + p.Vp).Take(40)) o.Add(Opt(DealKind.CedeProvince, gv, rv, prov: p.Id));
                    foreach (var grp in Q.Owned(g, gv).Where(p => p.Cores.Any(c => c != gv && g.Nations.TryGetValue(c, out var cn) && cn.Alive)).GroupBy(p => p.Cores.First(c => c != gv && g.Nations.TryGetValue(c, out var cn) && cn.Alive)))
                        o.Add(Opt(DealKind.Restore, gv, rv, tag: grp.Key, provs: grp.Select(p => p.Id).ToList()));
                    foreach (var t in Q.Owned(g, gv).SelectMany(p => p.Cores).Where(c => c != gv && g.Nations.TryGetValue(c, out var cn) && !cn.Alive).Distinct()) o.Add(Opt(DealKind.Release, gv, rv, tag: t));
                    o.Add(Opt(DealKind.Reparations, gv, rv, value: 0.1, months: 60));
                    var border = Q.Owned(g, gv).Where(p => p.Neighbors.Any(x => g.Provinces[x].Owner == rv)).Select(p => p.Id).Take(8).ToList();
                    if (border.Count > 0) o.Add(Opt(DealKind.Demilitarize, gv, rv, provs: border, months: 180));
                    var occ = Q.Owned(g, gv).Where(p => p.Controller == rv).Select(p => p.Id).Take(12).ToList();
                    if (occ.Count > 0) o.Add(Opt(DealKind.Occupation, gv, rv, provs: occ, months: 60));
                    foreach (Gov gov in Enum.GetValues(typeof(Gov))) if (gov != g.Nations[gv].Gov) o.Add(Opt(DealKind.GovernmentChange, gv, rv, value: (int)gov));
                    foreach (var k in new[] { SubjectKind.Puppet, SubjectKind.Client, SubjectKind.Protectorate, SubjectKind.Autonomous }) o.Add(Opt(DealKind.Subject, gv, rv, value: (int)k));
                    o.Add(Opt(DealKind.Annex, gv, rv));
                }
            }
            else
            {
                foreach (var k in new[] { SubjectKind.Protectorate, SubjectKind.Autonomous }) o.Add(Opt(DealKind.Subject, them, me, value: (int)k));
                if (g.Nations[them].Overlord == me) o.Add(Opt(DealKind.Annex, them, me));
            }
            return new D
            {
                ["partner"] = them, ["war"] = war == null ? null : new D { ["id"] = war.Id, ["name"] = war.Name, ["score"] = R(Diplomacy.WarScore(g, war) * (Q.SideOf(war, me) == 'A' ? 1 : -1), 0), ["ceasefire"] = war.CeasefireUntil > g.Day ? war.CeasefireUntil - g.Day : 0, ["armistice"] = war.Armistice },
                ["options"] = o, ["relation"] = Relations.Get(g, me, them), ["pp"] = R(g.Nations[me].Pp, 0),
                ["treaties"] = Treaties(them),
                ["open"] = L(g.Proposals.Where(p => p.Status == ProposalStatus.Pending && ((p.From == me && p.To == them) || (p.From == them && p.To == me))), ProposalRow),
            };
        }

        static List<object> Treaties(string partner)
        {
            var g = _g;
            string me = g.Player;
            return L(g.Treaties.Where(t => partner == null ? t.Parties.Contains(me) : t.Parties.Contains(me) && t.Parties.Contains(partner) || partner != null && me == null).OrderByDescending(t => t.Day).Take(40), t => new D
            {
                ["id"] = t.Id, ["name"] = t.Name, ["date"] = Date(t.Date), ["type"] = t.Type.ToString(), ["parties"] = t.Parties.Cast<object>().ToList(), ["broken"] = t.Broken,
                ["items"] = L(t.Items, it => Negotiation.Line(g, it)),
            });
        }

        static object DiplomacyOverview()
        {
            var g = _g;
            string me = g.Player;
            return L(Q.Alive(g).Where(n => n.Tag != me).OrderByDescending(n => n.Major).ThenByDescending(n => n.Last.Gdp), n => new D
            {
                ["tag"] = n.Tag, ["rel"] = Relations.Get(g, me, n.Tag), ["atWar"] = Q.AtWar(g, me, n.Tag), ["allied"] = Q.SameFaction(g, me, n.Tag),
                ["nap"] = g.Nations[me].Naps.Any(x => x.Tag == n.Tag && x.Until > g.Now), ["access"] = g.Nations[me].Access.Contains(n.Tag),
                ["overlord"] = n.Overlord, ["subject"] = n.Subject.ToString(), ["sphere"] = n.Sphere, ["infamy"] = R(n.Infamy, 0),
                ["truce"] = Negotiation.Truce(g, me, n.Tag), ["pending"] = g.Proposals.Count(p => p.Status == ProposalStatus.Pending && p.From == n.Tag && p.To == me),
                ["gdp"] = R(n.Last.Gdp, 0), ["major"] = n.Major,
            });
        }

        // ---- espionage -----------------------------------------------------------------------------------------------------

        static object SpyRow(Spy s)
        {
            var g = _g;
            bool own = s.Owner == g.Player;
            return new D
            {
                ["id"] = s.Id, ["name"] = s.Name, ["codename"] = s.Codename, ["skill"] = s.Skill, ["loyalty"] = R(s.Loyalty, 0), ["exp"] = s.Exp, ["specialty"] = s.Specialty,
                ["traits"] = s.Traits.Cast<object>().ToList(), ["cover"] = s.CoverStory, ["coverQ"] = R(s.Cover, 0), ["cost"] = R(s.Cost, 0), ["status"] = s.Status.ToString(),
                ["target"] = s.Target, ["position"] = s.Position, ["level"] = s.Level, ["network"] = s.Network, ["mission"] = s.Mission.ToString(),
                ["days"] = R(s.Days, 0), ["total"] = R(s.TotalDays, 0), ["prov"] = s.Prov, ["arg"] = s.Arg,
                ["risk"] = own ? R(Espionage.DailyRisk(g, s) * 100, 2) : 0,
                ["missionRisks"] = own && s.Target != null && s.Status == SpyStatus.Active
                    ? Espionage.Missions.Keys.Where(m => m != SpyMission.None && m != SpyMission.CounterIntel).ToDictionary(m => m.ToString(), m => (object)R(Espionage.MissionRisk(g, s, m) * 100, 0)) : null,
            };
        }

        static object SpiesView()
        {
            var g = _g;
            var n = g.Nations[g.Player];
            if (n.SpyPool.Count == 0) Espionage.RefreshPool(g, n);
            return new D
            {
                ["agents"] = L(Espionage.AgentsOf(g, n.Tag).OrderBy(s => s.Id), SpyRow),
                ["lost"] = L(g.Spies.Values.Where(s => s.Owner == n.Tag && (s.Status == SpyStatus.Captured || s.Status == SpyStatus.Dead)).OrderByDescending(s => s.Id).Take(10), SpyRow),
                ["pool"] = L(n.SpyPool, s => new D
                {
                    ["name"] = s.Name, ["codename"] = s.Codename, ["skill"] = s.Skill, ["loyalty"] = R(s.Loyalty, 0), ["specialty"] = s.Specialty, ["traits"] = s.Traits.Cast<object>().ToList(),
                    ["cover"] = s.CoverStory, ["coverQ"] = R(s.Cover, 0), ["cost"] = R(s.Cost, 0), ["days"] = R(s.TotalDays, 0),
                }),
                ["max"] = Espionage.MaxAgents(g, n), ["counterIntel"] = n.CounterIntel, ["security"] = R(Espionage.Security(g, n.Tag), 2),
                ["networks"] = n.Intel.Where(kv => kv.Value >= 1).ToDictionary(kv => kv.Key, kv => (object)R(kv.Value, 0)),
                ["targets"] = L(Q.Alive(g).Where(o => o.Tag != n.Tag).OrderByDescending(o => o.Major).ThenByDescending(o => o.Last.Gdp).Take(60), o => new D
                {
                    ["tag"] = o.Tag, ["security"] = R(Espionage.Security(g, o.Tag), 2), ["net"] = R(Intel.Network(g, n.Tag, o.Tag), 0), ["enemy"] = Q.AtWar(g, n.Tag, o.Tag),
                }),
                ["upkeep"] = R(Espionage.Upkeep(g, n), 0), ["treasury"] = R(n.Treasury, 0),
            };
        }

        // ---- councils ------------------------------------------------------------------------------------------------------

        static object CouncilView(List<string> enact, List<string> repeal)
        {
            var g = _g;
            var n = g.Nations[g.Player];
            if (n.Council.Count == 0) Council.Init(g, n);
            var bodies = CouncilData.Bodies(g, n);
            object Pred(string id, bool rep)
            {
                var vs = Council.Predict(g, n, id, rep);
                bool ok = Council.Passes(g, n, vs, out var why);
                return new D { ["pass"] = ok, ["why"] = why, ["votes"] = L(vs, v => new D { ["body"] = v.Body, ["rule"] = v.Rule.ToString(), ["yes"] = R(v.Yes * 100, 0), ["pass"] = v.Pass, ["why"] = v.Why.Cast<object>().ToList() }) };
            }
            return new D
            {
                ["bodies"] = L(bodies.Select((b, i) => (b, i)), x => new D
                {
                    ["name"] = x.b.Name, ["short"] = x.b.Short, ["rule"] = x.b.Rule.ToString(), ["seats"] = x.b.Seats, ["desc"] = x.b.Desc, ["proposes"] = x.b.Proposes,
                    ["members"] = L(n.Council.Where(c => c.Body == x.i), c => new D
                    {
                        ["id"] = c.Id, ["name"] = c.Name, ["office"] = c.Office, ["ideology"] = (int)c.Ideology, ["influence"] = R(c.Influence, 0), ["loyalty"] = R(c.Loyalty, 0),
                        ["traits"] = c.Traits.Cast<object>().ToList(), ["favours"] = c.Favours.Cast<object>().ToList(), ["opposes"] = c.Opposes.Cast<object>().ToList(),
                        ["friends"] = c.Friends.Cast<object>().ToList(), ["rivals"] = c.Rivals.Cast<object>().ToList(), ["age"] = g.Date.Y - c.Born,
                    }),
                    ["seatShares"] = x.b.Seats > 0 ? Enumerable.Range(0, 4).Select(k => (object)R(n.Pop[k], 0)).ToList() : null,
                }),
                ["enacted"] = n.Policies.Cast<object>().ToList(),
                ["available"] = L(CouncilData.Policies, p => new D
                {
                    ["id"] = p.Id, ["enacted"] = n.Policies.Contains(p.Id), ["err"] = Council.Available(g, n, p, out var why) ? null : why,
                    ["prediction"] = Pred(p.Id, n.Policies.Contains(p.Id)),
                }),
                ["session"] = g.Pending.Any(p => p.Kind == PendingKind.Council), ["nextSession"] = Date(new GameDate(1900 + n.NextSession / 12, n.NextSession % 12 + 1)),
                ["pp"] = R(n.Pp, 0), ["lobbyCost"] = Council.LobbyPp, ["maxAgenda"] = Council.MaxAgenda, ["gov"] = n.Gov.ToString(), ["ruling"] = (int)n.Ruling,
                ["agendaErr"] = Council.CheckAgenda(g, n.Tag, enact, repeal),
            };
        }

        // ---- occupation ----------------------------------------------------------------------------------------------------

        static object OccupationView()
        {
            var g = _g;
            string me = g.Player;
            var byOwner = g.Provinces.Where(p => p != null && p.Id > 0 && p.Controller == me && p.Owner != me).GroupBy(p => p.Owner);
            return L(byOwner, grp => new D
            {
                ["owner"] = grp.Key, ["policy"] = Occupation.PolicyOf(g, me, grp.Key).ToString(),
                ["provinces"] = L(grp.OrderByDescending(p => p.Resistance), p => new D
                {
                    ["id"] = p.Id, ["resistance"] = R(p.Resistance, 0), ["compliance"] = R(p.Compliance, 0), ["extract"] = R(Occupation.Extraction(g, p) * 100, 0),
                    ["garrison"] = Q.UnitsIn(g, p.Id).Count(u => u.Owner == me), ["core"] = p.Cores.Contains(me),
                }),
            });
        }

        // ---- stress tests ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Set up a repeatable stress scenario in the running game: many divisions, a great war, fleets and air wings at
        /// work, several negotiations open — for measuring the frame rate and the engine's day under load.
        /// </summary>
        static object Bench(Dictionary<string, object> a)
        {
            var g = _g;
            string sc = S(a, "scenario") ?? "war";
            int added = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (sc == "divisions" || sc == "war" || sc == "late")
            {
                int per = I(a, "per", 40);
                foreach (var t in new[] { "GER", "FRA", "RUS", "AUH", "GBR", "ITA" })
                {
                    if (!g.Nations.TryGetValue(t, out var n) || !n.Alive) continue;
                    var provs = Q.Owned(g, t).Where(p => p.Controller == t && p.Cores.Contains(t)).OrderByDescending(p => p.Vp).Take(12).ToList();
                    for (int k = 0; k < per && provs.Count > 0; k++)
                    {
                        int id = g.NextUnitId++;
                        var type = k % 5 == 4 ? UnitType.Art : UnitType.Inf;
                        var u = new Unit { Id = id, Owner = t, Type = type, Prov = provs[k % provs.Count].Id, Name = DivisionNames.Next(g, t, type), Brigades = Formations.Template(type, g.Date.Y) };
                        g.Units[id] = u;
                        added++;
                    }
                    Formations.Organise(g, t, true);
                }
                Cache.TouchUnits(g);
            }
            if (sc == "war" || sc == "late")
            {
                if (!Q.AtWar(g, "GER", "FRA")) Diplomacy.DeclareWar(g, "GER", "FRA", new WarOptions { Name = "Bench War", NoPenalty = true, Total = true });
                if (!Q.AtWar(g, "AUH", "RUS")) Diplomacy.DeclareWar(g, "AUH", "RUS", new WarOptions { Name = "Bench War East", NoPenalty = true, Total = true });
            }
            if (sc == "late")
            {
                // jump the technology forward: fleets, aircraft and radar all in play
                foreach (var n in Q.Alive(g).Where(n => n.Major))
                {
                    foreach (var t in TechData.All.Where(t => t.Year <= 1940)) if (!n.Techs.Contains(t.Id)) n.Techs.Add(t.Id);
                    var fields = Q.Owned(g, n.Tag).Where(p => p.Controller == n.Tag && p.Cores.Contains(n.Tag)).OrderByDescending(p => p.Vp).Take(6).ToList();
                    foreach (var p in fields) p.Airfield = 3;
                    for (int k = 0; k < 12; k++) Air.AddWing(g, n.Tag, k % 3 == 0 ? AirType.BMB : k % 5 == 0 ? AirType.RCN : AirType.FTR, fields[k % fields.Count].Id);
                    for (int k = 0; k < 10; k++) Naval.AddShip(g, n.Tag, k % 2 == 0 ? ShipType.CR : ShipType.BB, 0);
                }
                Cache.TouchMods(g);
            }
            if (sc == "negotiations")
            {
                foreach (var t in Q.Alive(g).Where(n => n.Tag != g.Player).Take(6).Select(n => n.Tag).ToList())
                    Negotiation.Send(g, new Proposal { From = t, To = g.Player, Items = { new DealItem { Kind = DealKind.NonAggression, Giver = t, Receiver = g.Player } } }, out _);
            }
            return new D { ["added"] = added, ["ms"] = sw.ElapsedMilliseconds, ["units"] = g.Units.Count, ["fleets"] = g.Fleets.Count, ["wings"] = g.Wings.Count, ["view"] = View() };
        }
    }
}
