using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IronFront.Core.Sim;
using IronFront.Core.Util;
using IronFront.Web;

namespace IronFront.Tools
{
    /// <summary>
    /// Battle plans, end to end, through the same calls the interface makes (checked against the engine's own state):
    /// the "planwar" fixture (a Japanese landing in Shantung, see WebFixtures.cs) → assign forces → draw the front → set
    /// the objective → prepare → execute → advance and fight → stop one division by hand → save → reload → resume →
    /// objective taken; with a cut-off, out-of-supply division and a blocked one, whose reasons must match the engine.
    /// </summary>
    public static partial class PlanTest
    {
        static int _fail, _pass;

        static void Check(string what, bool ok, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {what}{(detail != "" ? "  — " + detail : "")}");
        }

        static Dictionary<string, object> Call(string m, string args = "{}")
        {
            var o = Json.Obj(Json.Parse(WebGame.Dispatch(m, args)));
            return o;
        }

        static bool Ok(Dictionary<string, object> r) => r.TryGetValue("ok", out var v) && v is bool b && b;
        static string Err(Dictionary<string, object> r) => r.TryGetValue("error", out var e) ? e as string : null;
        static string Ids(IEnumerable<int> ids) => "[" + string.Join(",", ids) + "]";

        static GameState G => WebGame.State;
        static int P(string n) => G.Provinces.First(p => p != null && p.Name == n).Id;
        static string N(int prov) => prov > 0 ? G.Provinces[prov].Name : "-";

        /// <summary>The plan as the interface receives it.</summary>
        static Dictionary<string, object> PlanView(int id)
        {
            var v = Json.Obj(Json.Obj(Json.Parse(WebGame.Dispatch("lite", "{}")))["data"]);
            return Json.Arr(v["plans"]).Select(Json.Obj).FirstOrDefault(p => (int)Json.Num(p["id"]) == id);
        }

        static Dictionary<string, object> UnitView(Dictionary<string, object> plan, int unit) =>
            Json.Arr(plan["units"]).Select(Json.Obj).First(x => (int)Json.Num(x["id"]) == unit);

        // ---- invariants checked every day ---------------------------------------------------------------------------------

        static readonly Dictionary<int, double> _orgBefore = new Dictionary<int, double>();
        static readonly Dictionary<int, List<(int day, int target)>> _targets = new Dictionary<int, List<(int, int)>>();
        static readonly List<string> _violations = new List<string>();
        static int _attackOrders, _ordersIssued;
        static readonly HashSet<PlanTask> _tasks = new HashSet<PlanTask>();
        static readonly Dictionary<int, List<int>> _issuedDays = new Dictionary<int, List<int>>();
        static int _waits;

        /// <summary>One plan per division, checked straight after a command (before the daily repair could hide a slip).</summary>
        static void NoDuplicates(string when)
        {
            var all = G.Plans.SelectMany(x => x.Units.Select(pu => pu.Unit)).ToList();
            bool ok = all.Count == all.Distinct().Count() && G.Plans.All(x => x.Units.All(pu => G.Units[pu.Unit].Plan == x.Id))
                      && G.Units.Values.Where(u => u.Plan != 0).All(u => G.Plans.Any(x => x.Id == u.Plan && x.Units.Any(pu => pu.Unit == u.Id)));
            Check($"one plan per division, and the records agree ({when})", ok);
        }

        static readonly Dictionary<int, string> _ctlBefore = new Dictionary<int, string>();
        static readonly bool _trace = Environment.GetEnvironmentVariable("PLAN_TRACE") == "1";

        static void Snapshot()
        {
            _orgBefore.Clear();
            foreach (var u in G.Units.Values) _orgBefore[u.Id] = u.Org;
            _ctlBefore.Clear();
            for (int i = 1; i < G.Provinces.Length; i++) if (G.Provinces[i] != null) _ctlBefore[i] = G.Provinces[i].Controller;
        }

        static void Trace(BattlePlan p)
        {
            if (!_trace) return;
            foreach (var pu in p.Units)
                if (G.Units.TryGetValue(pu.Unit, out var u))
                    Console.WriteLine($"        d{G.Day} {u.Id} {N(u.Prov)} path[{string.Join(",", u.Path.Select(N))}] km {u.EdgeKm:0} hold {u.HoldKm:0} back {u.Back} prep {u.Prep:0.0} bat {u.Battle} org {u.Org:0} st {u.Stance} ord {(u.Order == null ? "-" : $"{u.Order.Id}/{u.Order.Type}/{u.Order.Status}/{N(u.Order.Dest)}/p{u.Order.Plan}/{u.Order.Reason}")} | {pu.Task}");
        }

        static void Audit(BattlePlan p, int day)
        {
            var g = G;
            var neutral = new HashSet<int> { P("Tsingtao"), P("Weihaiwei") };
            // one plan per division; the unit record agrees with the plan
            var all = g.Plans.SelectMany(x => x.Units.Select(pu => pu.Unit)).ToList();
            if (all.Count != all.Distinct().Count()) _violations.Add($"day {day}: a division is in two plans");
            foreach (var x in g.Plans) foreach (var pu in x.Units) if (g.Units.TryGetValue(pu.Unit, out var uu) && uu.Plan != x.Id) _violations.Add($"day {day}: unit {pu.Unit} record says plan {uu.Plan}, plan {x.Id} lists it");
            foreach (var pu in p.Units)
            {
                if (!g.Units.TryGetValue(pu.Unit, out var u)) continue;
                if (neutral.Contains(u.Prov) || u.Path.Any(neutral.Contains)) _violations.Add($"day {day}: {u.Name} in or marching into neutral ground");
                if (u.Transit != null) _violations.Add($"day {day}: {u.Name} of the plan has gone to sea");
                if (!_targets.TryGetValue(u.Id, out var l)) _targets[u.Id] = l = new List<(int, int)>();
                if (l.Count == 0 || l[l.Count - 1].target != pu.Target) l.Add((day, pu.Target));
                // "n of m divisions ready" must count what the plan really has
                if (pu.Task == PlanTask.Waiting)
                {
                    var mm = System.Text.RegularExpressions.Regex.Match(pu.Reason ?? "", @"\((\d+) of (\d+) divisions ready");
                    int n = p.Units.Count(x => x.Target == pu.Target && x.Task == PlanTask.Waiting);
                    int m = n + p.Units.Count(x => x.Target == pu.Target && !x.Manual && (x.Task == PlanTask.Recovering || x.Task == PlanTask.ToPosition));
                    _waits++;
                    if (!mm.Success || int.Parse(mm.Groups[1].Value) != n || int.Parse(mm.Groups[2].Value) != m) _violations.Add($"day {day}: {u.Name} says '{pu.Reason}' but {n} of {m} are ready ({string.Join(", ", p.Units.Where(x => x.Target == pu.Target).Select(x => $"{x.Unit} {x.Task}{(x.Manual ? " manual" : "")}"))})");
                }
                var o = u.Order;
                if (o == null || o.Plan != p.Id) continue;
                if (o.Issued == day)
                {
                    _ordersIssued++;
                    if (!_issuedDays.TryGetValue(u.Id, out var il)) _issuedDays[u.Id] = il = new List<int>();
                    il.Add(day);
                    if (o.Type == OrderType.Attack)
                    {
                        _attackOrders++;
                        int t = o.Dest;
                        // (judged by who held it when the order was given: it may be ours by the evening)
                        string ctl = _ctlBefore.TryGetValue(t, out var c0) ? c0 : g.Provinces[t].Controller;
                        if (!Q.AtWar(g, p.Owner, ctl)) _violations.Add($"day {day}: attack ordered into {N(t)}, held by {ctl} (not an enemy)");
                        // (plans give their orders in the evening, on the cohesion the division has then)
                        if (u.Org < BattlePlans.ReadyOrg && u.Battle == 0) _violations.Add($"day {day}: {u.Name} sent to attack with organisation {u.Org:0}%");
                    }
                }
            }
            // no stretch of the front left bare while divisions stand idle elsewhere in the line
            var free = p.Units.Where(pu => !pu.Manual && g.Units.ContainsKey(pu.Unit)).ToList();
            if (free.Count >= p.Front.Count)
                foreach (int f in p.Front)
                    if (!free.Any(pu => pu.Target == f)) _violations.Add($"day {day}: {N(f)} has no division although {free.Count} serve {p.Front.Count} provinces");
        }

        static void Days(int n, BattlePlan plan)
        {
            for (int i = 0; i < n; i++)
            {
                Snapshot();
                int day = G.Day;
                var r = Json.Obj(Json.Parse(WebGame.Dispatch("tick", "{\"days\":1}")));
                // decisions that come up are answered with the first option (as WebTest does)
                var v = Json.Obj(r["data"]);
                if (v.TryGetValue("pending", out var pend) && pend != null) foreach (var x in Json.Arr(pend).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(x["id"]) + ",\"option\":0}");
                var p = BattlePlans.Get(G, plan.Id) ?? plan;
                Audit(p, day);
                Trace(p);
                foreach (var pu in p.Units) _tasks.Add(pu.Task);
            }
        }

        static string Line(BattlePlan p) =>
            $"day {G.Day} {p.Status} readiness {p.Readiness:0.00} front [{string.Join(", ", p.Front.Select(N))}] taken {p.Taken.Count}";

        static void Show(BattlePlan p)
        {
            Console.WriteLine("    " + Line(p));
            foreach (var pu in p.Units)
                if (G.Units.TryGetValue(pu.Unit, out var u))
                    Console.WriteLine($"      {u.Name,-28} at {N(u.Prov),-10} → {N(pu.Target),-10} {pu.Task,-11} org {u.Org,3:0} sup {u.Supply:0.00} {(pu.Manual ? "MANUAL " : "")}{pu.Reason}");
        }

        public static int Run(string root)
        {
            var sw = Stopwatch.StartNew();
            using var gz = new GZipStream(File.OpenRead(Path.Combine(root, "iron-front/public/data/meta.json.gz")), CompressionMode.Decompress);
            var meta = new StreamReader(gz).ReadToEnd();
            Call("init", "{\"meta\":" + Json.Write(meta) + "}");
            Call("template");

            Console.WriteLine("— fixture: Japanese landing in Shantung (Tsingchow, Kiaochow, Chefoo held; Laichow cut off)");
            var fx = Call("fixture", "{\"name\":\"planwar\"}");
            Check("the fixture builds", Ok(fx), Err(fx) ?? "");
            var g = G;
            Check("at war with Japan", Q.AtWar(g, "CHI", "JAP"));
            var corps = g.Units.Values.Where(u => u.Owner == "CHI" && u.Prov == P("Tsinan") && Formations.Get(g, u.Formation)?.Name == "Shantung Corps").OrderBy(u => u.Id).ToList();
            var cut = g.Units.Values.First(u => u.Owner == "CHI" && u.Prov == P("Laichow"));
            Check("the Shantung Corps (7 divisions) stands at Tsinan", corps.Count == 7, $"{corps.Count}");
            Check("the Laichow division is cut off and out of supply (engine)", cut.Oos && cut.Supply < 0.3, $"supply {cut.Supply:0.00}");

            // ---- the drawing mode's candidates ------------------------------------------------------------------------
            Console.WriteLine("— the front can be drawn only along enemy-held border provinces");
            var cand = Json.Arr(Json.Obj(Call("planCandidates")["data"])["provs"]).Select(x => (int)Json.Num(x)).ToHashSet();
            Check("Tsingchow and Kiaochow are offered", cand.Contains(P("Tsingchow")) && cand.Contains(P("Kiaochow")), string.Join(", ", cand.Select(N)));
            Check("neutral Tsingtao and Weihaiwei are not", !cand.Contains(P("Tsingtao")) && !cand.Contains(P("Weihaiwei")));
            var bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingtao") + "]}");
            Check("a front through neutral Tsingtao is refused, saying why", !Ok(bad) && (Err(bad) ?? "").Contains("not at war"), Err(bad));
            bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsinan") + "]}");
            Check("a front along our own province is refused, saying why", !Ok(bad) && (Err(bad) ?? "").Contains("held by our side"), Err(bad));
            bad = Call("planCreate", "{\"units\":[],\"front\":[" + P("Tsingchow") + "]}");
            Check("a plan with no divisions is refused, saying why", !Ok(bad) && (Err(bad) ?? "").Contains("Select the divisions"), Err(bad));
            // (Port Arthur, held by Japan beyond the Gulf of Chihli, is on the border too — but not the same stretch of it)
            bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "," + P("Port Arthur") + "]}");
            Check("a front in two separate pieces (Tsingchow and Port Arthur) is refused", cand.Contains(P("Port Arthur")) && !Ok(bad) && (Err(bad) ?? "").Contains("unbroken"), Err(bad));
            bad = Call("planCreate", "{\"units\":" + Ids(corps.Select(u => u.Id)) + ",\"front\":[" + P("Tsingchow") + "," + P("Uiju") + "]}");
            Check("and so is Tsingchow with Uiju (on the Korean border)", cand.Contains(P("Uiju")) && !Ok(bad) && (Err(bad) ?? "").Contains("unbroken"), Err(bad));
            Check("no plan was made by the refused calls", g.Plans.Count == 0);

            // ---- assign forces → frontline ---------------------------------------------------------------------------
            Console.WriteLine("— assign forces and draw the front (Tsingchow–Kiaochow)");
            var ids = corps.Select(u => u.Id).Append(cut.Id).ToList();
            var cr = Call("planCreate", "{\"units\":" + Ids(ids) + ",\"front\":[" + P("Tsingchow") + "," + P("Kiaochow") + "]}");
            Check("plan created", Ok(cr), Err(cr) ?? (string)Json.Obj(cr["data"])["msg"]);
            NoDuplicates("after creating the plan");
            var plan = g.Plans.Single();
            Check("8 divisions assigned, each once", plan.Units.Select(x => x.Unit).Distinct().Count() == 8 && ids.All(i => g.Units[i].Plan == plan.Id));
            Check("status: preparing, no objective yet", plan.Status == PlanStatus.Preparing && plan.Objective == 0);
            Check("every province of the front has a division", plan.Front.All(f => plan.Units.Any(x => x.Target == f)), string.Join(", ", plan.Front.Select(f => $"{N(f)}:{plan.Units.Count(x => x.Target == f)}")));
            var ex = Call("planCmd", "{\"id\":" + plan.Id + ",\"cmd\":\"execute\"}");
            Check("execute refused without an objective, saying why", !Ok(ex) && (Err(ex) ?? "").Contains("objective"), Err(ex));

            // ---- objective ------------------------------------------------------------------------------------------------
            Console.WriteLine("— set the objective (Chefoo)");
            bad = Call("planEdit", "{\"id\":" + plan.Id + ",\"objective\":" + P("Tsingtao") + "}");
            Check("an objective in neutral Tsingtao is refused", !Ok(bad) && (Err(bad) ?? "").Contains("German Empire"), Err(bad));
            bad = Call("planEdit", "{\"id\":" + plan.Id + ",\"objective\":" + P("Weihaiwei") + "}");
            Check("and in British Weihaiwei", !Ok(bad) && (Err(bad) ?? "").Contains("British Empire") && plan.Objective == 0, Err(bad));
            var ed = Call("planEdit", "{\"id\":" + plan.Id + ",\"objective\":" + P("Chefoo") + "}");
            Check("objective set", Ok(ed) && plan.Objective == P("Chefoo"), Err(ed) ?? "");
            Check("an axis of attack runs from the front to Chefoo, avoiding neutral ground", plan.Axis.Count >= 2 && plan.Axis.Last() == P("Chefoo") && !plan.Axis.Contains(P("Tsingtao")) && !plan.Axis.Contains(P("Weihaiwei")), string.Join(" → ", plan.Axis.Select(N)));
            var pv = PlanView(plan.Id);
            Check("the interface receives the plan (front, objective, axis, units)", pv != null && Json.Arr(pv["front"]).Count == plan.Front.Count && (int)Json.Num(pv["objective"]) == P("Chefoo") && Json.Arr(pv["units"]).Count == 8);

            // ---- a blocked division (before the pocket is relieved) ----------------------------------------------------
            // (a second plan for one division, facing Chefoo — whose only approach is from the Laichow pocket)
            Console.WriteLine("— a division that cannot reach its place");
            var mover = corps.Last(u => u.Type == UnitType.Inf);
            var b2 = Call("planCreate", "{\"units\":[" + mover.Id + "],\"front\":[" + P("Chefoo") + "],\"name\":\"Relieve Laichow\"}");
            var plan3 = g.Plans.FirstOrDefault(x => x.Name == "Relieve Laichow");
            Check("second plan created; the division leaves the first (one plan at a time)", Ok(b2) && plan3 != null && mover.Plan == plan3.Id && !plan.Units.Any(x => x.Unit == mover.Id), Err(b2) ?? "");
            NoDuplicates("after moving a division to another plan");
            var mpu = plan3?.Units.Single();
            bool engineSaysCutOff = Roads.FindPath(g, new List<Unit> { mover }, mover.Prov, P("Laichow"), out _, false, false) == null;
            Check("blocked, and the reason names the cause", mpu?.Task == PlanTask.Blocked && (mpu.Reason?.Contains("Laichow") ?? false) && mpu.Reason.Contains("enemy-held"), $"{mpu?.Task}: {mpu?.Reason}");
            Check("the engine agrees: no road to Laichow through our own ground", engineSaysCutOff);
            Check("the interface shows the same", (string)UnitView(PlanView(plan3.Id), mover.Id)["reason"] == mpu.Reason);
            int at = mover.Prov;
            for (int i = 0; i < 4; i++)
            {
                Days(1, plan);
                if (_trace) Console.WriteLine($"        blocked? d{G.Day} {N(mover.Prov)} path[{string.Join(",", mover.Path.Select(N))}] km {mover.EdgeKm:0} ord {(mover.Order == null ? "-" : $"{mover.Order.Type}/{mover.Order.Status}/{N(mover.Order.Dest)}/p{mover.Order.Plan}")} | {mpu.Task}: {mpu.Reason} | stage {N(mpu.Stage)} target {N(mpu.Target)}");
            }
            Check("the blocked division does not wander, and stays blocked", mover.Prov == at && mpu.Task == PlanTask.Blocked, $"{N(mover.Prov)}, {mpu.Task}");
            var cn = Call("planCmd", "{\"id\":" + plan3.Id + ",\"cmd\":\"cancel\"}");
            Check("cancel: the plan is gone, the division free", Ok(cn) && BattlePlans.Get(g, plan3.Id) == null && mover.Plan == 0);
            Check("its blocked order ends with the plan (it is not tried by other ways)", mover.Order == null || !mover.Order.Live, mover.Order == null ? "" : $"{mover.Order.Status}: {mover.Order.Reason}");
            Days(3, plan);
            Check("three days on, it has neither moved into enemy ground nor gone to sea", mover.Prov == at && mover.Path.Count == 0 && mover.Transit == null, $"{N(mover.Prov)}, path {mover.Path.Count}");
            var back = Call("planEdit", "{\"id\":" + plan.Id + ",\"add\":[" + mover.Id + "]}");
            Check("edit: the division is assigned back to the offensive", Ok(back) && mover.Plan == plan.Id && plan.Units.Count == 8);
            NoDuplicates("after assigning it back");

            // ---- prepare -------------------------------------------------------------------------------------------------
            Console.WriteLine("— prepare: the divisions take their places in the line, readiness builds");
            Show(plan);
            var cutPu = plan.Units.First(x => x.Unit == cut.Id);
            Check("the cut-off division is already in its place (Laichow faces the front)", cutPu.Task == PlanTask.InPosition, $"{cutPu.Task}: {cutPu.Reason}");
            int prepDays = 0;
            while (prepDays < 40 && !plan.Units.All(x => x.Task == PlanTask.InPosition)) { Days(1, plan); prepDays++; }
            Show(plan);
            Check("no attack while the plan is prepared", _attackOrders == 0 && !g.Battles.Any(b => b.Attacker == "CHI"));
            Check($"every division in its place (after {prepDays} days' march)", plan.Units.All(x => x.Task == PlanTask.InPosition), string.Join(", ", plan.Units.Where(x => x.Task != PlanTask.InPosition).Select(x => $"{g.Units[x.Unit].Name}: {x.Task}")));
            Check("each stands next to the province it faces", plan.Units.All(x => g.Provinces[g.Units[x.Unit].Prov].Neighbors.Contains(x.Target)));
            Check("readiness built up while the divisions moved up and waited (capped at 100%)", plan.Readiness > 0.9 && plan.Readiness <= 1, $"{plan.Readiness:0.00} after {prepDays} days");
            Days(3, plan);
            var atkUnits = plan.Units.Where(x => x.Target == P("Tsingchow")).Select(x => g.Units[x.Unit]).Where(u => !u.Oos).ToList();
            var prev = Military.Preview(g, atkUnits, P("Tsingchow"));
            Check("the planning bonus shows in the engine's battle estimate", prev.Notes.Any(n => n.StartsWith("Planning bonus")), string.Join("; ", prev.Notes));

            // ---- execute -------------------------------------------------------------------------------------------------
            Console.WriteLine("— execute");
            ex = Call("planCmd", "{\"id\":" + plan.Id + ",\"cmd\":\"execute\"}");
            Check("executing", Ok(ex) && plan.Status == PlanStatus.Executing, Err(ex) ?? (string)Json.Obj(ex["data"])["msg"]);
            Show(plan);
            Check("the out-of-supply division holds back, and says why", cutPu.Task == PlanTask.NoSupply && cut.Oos, $"{cutPu.Task}: {cutPu.Reason}");
            Check("its reason quotes the engine's supply figure", cutPu.Reason.Contains($"({Math.Round(cut.Supply * 100)}%)"), $"engine {cut.Supply:0.00}");
            var cutView = UnitView(PlanView(plan.Id), cut.Id);
            Check("the interface gets the same task and reason", (string)cutView["task"] == "NoSupply" && (string)cutView["reason"] == cutPu.Reason);
            Check("every division fit to attack is given a plan attack order at once (the rest say why not)", plan.Units.Where(x => x.Unit != cut.Id).All(x =>
                    (x.Task == PlanTask.Attacking || x.Task == PlanTask.Advancing) && g.Units[x.Unit].Order?.Type == OrderType.Attack && g.Units[x.Unit].Order.Plan == plan.Id && g.Units[x.Unit].Order.Dest == x.Target
                    || x.Task == PlanTask.Waiting || x.Task == PlanTask.Recovering && g.Units[x.Unit].Org < BattlePlans.ReadyOrg),
                string.Join(", ", plan.Units.Select(x => $"{x.Task}/{g.Units[x.Unit].Order?.Type}")));
            int tsing = P("Tsingchow"), kiao = P("Kiaochow");
            int execDays = 0;
            while (execDays < 40 && !(g.Provinces[tsing].Controller == "CHI" && g.Provinces[kiao].Controller == "CHI")) { Days(1, plan); execDays++; }
            Days(1, plan); // (the front is redrawn the next morning)
            Show(plan);
            Check($"Tsingchow and Kiaochow taken ({execDays} days)", g.Provinces[tsing].Controller == "CHI" && g.Provinces[kiao].Controller == "CHI", $"{g.Provinces[tsing].Controller}, {g.Provinces[kiao].Controller}");
            Check("the front moves on: the plan now faces Chefoo", plan.Front.SequenceEqual(new[] { P("Chefoo") }) && plan.Taken.Contains(kiao) && plan.Taken.Contains(tsing), string.Join(", ", plan.Front.Select(N)));
            {
                var all = plan.Units.Select(x => g.Units[x.Unit]).ToList();
                var cp = Military.Preview(g, all, P("Chefoo"));
                var defs = Q.HostileUnitsIn(g, "CHI", P("Chefoo"));
                Console.WriteLine($"    Chefoo: {defs.Count} defenders (entrench {string.Join(",", defs.Select(d => d.Entrench))}, org {string.Join(",", defs.Select(d => Math.Round(d.Org)))}); preview atk {cp.Atk:0.0} def {cp.Def:0.0} ratio {cp.Ratio:0.00} hours {cp.Hours:0.0}; {string.Join("; ", cp.Notes)}");
            }
            Days(5, plan);
            Check("the relieved Laichow division is supplied again (engine), and the plan takes it up", !cut.Oos && cutPu.Task != PlanTask.NoSupply, $"supply {cut.Supply:0.00}, {cutPu.Task}");

            // ---- stop one division by hand ---------------------------------------------------------------------------
            Console.WriteLine("— stop one division by hand");
            var free = plan.Units.Where(x => !x.Manual && g.Units[x.Unit].Battle == 0 && x.Unit != cut.Id).Select(x => g.Units[x.Unit]).OrderBy(u => u.Id).First();
            var others = plan.Units.Where(x => x.Unit != free.Id).ToDictionary(x => x.Unit, x => x.Target);
            var st = Call("orderStop", "{\"units\":[" + free.Id + "]}");
            var fpu = plan.Units.First(x => x.Unit == free.Id);
            Check("stopped: the division is under manual orders", Ok(st) && fpu.Manual && fpu.Task == PlanTask.Manual, $"{fpu.Task}: {fpu.Reason}");
            int stopAt = free.Prov;
            Check("the rest of the plan is untouched", plan.Units.Where(x => x.Unit != free.Id).All(x => others[x.Unit] == x.Target && !x.Manual));
            Days(3, plan);
            Check("the stopped division stays put (the plan leaves it alone)", free.Prov == stopAt && free.Path.Count == 0 && (free.Order == null || free.Order.Plan != plan.Id), $"at {N(free.Prov)}");
            Check("it keeps its place in the plan, marked manual", free.Plan == plan.Id && fpu.Manual);

            // ---- pause ---------------------------------------------------------------------------------------------------
            Console.WriteLine("— pause and resume");
            var pa = Call("planCmd", "{\"id\":" + plan.Id + ",\"cmd\":\"pause\"}");
            Check("paused", Ok(pa) && plan.Status == PlanStatus.Paused, Err(pa) ?? "");
            int atk0 = _attackOrders, pauseDays = 0;
            do { Days(1, plan); pauseDays++; } while (pauseDays < 25 && !plan.Units.Any(x => !x.Manual && g.Units[x.Unit].Prov == x.Stage && x.Stage > 0));
            Check($"no new attacks while paused ({pauseDays} days)", _attackOrders == atk0, $"{_attackOrders - atk0} new");
            // in place: holding because of the pause; an attack ordered before the pause: going on, and saying so; else on the way
            bool PauseOk(PlanUnit x) => x.Manual || x.Task == PlanTask.ToPosition || x.Task == PlanTask.Fighting || x.Task == PlanTask.Retreating
                || x.Task == PlanTask.Holding && x.Reason.StartsWith("Plan paused") || (x.Task == PlanTask.Attacking || x.Task == PlanTask.Advancing) && x.Reason.Contains("plan paused");
            Check("each division says what the pause means for it", plan.Units.All(PauseOk) && plan.Units.Any(x => (x.Reason ?? "").Contains("paused")),
                string.Join(" | ", plan.Units.Where(x => !PauseOk(x)).Select(x => $"{x.Task}: {x.Reason}")));

            // ---- save → reload → resume ------------------------------------------------------------------------------
            Console.WriteLine("— save, reload, resume");
            var before = (plan.Id, plan.Status, string.Join(",", plan.Front), plan.Objective, string.Join(",", plan.Units.Select(x => $"{x.Unit}:{x.Target}:{x.Manual}")), Math.Round(plan.Readiness, 4), plan.Taken.Count);
            string stages0 = string.Join(",", plan.Units.Select(x => $"{x.Stage}/{x.Fails}/{x.Retry}/{x.Task}")), axis0 = string.Join(",", plan.Axis);
            string orders0 = string.Join(",", plan.Units.Select(x => { var o = g.Units[x.Unit].Order; return o == null ? "-" : $"{o.Id}/{o.Plan}/{o.Status}"; }));
            int nextPlan0 = g.NextPlanId;
            string save = (string)Call("save")["data"];
            var ld = Call("load", "{\"save\":" + Json.Write(save) + "}");
            g = G;
            var plan2 = BattlePlans.Get(g, before.Id);
            Check("reloaded", Ok(ld) && plan2 != null && !ReferenceEquals(plan2, plan));
            var after = (plan2.Id, plan2.Status, string.Join(",", plan2.Front), plan2.Objective, string.Join(",", plan2.Units.Select(x => $"{x.Unit}:{x.Target}:{x.Manual}")), Math.Round(plan2.Readiness, 4), plan2.Taken.Count);
            Check("the plan survives the save: status, front, objective, assignments, manual flag, readiness", before.Equals(after), $"{before} vs {after}");
            Check("each division still points at its plan", plan2.Units.All(x => g.Units[x.Unit].Plan == plan2.Id));
            Check("…and keeps its place in the line, its failures and its orders (the plan's, with their state)",
                string.Join(",", plan2.Units.Select(x => $"{x.Stage}/{x.Fails}/{x.Retry}/{x.Task}")) == stages0 && string.Join(",", plan2.Axis) == axis0 && g.NextPlanId == nextPlan0
                && string.Join(",", plan2.Units.Select(x => { var o = g.Units[x.Unit].Order; return o == null ? "-" : $"{o.Id}/{o.Plan}/{o.Status}"; })) == orders0, orders0);
            Days(1, plan2);
            Check("no order is given again on the first day after loading (still paused)", string.Join(",", plan2.Units.Select(x => { var o = g.Units[x.Unit].Order; return o == null || !o.Live ? "-" : $"{o.Id}"; }))
                == string.Join(",", plan2.Units.Select(x => { var o0 = orders0.Split(',')[plan2.Units.IndexOf(x)]; return o0 == "-" || o0.EndsWith("Completed") || o0.EndsWith("Cancelled") || o0.EndsWith("Failed") ? "-" : o0.Split('/')[0]; })));
            plan = plan2;
            // (the reloaded game has new objects: look everything up again)
            free = g.Units[free.Id];
            fpu = plan.Units.First(x => x.Unit == free.Id);
            var rs = Call("planCmd", "{\"id\":" + plan.Id + ",\"cmd\":\"resume\"}");
            Check("resumed", Ok(rs) && plan.Status == PlanStatus.Executing, Err(rs) ?? "");
            var rt = Call("planReturn", "{\"units\":[" + free.Id + "]}");
            Check("the stopped division is handed back to the plan", Ok(rt) && !fpu.Manual && fpu.Task != PlanTask.Manual, $"{fpu.Task}: {fpu.Reason}");
            {
                var pick = plan.Units.Where(x => !x.Manual && g.Units[x.Unit].Battle == 0 && g.Units[x.Unit].Transit == null && x.Unit != free.Id).Select(x => g.Units[x.Unit]).OrderBy(u => u.Id).Take(2).ToList();
                var others2 = plan.Units.Where(x => !pick.Any(u => u.Id == x.Unit)).ToDictionary(x => x.Unit, x => (x.Target, g.Units[x.Unit].Order?.Id));
                int home = P("Tsinan");
                var mv = Call("moveEx", "{\"units\":[" + pick[0].Id + "],\"target\":" + home + "}");
                var p0 = plan.Units.First(x => x.Unit == pick[0].Id);
                Check("a march ordered by hand takes a division over (manual), its order its own", Ok(mv) && p0.Manual && pick[0].Order?.Plan == 0 && pick[0].Order.Dest == home, $"{p0.Task}: {p0.Reason}");
                var stc = Call("stance", "{\"units\":[" + pick[1].Id + "],\"stance\":\"Entrench\"}");
                var p1 = plan.Units.First(x => x.Unit == pick[1].Id);
                Check("so does a change of posture", Ok(stc) && p1.Manual, $"{p1.Task}: {p1.Reason}");
                Check("the rest of the plan is untouched by either", plan.Units.Where(x => !pick.Any(u => u.Id == x.Unit)).All(x => others2[x.Unit].Target == x.Target && others2[x.Unit].Item2 == g.Units[x.Unit].Order?.Id));
                Days(1, plan);
                Check("the plan leaves both alone", pick[0].Order?.Plan == 0 && pick[0].Order.Dest == home && pick[1].Stance == Stance.Entrench && p0.Manual && p1.Manual);
                var rb = Call("planReturn", "{\"units\":[" + pick[0].Id + "," + pick[1].Id + "]}");
                // (the hand-given march is called off; a plan order follows at once, or the reason why not)
                Check("both handed back to the plan", Ok(rb) && !p0.Manual && !p1.Manual && pick.All(u => u.Order == null || !u.Order.Live || u.Order.Plan == plan.Id), $"{p0.Task}: {p0.Reason} / {p1.Task}: {p1.Reason}");
            }

            // ---- on to the objective ----------------------------------------------------------------------------------
            Console.WriteLine("— on to Chefoo");
            bool fought = false;
            for (int d = 0; d < 150; d++)
            {
                Days(1, plan);
                fought |= g.Battles.Any(b => b.Attacker == "CHI" && b.Prov == P("Chefoo"));
                if (d % 15 == 14) Show(plan);
                if (plan.Status == PlanStatus.Completed) break;
            }
            Show(plan);
            Check("a battle is fought for defended Chefoo", fought || plan.Status == PlanStatus.Completed);
            Check("Chefoo taken: the plan is complete", plan.Status == PlanStatus.Completed && g.Provinces[P("Chefoo")].Controller == "CHI", $"{plan.Status}, Chefoo held by {g.Provinces[P("Chefoo")].Controller}, day {g.Day}");
            Check("every division holds once the objective is taken", plan.Status == PlanStatus.Completed && plan.Units.All(x => x.Task == PlanTask.Holding && x.Reason.StartsWith("Objective taken")),
                string.Join(", ", plan.Units.Select(x => x.Task).Distinct()));
            Console.WriteLine("    tasks the run went through: " + string.Join(", ", _tasks.OrderBy(t => t)));
            Check("the run exercised moving up, in position, advancing, attacking, battle, out of supply, manual and holding",
                new[] { PlanTask.ToPosition, PlanTask.InPosition, PlanTask.Advancing, PlanTask.Attacking, PlanTask.Fighting, PlanTask.NoSupply, PlanTask.Manual, PlanTask.Holding }.All(_tasks.Contains));

            // ---- the whole run ----------------------------------------------------------------------------------------
            Console.WriteLine("— over the whole run");
            foreach (var v in _violations.Take(12)) Console.WriteLine("    " + v);
            Check("no neutral ground entered, no attack into a non-enemy province, no attack under 50% organisation, no division in two plans, no front left bare", _violations.Count == 0, $"{_violations.Count} violations");
            int flips = _targets.Values.Sum(l => Enumerable.Range(2, Math.Max(0, l.Count - 2)).Count(i => l[i].target == l[i - 2].target && l[i].day - l[i - 2].day <= 7));
            Check("no division sent back and forth between two stretches of front", flips == 0, $"{flips} flips");
            int maxChanges = _targets.Values.Max(l => l.Count);
            Check("assignments change only as the front moves", maxChanges <= 8, $"at most {maxChanges} places for one division");
            int runDays = G.Day;
            Check("orders are not reissued every day", _ordersIssued <= 8 * runDays / 6, $"{_ordersIssued} plan orders for 8 divisions in {runDays} days");
            int churn = _issuedDays.Values.Max(l => l.Count == 0 ? 0 : Enumerable.Range(0, l.Count).Max(i => l.Count(d => d >= l[i] && d < l[i] + 5)));
            Check("no division is given orders over and over (at most 2 in any 5 days)", churn <= 2, $"at most {churn} in 5 days");
            Console.WriteLine($"    ({_waits} division-days waiting for the rest of the line in the main run; counts checked each day)");
            // ---- a save from before battle plans existed ------------------------------------------------------------------
            Console.WriteLine("— an old save (no battle plans in it)");
            {
                var tree = Json.Obj(Json.Parse((string)Call("save")["data"]));
                tree.Remove("Plans");
                tree.Remove("NextPlanId");
                foreach (var uo in Json.Obj(tree["Units"]).Values.Select(Json.Obj)) { uo.Remove("Plan"); if (uo.TryGetValue("Order", out var oo) && oo is Dictionary<string, object> od) od.Remove("Plan"); }
                var old = Call("load", "{\"save\":" + Json.Write(Json.Write(tree)) + "}");
                Check("loads, with no plans and no division in one", Ok(old) && G.Plans.Count == 0 && G.Units.Values.All(u => u.Plan == 0), Err(old) ?? "");
                var cand2 = Call("planCandidates");
                Check("and battle plans work in it", Ok(cand2));
            }

            // ---- a risky attack: the plan warns, then attacks, quoting the engine's own estimate ---------------------------
            Console.WriteLine("— a risky attack (one division against Tsingchow)");
            {
                Call("fixture", "{\"name\":\"planwar\"}");
                var g2 = G;
                var one = g2.Units.Values.Where(u => u.Owner == "CHI" && u.Prov == P("Tsinan") && u.Type == UnitType.Inf).OrderBy(u => u.Id).First();
                Call("planCreate", "{\"units\":[" + one.Id + "],\"front\":[" + P("Tsingchow") + "],\"objective\":" + P("Tsingchow") + "}");
                var rp = g2.Plans.Single();
                // (the estimate at the moment of the decision: the division already in the plan, with its planning bonus)
                double expect = Military.Preview(g2, new List<Unit> { one }, P("Tsingchow")).Ratio;
                var rx = Call("planCmd", "{\"id\":" + rp.Id + ",\"cmd\":\"execute\"}");
                var rpu = rp.Units.Single();
                Check("the engine rates it poorly (below 0.8×)", expect < BattlePlans.RiskyOdds, $"{expect:0.00}×");
                Check("the plan flags it risky, says so, and attacks anyway", Ok(rx) && rpu.Risky && rpu.Task == PlanTask.Attacking && rpu.Reason.Contains("risky") && one.Order?.Type == OrderType.Attack, $"{rpu.Task}: {rpu.Reason}");
                Check("the odds it shows are the engine's", Math.Abs(rpu.Odds - expect) < 0.005 && rpu.Reason.Contains($"{expect:0.00}×"), $"shown {rpu.Odds:0.0000}, engine {expect:0.0000}; reason: {rpu.Reason}");
                // left to it, the lone division attacks again each time it has recovered — until three risky attacks have failed
                int stalledOn = -1, atkAfter = 0;
                for (int d = 0; d < 80; d++)
                {
                    int day0 = G.Day;
                    Days(1, rp);
                    if (stalledOn < 0 && rpu.Task == PlanTask.Stalled) stalledOn = G.Day;
                    else if (stalledOn >= 0 && one.Order != null && one.Order.Plan == rp.Id && one.Order.Type == OrderType.Attack && one.Order.Issued >= day0) atkAfter++;
                    if (stalledOn >= 0 && G.Day - stalledOn >= 15) break;
                    if (!g2.Units.ContainsKey(one.Id) || g2.Provinces[P("Tsingchow")].Controller == "CHI") break;
                }
                Check("after three failed risky attacks it stops, and says why", stalledOn >= 0 && rpu.Fails >= BattlePlans.MaxFails && rpu.Reason.Contains("have failed"), $"{rpu.Task}: {rpu.Reason}");
                Check("and makes no further attack while the front is unchanged (15 days)", stalledOn >= 0 && atkAfter == 0, $"{atkAfter} attacks after stalling");
                Check("the panel says how its last attack ended, and why (the engine's reason, its estimate, what went against it)",
                    (rpu.Last ?? "").StartsWith("The attack on Tsingchow failed") && rpu.Last.Contains("rated it") && rpu.Last.Contains("casualties"), rpu.Last ?? "(none)");
            }

            // ---- the line attacks together ----------------------------------------------------------------------------
            Console.WriteLine("— coordination (two divisions facing Tsingchow, one of them still recovering)");
            {
                Call("fixture", "{\"name\":\"planwar\"}");
                var g3 = G;
                var two = g3.Units.Values.Where(u => u.Owner == "CHI" && u.Prov == P("Tsinan") && u.Type == UnitType.Inf).OrderBy(u => u.Id).Take(2).ToList();
                two[1].Org = 25; // (worn out: a test setting)
                Call("planCreate", "{\"units\":[" + two[0].Id + "," + two[1].Id + "],\"front\":[" + P("Tsingchow") + "],\"objective\":" + P("Tsingchow") + "}");
                var cp = g3.Plans.Single();
                Call("planCmd", "{\"id\":" + cp.Id + ",\"cmd\":\"execute\"}");
                var w0 = cp.Units.First(x => x.Unit == two[0].Id);
                var w1 = cp.Units.First(x => x.Unit == two[1].Id);
                double alone = Military.Preview(g3, new List<Unit> { two[0] }, P("Tsingchow")).Ratio;
                Check("the fit division waits for the other instead of attacking alone at poor odds", w0.Task == PlanTask.Waiting && two[0].Order?.Live != true && w1.Task == PlanTask.Recovering, $"{w0.Task}: {w0.Reason} / {w1.Task}: {w1.Reason}");
                Check("its reason gives the true count and the engine's estimate", w0.Reason.Contains("(1 of 2 divisions ready") && w0.Reason.Contains($"{alone:0.00}×"), w0.Reason);
                int together = -1;
                for (int d = 0; d < 15 && together < 0; d++)
                {
                    Days(1, cp);
                    if (two.All(u => u.Order != null && u.Order.Plan == cp.Id && u.Order.Type == OrderType.Attack)) together = two[0].Order.Issued == two[1].Order.Issued ? 1 : 0;
                    else if (two.Any(u => u.Order != null && u.Order.Plan == cp.Id && u.Order.Type == OrderType.Attack)) together = 0;
                }
                Check("once the other has recovered, both attack together (the same day, one order)", together == 1 && two[0].Order.Id == two[1].Order.Id, $"{(together < 0 ? "no attack" : together == 1 ? "together" : "apart")}");
            }


            RunMore();
            Console.WriteLine($"\n{_pass} passed, {_fail} failed ({sw.Elapsed.TotalSeconds:0.0} s)");
            return _fail == 0 ? 0 : 1;
        }
    }
}
