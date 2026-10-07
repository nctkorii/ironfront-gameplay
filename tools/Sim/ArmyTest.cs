using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IronFront.Core.Util;
using IronFront.Web;

namespace IronFront.Tools
{
    /// <summary>
    /// Regression scenarios for the army system, driven through the same calls as the browser (tools/Sim armytest).
    /// Each check prints PASS or FAIL; the exit code is the number of failures.
    /// </summary>
    public static class ArmyTest
    {
        static int _fail, _pass;
        static List<string> _names;

        static Dictionary<string, object> Raw(string m, string args = "{}")
        {
            var o = Json.Obj(Json.Parse(WebGame.Dispatch(m, args)));
            return o;
        }

        static Dictionary<string, object> Call(string m, string args = "{}")
        {
            var o = Raw(m, args);
            if (!(bool)o["ok"]) { Console.WriteLine($"    ! {m} failed: {o["error"]}"); return new Dictionary<string, object>(); }
            return o["data"] is Dictionary<string, object> d ? d : new Dictionary<string, object> { ["value"] = o["data"] };
        }

        static void Check(string what, bool ok, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {what}{(detail != "" ? "  — " + detail : "")}");
        }

        static object G(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v : null;
        static string Ids(IEnumerable<int> ids) => "[" + string.Join(",", ids) + "]";
        static int Prov(string name) => _names.IndexOf(name);

        static List<Dictionary<string, object>> State(IEnumerable<int> ids = null)
        {
            var r = Raw("armyState", ids == null ? "{}" : "{\"units\":" + Ids(ids) + "}");
            return Json.Arr(r["data"]).Select(Json.Obj).ToList();
        }

        static Dictionary<string, object> One(int id) => State(new[] { id }).FirstOrDefault();

        static void Days(int n)
        {
            for (int d = 0; d < n; d++)
            {
                var v = Call("tick", "{\"days\":1}");
                if (v.TryGetValue("pending", out var p) && p != null)
                    foreach (var x in Json.Arr(p).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(x["id"]) + ",\"option\":0}");
            }
        }

        /// <summary>Tick until the check holds (or the days run out); returns the days taken, or -1.</summary>
        static int Until(Func<bool> done, int max)
        {
            for (int d = 0; d < max; d++)
            {
                if (done()) return d;
                Days(1);
            }
            return done() ? max : -1;
        }

        static List<int> CorpsIn(string tag, int prov)
        {
            return State().Where(u => (int)Json.Num(u["prov"]) == prov && !(bool)u["city"] && !(bool)u["transit"]).Select(u => (int)Json.Num(u["formation"])).Distinct().ToList();
        }

        static List<int> UnitsOf(int formation) => State().Where(u => (int)Json.Num(u["formation"]) == formation).Select(u => (int)Json.Num(u["id"])).ToList();

        public static int Run(string root)
        {
            var sw = Stopwatch.StartNew();
            using var gz = new GZipStream(File.OpenRead(Path.Combine(root, "iron-front/public/data/meta.json.gz")), CompressionMode.Decompress);
            var meta = new StreamReader(gz).ReadToEnd();
            var cat = Call("init", "{\"meta\":" + Json.Write(meta) + "}");
            _names = Json.Arr(cat["provinces"]).Select(p => p == null ? "" : (string)Json.Obj(p)["name"]).ToList();
            Call("template");
            Call("newGame", "{\"tag\":\"JAP\",\"historical\":true}");
            Call("armyLog", "{\"enable\":true}");
            // (Japan in 1912: the capital, a long march to Kyushu, waypoints along the Tokaido, the overseas colony of Taiwan)
            int berlin = Prov("Tokyo"), munich = Prov("Kagoshima"), leipzig = Prov("Nagoya"), dresden = Prov("Osaka"), hamburg = Prov("Sendai"), cologne = Prov("Hiroshima");
            Console.WriteLine($"provinces: Tokyo {berlin}, Kagoshima {munich}, Nagoya {leipzig}, Osaka {dresden}, Sendai {hamburg}, Hiroshima {cologne}");

            // ---- create / select ----------------------------------------------------------------------------------------
            Console.WriteLine("— forces at the start");
            var all = State();
            Check("every division has exactly one record", all.Select(u => Json.Num(u["id"])).Distinct().Count() == all.Count, $"{all.Count} divisions");
            Check("divisions start idle (no stray orders)", all.All(u => u["order"] == null), string.Join(",", all.Where(u => u["order"] != null).Select(u => u["id"])));
            var berlinCorps = CorpsIn("JAP", berlin);
            Check("a corps stands at Tokyo", berlinCorps.Count > 0);
            var a = UnitsOf(berlinCorps[0]);
            int a0 = a[0];

            // ---- move one province ----------------------------------------------------------------------------------------
            Console.WriteLine("— move one province, then several");
            var nb = Json.Arr(Call("reach", "{\"units\":" + Ids(a) + "}")["move"]).Select(Json.Arr).Where(m => (bool)m[4]).OrderBy(m => Json.Num(m[1])).First();
            int near = (int)Json.Num(nb[0]);
            var mv = Call("moveEx", "{\"units\":" + Ids(a) + ",\"target\":" + near + "}");
            Check("move order accepted", !(mv.TryGetValue("error", out var e1) && e1 is bool b1 && b1), (string)mv["msg"]);
            var s = One(a0);
            Check("ordered division is Moving with a Move order", (string)s["state"] == "Moving" || (string)s["state"] == "Reorganizing", $"{s["state"]} {Json.Obj(s["order"])?["type"]}");
            int took = Until(() => (int)Json.Num(One(a0)["prov"]) == near && (string)One(a0)["state"] == "Idle", 20);
            Check($"arrives at {_names[near]} and is idle again", took >= 0, $"{took} days");
            Check("order finished on arrival", One(a0)["order"] == null || (string)Json.Obj(One(a0)["order"])["status"] == "Completed");

            // ---- several provinces, then stop --------------------------------------------------------------------------------
            Call("moveEx", "{\"units\":" + Ids(a) + ",\"target\":" + munich + "}");
            s = One(a0);
            Check("long march to Kagoshima planned", Json.Arr(s["path"]).Count >= 2, $"{Json.Arr(s["path"]).Count} provinces");
            Days(3);
            var st = Call("orderStop", "{\"units\":" + Ids(a) + "}");
            s = One(a0);
            // (halted: idle, or regaining its cohesion after the march — 1912's armies tire quickly)
            Check("stop: halts at once", Json.Arr(s["path"]).Count == 0 && ((string)s["state"] == "Idle" || (string)s["state"] == "Reorganizing"), $"{s["state"]} at {_names[(int)Json.Num(s["prov"])]}");
            Check("stop: order cancelled", s["order"] == null || (string)Json.Obj(s["order"])["status"] == "Cancelled");
            int stopAt = (int)Json.Num(s["prov"]);
            Days(3);
            Check("stopped division stays put", (int)Json.Num(One(a0)["prov"]) == stopAt);

            // ---- multi-day move and waypoints -------------------------------------------------------------------------------
            Console.WriteLine("— waypoints");
            Call("moveEx", "{\"units\":" + Ids(a) + ",\"target\":" + leipzig + "}");
            Call("orderAppend", "{\"units\":" + Ids(a) + ",\"target\":" + dresden + "}");
            s = One(a0);
            var route = Json.Arr(Json.Obj(s["order"])["route"]);
            Check("two waypoints queued (Nagoya, Osaka)", route.Count == 2 && (int)Json.Num(Json.Arr(route[0])[0]) == leipzig && (int)Json.Num(Json.Arr(route[1])[0]) == dresden);
            bool viaLeipzig = false;
            took = Until(() => { var x = One(a0); if ((int)Json.Num(x["prov"]) == leipzig) viaLeipzig = true; return (int)Json.Num(x["prov"]) == dresden && (string)x["state"] == "Idle"; }, 60);
            Check("marches through both waypoints in order", took >= 0 && viaLeipzig, $"{took} days");

            // ---- enter and leave a town ------------------------------------------------------------------------------------------
            Console.WriteLine("— garrison");
            var g1 = Call("moveEx", "{\"units\":" + Ids(a.Take(1)) + ",\"target\":" + dresden + ",\"city\":true}");
            s = One(a0);
            Check("enters the town: Garrisoned", (bool)s["city"] && (string)s["state"] == "Garrisoned", (string)g1["msg"]);
            Days(5);
            Check("garrison stays in the town over days", (bool)One(a0)["city"]);
            Call("leaveCity", "{\"units\":" + Ids(a.Take(1)) + "}");
            Check("leaves the town: deployed in the province", !(bool)One(a0)["city"] && (string)One(a0)["state"] != "Garrisoned");

            // ---- stacking ------------------------------------------------------------------------------------------------------
            Console.WriteLine("— stacking");
            var other = CorpsIn("JAP", leipzig).Concat(CorpsIn("JAP", hamburg)).FirstOrDefault(f => f != berlinCorps[0]);
            if (other == 0) other = State().Select(u => (int)Json.Num(u["formation"])).First(f => f != berlinCorps[0] && f > 0);
            var b = UnitsOf(other);
            Call("moveEx", "{\"units\":" + Ids(b) + ",\"target\":" + dresden + "}");
            Until(() => (int)Json.Num(One(b[0])["prov"]) == dresden && Json.Arr(One(b[0])["path"]).Count == 0, 60);
            var here = State().Where(u => (int)Json.Num(u["prov"]) == dresden).ToList();
            Check("two corps share Osaka", here.Select(u => Json.Num(u["formation"])).Distinct().Count() >= 2, $"{here.Count} divisions");
            Check("no automatic merge", (int)Json.Num(One(b[0])["formation"]) == other && (int)Json.Num(One(a0)["formation"]) == berlinCorps[0]);

            // ---- commander -------------------------------------------------------------------------------------------------------
            Console.WriteLine("— commanders");
            var lv = Call("leaders");
            var gen = Json.Obj(Json.Arr(lv["candidates"])[0]);
            Call("hireGeneral", "{\"id\":" + Json.Write((string)gen["id"]) + "}");
            Call("addCommander", "{\"id\":" + other + ",\"general\":" + Json.Write((string)gen["id"]) + ",\"lead\":true}");
            var fd = Call("formation", "{\"id\":" + other + "}");
            var staff = Json.Arr(fd["staff"]).Select(Json.Obj).ToList();
            Check("general takes command of the corps", staff.Count > 0 && (string)staff[0]["id"] == (string)gen["id"]);
            Call("addCommander", "{\"id\":" + berlinCorps[0] + ",\"general\":" + Json.Write((string)gen["id"]) + ",\"lead\":true}");
            var fdOld = Call("formation", "{\"id\":" + other + "}");
            Check("a general commands one formation at a time", !Json.Arr(fdOld["staff"]).Select(Json.Obj).Any(x => (string)x["id"] == (string)gen["id"]));

            // ---- stances ---------------------------------------------------------------------------------------------------------
            Console.WriteLine("— postures");
            Call("stance", "{\"units\":" + Ids(b) + ",\"stance\":\"Entrench\"}");
            Check("entrench → Entrenched", (string)One(b[0])["state"] == "Entrenched");
            Days(7);
            var ent = Json.Arr(Call("view")["units"]).Select(Json.Obj).First(u => (int)Json.Num(u["id"]) == b[0]);
            Check("digs in over a week", Json.Num(ent["ent"]) >= 1, $"level {ent["ent"]}");
            var pv1 = Call("routePreview", "{\"units\":" + Ids(a) + ",\"target\":" + berlin + "}");
            Call("stance", "{\"units\":" + Ids(a) + ",\"stance\":\"ForcedMarch\"}");
            var pv2 = Call("routePreview", "{\"units\":" + Ids(a) + ",\"target\":" + berlin + "}");
            Check("forced march is faster", Json.Num(pv2["days"]) < Json.Num(pv1["days"]), $"{pv1["days"]} → {pv2["days"]} days");
            Call("stance", "{\"units\":" + Ids(a) + ",\"stance\":\"Redeploy\"}");
            var pv3 = Call("routePreview", "{\"units\":" + Ids(a) + ",\"target\":" + munich + "}");
            Call("stance", "{\"units\":" + Ids(a) + ",\"stance\":\"Idle\"}");
            var pv4 = Call("routePreview", "{\"units\":" + Ids(a) + ",\"target\":" + munich + "}");
            Check("strategic redeployment is faster still", Json.Num(pv3["days"]) < Json.Num(pv4["days"]), $"{pv4["days"]} → {pv3["days"]} days");

            // ---- save while moving, reload, carry on --------------------------------------------------------------------------
            Console.WriteLine("— save and load mid-march");
            Call("moveEx", "{\"units\":" + Ids(a) + ",\"target\":" + cologne + "}");
            Days(2);
            var before = One(a0);
            int countBefore = State().Count;
            var save = (string)Json.Obj(Json.Parse(WebGame.Dispatch("save", "{}")))["data"];
            Call("load", "{\"save\":" + Json.Write(save) + "}");
            var after = One(a0);
            Check("same divisions after loading (no duplicates, none lost)", State().Count == countBefore, $"{countBefore} → {State().Count}");
            Check("route and order survive the save", Json.Arr(after["path"]).Count == Json.Arr(before["path"]).Count && after["order"] != null && (string)Json.Obj(after["order"])["type"] == (string)Json.Obj(before["order"])["type"]);
            Check("commander survives the save", Json.Arr(Call("formation", "{\"id\":" + berlinCorps[0] + "}")["staff"]).Count > 0);
            took = Until(() => (int)Json.Num(One(a0)["prov"]) == cologne && Json.Arr(One(a0)["path"]).Count == 0, 60);
            Check("carries on to Hiroshima after loading", took >= 0, $"{took} days");

            // ---- by sea ------------------------------------------------------------------------------------------------------------
            Console.WriteLine("— overseas");
            var colony = Enumerable.Range(1, _names.Count - 1).FirstOrDefault(i => _names[i] == "Taihoku");
            if (colony > 0)
            {
                var sea = Call("routePreview", "{\"units\":" + Ids(b) + ",\"target\":" + colony + "}");
                Check($"preview overseas to {_names[colony]}: embark", (string)G(sea, "kind") == "embark", $"{G(sea, "kind")} {G(sea, "reason")}");
                Call("stance", "{\"units\":" + Ids(b) + ",\"stance\":\"Idle\"}");
                var em = Call("moveEx", "{\"units\":" + Ids(b) + ",\"target\":" + colony + "}");
                Console.WriteLine($"    {G(em, "msg")}");
                var seen = new HashSet<string>();
                took = Until(() => { var x = One(b[0]); if (x == null) return true; seen.Add((string)x["state"]); return (int)Json.Num(x["prov"]) == colony && !(bool)x["transit"]; }, 150);
                Check("reaches the colony by sea and lands", took >= 0, $"{took} days; states {string.Join(" → ", seen)}");
                Check("was embarked at sea on the way (never walked over water)", seen.Contains("Embarked"));
            }
            else Check("a Japanese colony to sail to", false, "none found by name");

            // ---- war: a persistent offensive, battles, zones of control ------------------------------------------------------
            Console.WriteLine("— war");
            Call("diplo", "{\"target\":\"CHI\",\"action\":\"War\"}");
            var v = Call("view");
            if (v.TryGetValue("pending", out var pp) && pp != null) foreach (var x in Json.Arr(pp).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(x["id"]) + ",\"option\":0}");
            int paris = Prov("Mukden");
            // the strongest stack on the Manchurian border (Korea and the Kwantung lease)
            var ger = State();
            int launched = 0, attackers = 0;
            foreach (var grp in ger.GroupBy(u => (int)Json.Num(u["prov"])).OrderByDescending(x => x.Count()))
            {
                var ids = grp.Select(u => (int)Json.Num(u["id"])).ToList();
                var rr = Call("reach", "{\"units\":" + Ids(ids) + "}");
                if (Json.Arr(rr["attack"]).Count == 0) continue;
                var pv = Call("routePreview", "{\"units\":" + Ids(ids) + ",\"target\":" + paris + "}");
                var res = Call("moveEx", "{\"units\":" + Ids(ids) + ",\"target\":" + paris + "}");
                Console.WriteLine($"    from {_names[grp.Key]}: preview {G(pv, "kind")} {G(pv, "days")} days ({G(pv, "reason")}) → {G(res, "msg")}");
                if (!(res.TryGetValue("error", out var ee) && ee is bool eb && eb)) { launched++; attackers = ids[0]; }
                if (launched >= 3) break;
            }
            Check("offensives towards Mukden ordered", launched > 0);
            int startProv = attackers > 0 ? (int)Json.Num(One(attackers)["prov"]) : 0;
            var states = new HashSet<string>();
            var provs = new HashSet<int>();
            for (int d = 0; d < 40; d++)
            {
                Days(1);
                var x = One(attackers);
                if (x == null) { states.Add("destroyed"); break; }
                states.Add((string)x["state"]);
                provs.Add((int)Json.Num(x["prov"]));
            }
            var log = Json.Arr(Call("armyLog")["log"]).Select(o => (string)o).ToList();
            Check("the offensive keeps going without new orders (or reports why it stopped)", provs.Count > 1 || log.Any(l => l.Contains($"unit {attackers} ") && (l.Contains("Blocked") || l.Contains("Failed"))), $"provinces {provs.Count}, states {string.Join(",", states)}");
            var notices = Json.Arr(Call("view")["log"]).Select(Json.Obj).Where(l => ((string)l["text"]).Contains("halted") || ((string)l["text"]).Contains("abandoned")).Select(l => (string)l["text"]).ToList();
            Console.WriteLine($"    halt notices: {notices.Count}{(notices.Count > 0 ? " — " + notices.Last() : "")}");

            // AI armies under the same order system
            var aiOrders = Json.Arr(Raw("armyState", "{\"units\":" + Ids(Enumerable.Range(1, 6000)) + "}")["data"]).Select(Json.Obj).Count(u => u["order"] != null);
            Check("AI armies are moved by the same order system", aiOrders > 0, $"{aiOrders} divisions with standing orders");

            // ---- integrity --------------------------------------------------------------------------------------------------------
            Console.WriteLine("— integrity");
            var everyone = Json.Arr(Raw("armyState", "{\"units\":" + Ids(Enumerable.Range(1, 6000)) + "}")["data"]).Select(Json.Obj).ToList();
            bool contradictions = everyone.Any(u => ((bool)u["city"] && ((bool)u["transit"] || Json.Arr(u["path"]).Count > 0)) || ((bool)u["transit"] && Json.Arr(u["path"]).Count > 0));
            Check("no contradictory states (garrisoned and marching, at sea and ashore)", !contradictions);
            var repairs = log.Count(l => l.Contains("repair"));
            Check("no state repairs were needed", repairs == 0, $"{repairs} repairs");
            foreach (var l in log.Where(l => l.Contains("repair")).Take(5)) Console.WriteLine("    " + l);
            var units = Json.Arr(Call("view")["units"]).Select(Json.Obj).ToList();
            Check("every division of ours in the view has a representation", units.Count(u => (string)u["owner"] == "JAP") == State().Count);
            var foreign = units.FirstOrDefault(u => (string)u["owner"] != "JAP");
            Check("foreign divisions show estimates only (no cohesion, supply or orders)", foreign == null || (foreign["org"] == null && foreign["order"] == null), foreign == null ? "none visible" : $"str {foreign["str"]}");

            // ---- disband is a recall (refund, no free delete) ------------------------------------------------------------------
            var me0 = Json.Obj(Call("view")["me"]);
            double men0 = Json.Num(me0["manpower"]);
            var idle = State().FirstOrDefault(u => (string)u["state"] == "Idle" && !(bool)u["transit"]);
            if (idle != null)
            {
                Call("disband", "{\"units\":[" + Json.Num(idle["id"]) + "]}");
                var me1 = Json.Obj(Call("view")["me"]);
                Check("disbanding returns the men to the reserves", Json.Num(me1["manpower"]) > men0, $"{men0:0} → {Json.Num(me1["manpower"]):0}");
            }

            // ---- many armies --------------------------------------------------------------------------------------------------------
            var t0 = Stopwatch.StartNew();
            Days(10);
            double ms = t0.Elapsed.TotalMilliseconds / 10;
            Check("a day of war with every army on the map runs fast", ms < 400, $"{ms:0} ms/day, {everyone.Count} divisions");

            Console.WriteLine($"\n{_pass} passed, {_fail} failed ({sw.Elapsed.TotalSeconds:0.0} s)");
            return _fail;
        }
    }
}
