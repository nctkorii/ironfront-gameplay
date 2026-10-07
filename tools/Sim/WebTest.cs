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
    /// <summary>Drives the browser API natively: the same calls, in the same order, as the web frontend.</summary>
    public static class WebTest
    {
        static bool _quiet;

        static string Call(string m, string args = "{}")
        {
            var sw = Stopwatch.StartNew();
            var r = WebGame.Dispatch(m, args);
            var o = Json.Obj(Json.Parse(r));
            if (!_quiet || !(bool)o["ok"])
                Console.WriteLine($"  {m,-14} {sw.ElapsedMilliseconds,5} ms  {r.Length / 1024,5} KB  ok={o["ok"]}{(o.TryGetValue("error", out var e) ? "  " + e : "")}");
            return r;
        }

        static Dictionary<string, object> Data(string r) => Json.Obj(Json.Obj(Json.Parse(r))["data"]);
        static string Esc(string s) => Json.Write(s);
        static string Ids(IEnumerable<int> ids) => "[" + string.Join(",", ids) + "]";

        static void ResolveAll(Dictionary<string, object> view)
        {
            if (!view.TryGetValue("pending", out var p) || p == null) return;
            foreach (var x in Json.Arr(p).Select(Json.Obj)) WebGame.Dispatch("resolve", "{\"id\":" + Json.Num(x["id"]) + ",\"option\":0}");
        }

        /// <summary>Run the clock for a number of days, answering every decision.</summary>
        static (double ms, int ticks) RunDays(int days)
        {
            var sw = Stopwatch.StartNew();
            int ticks = 0;
            _quiet = true;
            for (int d = 0; d < days; d++)
            {
                var v = Data(Call("tick", "{\"days\":1}"));
                ResolveAll(v);
                ticks++;
            }
            _quiet = false;
            return (sw.Elapsed.TotalMilliseconds, ticks);
        }

        public static int Run(string root)
        {
            using var gz = new GZipStream(File.OpenRead(Path.Combine(root, "iron-front/public/data/meta.json.gz")), CompressionMode.Decompress);
            var meta = new StreamReader(gz).ReadToEnd();
            Call("init", "{\"meta\":" + Esc(meta) + "}");
            Call("template");
            var v = Data(Call("newGame", "{\"tag\":\"CHI\",\"historical\":true}"));
            Call("view");
            Call("province", "{\"id\":1}");
            Call("nation", "{\"tag\":\"JAP\"}");
            var mine = Json.Arr(v["units"]).Select(Json.Obj).Where(u => (string)u["owner"] == "CHI").ToList();
            Console.WriteLine($"    visible divisions: {Json.Arr(v["units"]).Count} ({mine.Count} ours, {Json.Arr(v["units"]).Count - mine.Count} foreign)");
            Console.WriteLine($"    first: {mine[0]["name"]} in province {mine[0]["prov"]}");
            var units = mine.Select(u => (int)Json.Num(u["id"])).Take(3).ToList();
            var r = Data(Call("reach", "{\"units\":" + Ids(units) + "}"));
            var move = Json.Arr(r["move"]);
            Console.WriteLine($"    reachable {move.Count}, attackable {Json.Arr(r["attack"]).Count}");
            var far = move.Select(Json.Arr).OrderByDescending(m => Json.Num(m[1])).First();
            var mv = Data(Call("move", "{\"units\":" + Ids(units) + ",\"target\":" + Json.Num(far[0]) + "}"));
            Console.WriteLine($"    order: {mv["msg"]}");
            Call("stance", "{\"units\":" + Ids(mine.Skip(5).Take(2).Select(u => (int)Json.Num(u["id"]))) + ",\"stance\":\"Entrench\"}");
            Call("build", "{\"kind\":\"inf\"}");
            Call("diplo", "{\"target\":\"JAP\",\"action\":\"Improve\"}");
            Call("roadQuote", "{\"from\":1,\"to\":2,\"level\":2,\"rail\":false}");
            var lv = Data(Call("leaders"));
            var cab = Json.Obj(lv["cabinet"]);
            Console.WriteLine($"    cabinet: head {Json.Obj(Json.Obj(cab["head"])["holder"])["name"]}, army {Json.Obj(Json.Obj(cab["army"])["holder"])["name"]}; generals available {Json.Arr(lv["candidates"]).Count}");
            var gen = Json.Obj(Json.Arr(lv["candidates"])[0]);
            Call("hireGeneral", "{\"id\":" + Esc((string)gen["id"]) + "}");
            Call("assignGeneral", "{\"id\":" + Esc((string)gen["id"]) + ",\"unit\":" + units[0] + "}");
            var market = Data(Call("tradeMarket"));
            Console.WriteLine($"    market: {Json.Arr(market["nations"]).Count} nations, world deals {Json.Arr(market["world"]).Count}");
            var q = Data(Call("tradeQuote", "{\"partner\":\"USA\",\"good\":0,\"amount\":20000,\"premium\":0.05,\"buy\":true,\"months\":24}"));
            Console.WriteLine($"    oil quote: ${q["price"]}/month accepts={q["accepts"]} {q["reason"]} {q["error"]}");

            // a month of peace, day by day
            var (ms, ticks) = RunDays(31);
            Console.WriteLine($"  {ticks} days in {ms:0} ms ({ms / ticks:0.0} ms/day)");
            v = Data(Call("view"));
            var moved = Json.Arr(v["units"]).Select(Json.Obj).First(u => (int)Json.Num(u["id"]) == units[0]);
            Console.WriteLine($"    {moved["name"]}: prov {moved["prov"]} next {moved["next"]} prog {moved["prog"]} stance {moved["stance"]} general {moved["general"]}");
            Console.WriteLine($"    date {Json.Obj(v["date"])["d"]}/{Json.Obj(v["date"])["m"]}/{Json.Obj(v["date"])["y"]}; production {Json.Arr(Json.Obj(v["me"])["production"]).Count} items; visible divisions {Json.Arr(v["units"]).Count}");

            // war: declare on Mongolia and attack across the border
            var dv = Data(Call("diplo", "{\"target\":\"MON\",\"action\":\"War\"}"));
            Console.WriteLine($"    war: {dv["msg"]}");
            v = Data(Call("view"));
            ResolveAll(v);
            var r2 = Data(Call("reach", "{\"units\":" + Ids(Json.Arr(v["units"]).Select(Json.Obj).Where(u => (string)u["owner"] == "CHI").Select(u => (int)Json.Num(u["id"])).Take(1)) + "}"));
            // find a stack on the Mongolian border
            var ger = Json.Arr(v["units"]).Select(Json.Obj).Where(u => (string)u["owner"] == "CHI").ToList();
            int attacked = 0;
            foreach (var stack in ger.GroupBy(u => (int)Json.Num(u["prov"])))
            {
                var ids = stack.Select(u => (int)Json.Num(u["id"])).ToList();
                var rr = Data(Call("reach", "{\"units\":" + Ids(ids) + "}"));
                var atk = Json.Arr(rr["attack"]);
                if (atk.Count == 0) continue;
                var res = Data(Call("move", "{\"units\":" + Ids(ids) + ",\"target\":" + Json.Num(atk[0]) + "}"));
                Console.WriteLine($"    attack from {stack.Key} → {Json.Num(atk[0])}: {res["msg"]}");
                if (++attacked >= 3) break;
            }
            (ms, ticks) = RunDays(20);
            Console.WriteLine($"  {ticks} days of war in {ms:0} ms ({ms / ticks:0.0} ms/day)");
            v = Data(Call("view"));
            Console.WriteLine($"    battles now {Json.Arr(v["battlesNow"]).Count}; visible divisions {Json.Arr(v["units"]).Count}");
            foreach (var b in Json.Arr(v["battlesNow"]).Take(4).Select(Json.Obj))
                Console.WriteLine($"      battle at {b["prov"]}: {b["attacker"]} progress {b["progress"]} ratio {b["ratio"]} day {b["days"]} losses {b["atkLoss"]}/{b["defLoss"]}");
            var log = Json.Arr(v["log"]).Select(Json.Obj).Where(l => ((string)l["text"]).StartsWith("Battle of")).TakeLast(4);
            foreach (var l in log) Console.WriteLine($"      {l["text"]}");

            // a year at war, then save and load
            IronFront.Core.Sim.Turns.Profile = new Dictionary<string, double>();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 12; i++)
            {
                ResolveAll(Data(WebGame.Dispatch("view", "{}")));
                _quiet = true;
                Call("endTurn");
                _quiet = false;
            }
            Console.WriteLine($"  12 months in {sw.ElapsedMilliseconds} ms");
            foreach (var kv in IronFront.Core.Sim.Turns.Profile.OrderByDescending(k => k.Value)) Console.WriteLine($"      {kv.Key,-12} {kv.Value,8:0} ms");
            IronFront.Core.Sim.Turns.Profile = null;
            v = Data(Call("view"));
            Console.WriteLine($"    {Json.Obj(v["date"])["m"]}/{Json.Obj(v["date"])["y"]}: wars {Json.Arr(v["wars"]).Count}, battles {Json.Arr(v["battlesNow"]).Count}, trade deals (ours) {Json.Arr(Json.Obj(v["me"])["trade"]).Count}");
            var save = (string)Json.Obj(Json.Parse(Call("save")))["data"];
            {
                // what the save is made of
                var tree = Json.Obj(Json.Parse(save));
                foreach (var kv in tree.OrderByDescending(kv => Json.Write(kv.Value).Length).Take(8)) Console.WriteLine($"    save.{kv.Key}: {Json.Write(kv.Value).Length / 1024} KB");
                var nat = Json.Obj(tree["Nations"]);
                var fields = new Dictionary<string, int>();
                foreach (var n in nat.Values) foreach (var kv in Json.Obj(n)) { fields.TryGetValue(kv.Key, out int c); fields[kv.Key] = c + Json.Write(kv.Value).Length; }
                foreach (var kv in fields.OrderByDescending(kv => kv.Value).Take(6)) Console.WriteLine($"    save.Nations.*.{kv.Key}: {kv.Value / 1024} KB");
            }
            Call("load", "{\"save\":" + Esc(save) + "}");
            Call("tick", "{\"days\":3}");
            Call("ledger");
            Call("roads");
            Call("roadPathQuote", "{\"provs\":[1,2],\"level\":2,\"rail\":false,\"shapes\":[[0,0,5,5,10,0]]}");
            return 0;
        }
    }
}
